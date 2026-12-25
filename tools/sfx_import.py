"""SFX import pipeline (GG-T2902): a big sound library in, game-ready cue variants out, no hand-trimming.

tools/sfx_src/cues.yaml maps each cue (battle.clang) to source files and/or filename-keyword queries plus a variant
count. For every pick this tool trims the leading/trailing silence, cuts to the cue class's max length (with a short
fade-out), downmixes to mono 44.1 kHz, loudness-normalizes to the class's target (BS.1770 / EBU R128 integrated
loudness under a true-peak ceiling, tools/loudness.normalize: UI quieter, impacts louder), encodes OGG Vorbis q4 and
writes <cue stem>-NN.ogg (tools/asset_names: battle.clang -> battle-clang-00.ogg). No .meta files: Unity makes them.

Output goes to the PRIVATE repo MindAttic.Assets (Sfx/<pack>/), never into this public repo: the packs' licences
(Sonniss GDC bundles) allow the sounds inside a shipped game but forbid redistributing them as a library. Each written
file gets a row in MindAttic.Assets/SOURCES.md (output, cue, pack, original file, licence). Copying them into the
gitignored Resources/Audio/Sfx is the build's copy step (GG-T2906). No code edits are needed per cue: the game's
Audio.Cue plays a random existing <stem>-NN variant of any cue by the naming rule, so a new cue only needs its key
used in code (this tool warns about imported cues no code names).

Downloaded libraries are untrusted data: run it isolated, with paths as arguments:

    py -3.12 -I tools/sfx_import.py --dry-run                      # list what each cue would pick
    py -3.12 -I tools/sfx_import.py                                # import (skips variants already written)
    py -3.12 -I tools/sfx_import.py --cue battle.clang --force     # redo one cue
    py -3.12 -I tools/sfx_import.py --library R:/Assets/Sonniss --out D:/somewhere/Sfx

Needs ffmpeg on PATH, PyYAML, and numpy + scipy (tools/loudness.py; not needed for --dry-run).
"""
import argparse
import hashlib
import os
import re
import site
import subprocess
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(TOOLS)
# -I drops the script's folder and the user site from sys.path; put back only these two trusted locations.
sys.path.insert(0, TOOLS)
if os.path.isdir(site.getusersitepackages()) and site.getusersitepackages() not in sys.path:
    sys.path.append(site.getusersitepackages())

import numpy as np  # noqa: E402
import yaml  # noqa: E402

import asset_names  # noqa: E402

try:
    import loudness  # noqa: E402  (numpy + scipy; only the import itself needs them, so --dry-run works without)
except ImportError as e:  # pragma: no cover
    loudness = None
    LOUDNESS_ERROR = e

CUES_FILE = os.path.join(TOOLS, "sfx_src", "cues.yaml")
ASSETS_REPO = os.path.join(os.path.dirname(ROOT), "MindAttic.Assets")
AUDIO_EXT = (".wav", ".flac", ".ogg", ".mp3", ".aif", ".aiff", ".m4a", ".opus")
RATE = 44100
MAX_VARIANTS = 16  # Audio.MaxVariants: the game looks for <stem>-00 .. -15
FADE_OUT = 0.03    # seconds of fade where a clip is cut short
SOURCES_HEADER = ("| Output | Cue | Pack | Source file | Licence |\n"
                  "|---|---|---|---|---|\n")


def inside(path, root):
    """Whether path is root or under it. os.path.commonpath raises on paths on different drives (R: library, D: repo),
    so that case is simply 'no'."""
    try:
        return os.path.commonpath([os.path.abspath(path), os.path.abspath(root)]) == os.path.abspath(root)
    except ValueError:
        return False


# ── Selection ──

def scan(library):
    """Every audio file under the library, as paths relative to it with '/' separators, sorted."""
    out = []
    for dirpath, dirs, files in os.walk(library):
        dirs.sort()
        for f in files:
            if f.lower().endswith(AUDIO_EXT):
                out.append(os.path.relpath(os.path.join(dirpath, f), library).replace("\\", "/"))
    out.sort()
    return out


def _words(s):
    return re.findall(r"[a-z0-9]+", s.lower())


def matches(rel, query, exclude):
    """A query is a string of keywords that must all appear in the file's path (case-insensitive, any order, whole
    words or word prefixes: 'sword clash' finds Swords/SwordClash_03.wav and Sword,Clash.wav: words split at case
    changes and at any punctuation)."""
    hay = _words(asset_names.stem(*re.split(r"[^A-Za-z0-9]+", rel)))

    def has_all(q):
        ws = _words(q)
        return bool(ws) and all(any(h.startswith(w) for h in hay) for w in ws)

    if any(has_all(x) for x in exclude):
        return False
    return has_all(query)


def pick(cue, spec, index, library):
    """[(source path, display name)] for a cue: its listed files first, then query matches in a stable pseudo-random
    order (a hash of cue + path, so picks spread across folders rather than taking one folder's first takes, and the
    same library always gives the same picks)."""
    want = min(int(spec.get("variants", 1)), MAX_VARIANTS)
    chosen = []
    for f in spec.get("files") or []:
        p = f if os.path.isabs(f) else os.path.join(library, f)
        if os.path.isfile(p):
            chosen.append(os.path.normpath(p))
        else:
            print(f"  ! {cue}: listed file not found: {f}")
    queries = spec.get("query") or []
    if isinstance(queries, str):
        queries = [queries]
    exclude = spec.get("exclude") or []
    if isinstance(exclude, str):
        exclude = [exclude]
    hits = [r for r in index if any(matches(r, q, exclude) for q in queries)]
    hits.sort(key=lambda r: hashlib.sha1(f"{cue}|{r}".encode()).hexdigest())
    for r in hits:
        if len(chosen) >= want:
            break
        p = os.path.normpath(os.path.join(library, r))
        if p not in chosen:
            chosen.append(p)
    return chosen[:want], len(hits)


# ── Processing ──

def decode_mono(path):
    """Mono float32 samples at RATE (ffmpeg's downmix and resampler)."""
    raw = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", path, "-vn", "-ac", "1", "-ar", str(RATE),
                          "-f", "f32le", "-acodec", "pcm_f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def trim_silence(x, floor_db, pre=0.005, post=0.05):
    """Drops leading and trailing silence: everything quieter than floor_db below the clip's own peak (and under
    -60 dBFS absolute is always silence), keeping a few ms before the onset and a short tail after the last sound."""
    if x.size == 0:
        return x
    peak = float(np.max(np.abs(x)))
    if peak <= 0:
        return x[:0]
    thresh = max(peak * 10 ** (-floor_db / 20), 10 ** (-60 / 20))
    # A short RMS window so a single zero crossing inside a sound isn't read as silence.
    win = max(1, int(RATE * 0.005))
    env = np.sqrt(np.convolve(x * x, np.ones(win) / win, mode="same"))
    loud = np.flatnonzero(env >= thresh * 0.5)
    if loud.size == 0:
        return x[:0]
    a = max(0, loud[0] - int(pre * RATE))
    b = min(x.size, loud[-1] + int(post * RATE))
    y = x[a:b].copy()
    f = min(y.size, int(post * RATE))
    if f > 1 and b < x.size:  # the tail was cut mid-decay: fade its last ms to zero
        y[-f:] *= np.linspace(1.0, 0.0, f)
    return y


def cut(x, seconds):
    """Cuts to at most `seconds`, fading the last FADE_OUT seconds so the cut doesn't click."""
    n = int(seconds * RATE)
    if x.size <= n:
        return x
    y = x[:n].copy()
    f = min(n, int(FADE_OUT * RATE))
    y[-f:] *= np.linspace(1.0, 0.0, f)
    return y


def encode(x, dest, quality):
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    tmp = dest + ".part.ogg"
    subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-",
                    "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", str(quality), tmp],
                   input=x.astype(np.float32).tobytes(), check=True)
    os.replace(tmp, dest)


def process(src, cls, dest, quality):
    """Trim, cut, normalize, encode one source; returns (seconds, LUFS) of the result."""
    x = decode_mono(src)
    if cls.get("trim", True):
        x = trim_silence(x, float(cls.get("floor_db", 50)))
    x = cut(x, float(cls["max"]))
    if x.size < int(0.01 * RATE):
        raise ValueError("silent or empty after trimming")
    y = loudness.normalize(x, RATE, target=float(cls["lufs"]), ceiling=float(cls.get("peak", -1.0)))
    encode(y, dest, quality)
    return y.size / RATE, loudness.loudness(y, RATE)


# ── Bookkeeping ──

def read_sources(path):
    """{output: row line} of SOURCES.md's table, plus the text before it."""
    if not os.path.exists(path):
        return "# Sources\n\nEvery processed file, the pack and original file it came from, and the pack's licence.\n\n", {}
    text = open(path, encoding="utf-8").read()
    head, rows = [], {}
    for line in text.splitlines():
        m = re.match(r"^\| `?([^|`]+?)`? \|", line)
        if m and not line.startswith("| Output") and not line.startswith("|---"):
            rows[m.group(1)] = line
        elif not line.startswith("| Output") and not line.startswith("|---"):
            head.append(line)
    return "\n".join(head).rstrip() + "\n\n", rows


def write_sources(path, head, rows):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(head + SOURCES_HEADER + "".join(rows[k] + "\n" for k in sorted(rows)))


def code_cues():
    """Text of the game's C# sources, to warn about imported cues nothing plays."""
    buf = []
    for top in ("Assets", "Core", "src"):
        for dirpath, dirs, files in os.walk(os.path.join(ROOT, top)):
            dirs[:] = [d for d in dirs if d not in ("Library", "Temp", "obj", "bin", "Resources")]
            for f in files:
                if f.endswith(".cs"):
                    try:
                        buf.append(open(os.path.join(dirpath, f), encoding="utf-8", errors="ignore").read())
                    except OSError:
                        pass
    return "\n".join(buf)


# ── Main ──

def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--cues", default=CUES_FILE, help="mapping file (default tools/sfx_src/cues.yaml)")
    ap.add_argument("--library", help="library root (default: cues.yaml library)")
    ap.add_argument("--out", help="output Sfx folder (default: <MindAttic.Assets>/Sfx); files go to <out>/<pack>/")
    ap.add_argument("--sources", help="SOURCES.md to update (default: <out>/../SOURCES.md)")
    ap.add_argument("--cue", action="append", help="only these cues (repeatable)")
    ap.add_argument("--dry-run", action="store_true", help="list the picks, write nothing")
    ap.add_argument("--force", action="store_true", help="re-make variants that already exist")
    a = ap.parse_args(argv)

    conf = yaml.safe_load(open(a.cues, encoding="utf-8")) or {}
    d = conf.get("defaults") or {}
    classes = conf.get("classes") or {}
    cues = conf.get("cues") or {}
    library = os.path.abspath(a.library or d.get("library") or "")
    out = os.path.abspath(a.out or os.path.join(ASSETS_REPO, "Sfx"))
    sources = os.path.abspath(a.sources or os.path.join(os.path.dirname(out), "SOURCES.md"))
    quality = d.get("quality", 4)
    if a.cue:
        unknown = [c for c in a.cue if c not in cues]
        if unknown:
            sys.exit(f"not in {a.cues}: {', '.join(unknown)}")
        cues = {c: cues[c] for c in a.cue}
    for cue, spec in cues.items():
        if (spec or {}).get("class", d.get("class")) not in classes:
            sys.exit(f"{cue}: class {spec.get('class')!r} is not one of {', '.join(classes)}")
    if not os.path.isdir(library):
        sys.exit(f"library folder not found: {library}")
    if loudness is None and not a.dry_run:
        sys.exit(f"import needs numpy + scipy ({LOUDNESS_ERROR}): py -3.12 -m pip install --user scipy, "
                 "or run it with a Python that has them")
    if inside(library, ROOT) or inside(out, ROOT):
        sys.exit("library and output must both be outside this repo: pack licences forbid redistributing the files")

    print(f"library {library}\nout     {out}\n")
    index = scan(library)
    print(f"{len(index)} audio files in the library\n")
    head, rows = read_sources(sources)
    code = "" if a.dry_run else code_cues()
    made = skipped = failed = 0
    unplayed = []
    for cue, spec in cues.items():
        spec = spec or {}
        cls_name = spec.get("class", d.get("class"))
        cls = dict(classes[cls_name])
        cls.update({k: spec[k] for k in ("max", "lufs", "peak", "trim", "floor_db") if k in spec})
        pack = spec.get("pack", d.get("pack", "misc"))
        licence = spec.get("licence", d.get("licence", "?"))
        stem = asset_names.stem(*cue.split("."))
        chosen, found = pick(cue, spec, index, library)
        want = min(int(spec.get("variants", 1)), MAX_VARIANTS)
        print(f"{cue} [{cls_name}: {cls['lufs']} LUFS, <= {cls['max']}s] -> {pack}/{stem}-NN.ogg"
              f"  ({len(chosen)}/{want} picked, {found} query matches)")
        if code and f'"{cue}"' not in code and not cue.startswith("battle.hit."):  # typed hits: attacktypes.json
            unplayed.append(cue)
        n = 0
        for src in chosen:
            name = asset_names.file(stem, n)
            rel_out = f"{pack}/{name}.ogg"
            dest = os.path.join(out, pack, name + ".ogg")
            shown = os.path.relpath(src, library).replace("\\", "/") if inside(src, library) else src
            if a.dry_run:
                print(f"  {name}  <- {shown}")
                n += 1
                continue
            if os.path.exists(dest) and not a.force:
                print(f"  {name}  exists, kept")
                skipped += 1
                n += 1
                continue
            try:
                secs, lu = process(src, cls, dest, quality)
            except (subprocess.CalledProcessError, ValueError, OSError) as e:
                print(f"  ! {shown}: {e}")
                failed += 1
                continue  # the next pick takes this variant number
            rows[rel_out] = (f"| `{rel_out}` | {cue} | {pack} | {shown.replace('|', '/')} | "
                             f"{str(licence).replace('|', '/')} |")
            print(f"  {name}  <- {shown}  ({secs:.2f}s, {lu:.1f} LUFS)")
            made += 1
            n += 1
        if len(chosen) < want:
            print(f"  ! only {len(chosen)} of {want} variants found: add files or widen the query")

    if a.dry_run:
        print("\ndry run: nothing written")
        return 0
    if made:
        os.makedirs(os.path.dirname(sources), exist_ok=True)
        write_sources(sources, head, rows)
    print(f"\n{made} written, {skipped} kept, {failed} failed; sources in {sources}")
    if unplayed:
        print("no code plays these cues yet (use the key in an Audio.Sfx call): " + ", ".join(unplayed))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
