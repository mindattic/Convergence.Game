"""Credits and licences of every shipped asset, for both products (GG-T3140).

    python tools/credits.py            # what ships and which licence record covers it, counted
    python tools/credits.py --write    # write Credits.txt, ThirdPartyNotices.txt's asset sections, docs/ASSET_LICENCES.md
    python tools/credits.py --check    # exit 1 when a shipped asset has no record or a written file is stale

MA:ARCH
  Purpose:   nothing ships without a known licence and source, and the Credits screen can never fall behind the files.
  Flow:      Assets/Convergence/Resources files -> shipped() -> cover(file, records) -> credits text / ledger / findings.
             Records: tools/asset_licences.json (one per source) + the per-file tables sound imports already write
             (tools/sfx_src/*.md, MindAttic.Assets SOURCES.md) + tools/music_sources.json (the owner's own tracks).
  Contracts: a sound, font, track and effect prefab is covered by its own name, never by a folder pattern, so a new one
             fails until it is recorded. MindAttic's own painted folders are covered by folder.
             Both products ship every file under Resources (tools/signoff.py), so one text serves both; {title} in it is
             the running product's name, filled in by the game.
  Files:     tools/credits.py (this), tools/asset_licences.json (records), docs/ASSET_LICENCES.md (generated ledger).
"""
import argparse
import fnmatch
import glob
import json
import os
import re
import sys
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, "Assets", "Convergence", "Resources")
RECORDS = os.path.join(ROOT, "tools", "asset_licences.json")
MUSIC_SOURCES = os.path.join(ROOT, "tools", "music_sources.json")
CREDITS = os.path.join(RES, "Credits.txt")
NOTICES = os.path.join(RES, "Legal", "ThirdPartyNotices.txt")
LEDGER = os.path.join(ROOT, "docs", "ASSET_LICENCES.md")
ICON_SOURCES = os.path.join(ROOT, "tools", "icon_src", "SOURCES.md")
PRIVATE = os.environ.get("MINDATTIC_ASSETS") or os.path.join(os.path.dirname(ROOT), "MindAttic.Assets")

ASSET_EXTS = {".png", ".jpg", ".jpeg", ".ogg", ".mp3", ".wav", ".prefab", ".fbx", ".ttf", ".otf"}
FIELDS = ("Id", "Kind", "Title", "Author", "Source", "Licence", "Files")
KINDS = ("image", "music", "sfx", "font", "vfx")
BY_NAME = ("music", "sfx", "font", "vfx")
CC0 = "CC0 1.0"
CC0_URL = "https://creativecommons.org/publicdomain/zero/1.0/"
OWN = "All rights reserved (MindAttic)"
LICENCE_URLS = {CC0: CC0_URL}


def read(path):
    with open(path, encoding="utf-8-sig") as f:
        return f.read()


def shipped():
    """Every asset file under Resources, as '/' paths relative to it: what both products put in the build."""
    out = []
    for top, _, files in os.walk(RES):
        out += [os.path.relpath(os.path.join(top, f), RES).replace("\\", "/")
                for f in files if os.path.splitext(f)[1].lower() in ASSET_EXTS]
    return sorted(out)


def table_rows(path):
    """(header cells, [row cells]) of the 'Output' tables in a SOURCES.md."""
    head, rows = None, []
    for line in read(path).splitlines():
        cells = [c.strip().strip("`") for c in line.strip().strip("|").split(" | ")] if line.startswith("| ") else []
        if cells and cells[0] == "Output":
            head = [c.lower() for c in cells]
        elif head and len(cells) == len(head):
            rows.append(dict(zip(head, cells)))
    return rows


def load_records():
    """(records, problems). The hand-written records, then one per sound-table row and per owner's track."""
    records, problems = json.loads(read(RECORDS))["Records"], []
    seen = set()
    for r in records:
        for f in FIELDS:
            if not r.get(f):
                problems.append(f"record {r.get('Id', '?')}: no {f}")
        if r.get("Kind") not in KINDS:
            problems.append(f"record {r.get('Id', '?')}: kind {r.get('Kind')} is not one of {', '.join(KINDS)}")
        if r.get("Id") in seen:
            problems.append(f"record {r['Id']} is listed twice")
        seen.add(r.get("Id"))
        if r.get("Kind") in BY_NAME and any("*" in f for f in r.get("Files") or []):
            problems.append(f"record {r['Id']}: a {r['Kind']} is recorded by name, not by pattern")
    tables = sorted(glob.glob(os.path.join(ROOT, "tools", "sfx_src", "*.md")))
    tables += sorted(glob.glob(os.path.join(PRIVATE, "**", "SOURCES.md"), recursive=True))
    for path in tables:
        for row in table_rows(path):
            source, licence = row.get("source") or row.get("pack"), row.get("licence")
            if not source or not licence:
                problems.append(f"{os.path.basename(path)}: {row['output']} has no source or licence")
                continue
            records.append({"Id": "sound-table", "Kind": "sfx", "Title": row.get("source file") or row.get("source files") or "",
                            "Author": "", "Source": source, "Licence": licence, "LicenceUrl": LICENCE_URLS.get(licence),
                            "Files": ["Audio/Sfx/" + os.path.basename(row["output"])]})
    own = ["Audio/Music/%s.ogg" % t for t in json.loads(read(MUSIC_SOURCES))]
    own += ["Audio/Music/" + os.path.basename(f) for f in glob.glob(os.path.join(PRIVATE, "Music", "**", "*.ogg"), recursive=True)]
    records.append({"Id": "own-music", "Kind": "music", "Title": "Original music", "Author": "MindAttic",
                    "Source": "the owner's own tracks (tools/music_sources.json)", "Licence": OWN, "Files": sorted(set(own))})
    return records, problems


def cover(files, records):
    """({file: record}, [uncovered file], [recorded name nothing ships])."""
    names, patterns = {}, []
    for r in records:
        for f in r.get("Files") or []:
            if "*" in f:
                patterns.append((f, r))
            else:
                names.setdefault(f, r)
    covered, missing = {}, []
    for f in files:
        r = names.get(f) or next((r for p, r in patterns if fnmatch.fnmatchcase(f, p)), None)
        if r:
            covered[f] = r
        else:
            missing.append(f)
    present = set(files)
    unused = sorted(f for f, r in names.items() if f not in present and r["Id"] not in ("own-music", "sound-table"))
    return covered, missing, unused


# ---------------------------------------------------------------- the player's text

def used(covered, kind):
    """The records of a kind that something shipped uses, each once, in record order."""
    out, seen = [], set()
    for r in covered.values():
        if r["Kind"] == kind and id(r) not in seen:
            seen.add(id(r))
            out.append(r)
    return out


def short(url):
    return re.sub(r"^https?://(www\.)?", "", url).rstrip("/")


def sound_credits(covered):
    """({pack line}, {freesound author}) of the CC0 sound tables: every source named once."""
    packs, people = {}, set()
    for r in used(covered, "sfx"):
        if r["Id"] != "sound-table":
            continue
        for part in re.split(r";\s+(?=[\"A-Z])", r["Source"]):
            who = re.search(r"\bby ([^(),]+?)\s*\((?:Freesound, )?https?://(?:www\.)?freesound\.org", part)
            if who:
                people.add(who.group(1))
                continue
            kenney = re.match(r"Kenney \"([^\"]+)\" pack", part)
            pack = re.match(r"\"(.+?)\" by ([^(]+?)\s*\((https?://[^)]+)\)", part)
            if kenney:
                packs[(r["Licence"], f'"{kenney.group(1)}" by Kenney (kenney.nl)')] = None
            elif pack:
                packs[(r["Licence"], f'"{pack.group(1)}" by {pack.group(2)} ({short(pack.group(3)).split("/")[0]})')] = None
            else:
                packs[(r["Licence"], part)] = None
    return sorted(packs, key=lambda p: (p[0], p[1].lower())), sorted(people, key=str.lower)


def icon_authors():
    m = re.search(r"^Authors: (.+)$", read(ICON_SOURCES), re.M)
    return ", ".join(a.strip().replace("-", " ").title() if a.strip() not in ("sbed", "darkzaitzev", "faithtoken") else a.strip()
                     for a in m.group(1).split(",")) if m else "its contributors"


def attributed_music(covered):
    groups = defaultdict(list)
    for r in used(covered, "music"):
        if r["Id"] != "own-music":
            groups[(r["Author"], r["Source"], r["Licence"], r["LicenceUrl"], r.get("Changes", ""))].append(r["Title"])
    return groups


def credits_text(covered):
    out = ["{title}", "A MindAttic game - design, code and direction by Ryan DeBraal.", "",
           "CHARACTER & WORLD ART", "Original illustrations created for {title} (MindAttic).", "", "MUSIC"]
    if any(r["Id"] == "own-music" for r in used(covered, "music")):
        out.append("Original music by MindAttic.")
    for (author, source, licence, url, changes), titles in attributed_music(covered).items():
        out += [", ".join(f'"{t}"' for t in sorted(titles)), f"{author} ({short(source)})", f"Licensed under {licence}: {url}"]
        if changes:
            out.append("Changes: " + changes)
    out += ["", "SOUND EFFECTS", "Original sounds synthesized for this game by MindAttic."]
    packs, people = sound_credits(covered)
    for licence in sorted({p[0] for p in packs}):
        out.append(f"{licence}{' (public domain dedication)' if licence == CC0 else ''}, trimmed and loudness-normalized:")
        out += [p[1] for p in packs if p[0] == licence]
    mixed = sorted({m.group(1) for r in used(covered, "sfx") if r["Id"] == "sound-table"
                    for m in re.finditer(r"\.\w+ \(([^,()]+), [^()]+\)", r["Title"])}, key=str.lower)
    if mixed:
        out.append("\"150 Combat Sound Effects\" gathers sounds by " + ", ".join(mixed) + ".")
    if people:
        out.append("Freesound (freesound.org), CC0 1.0: " + ", ".join(people) + ".")
    out += ["", "VISUAL EFFECTS", "Cast effects and props made for this game by MindAttic."]
    for r in used(covered, "vfx"):
        out.append(f"{r['Title']} from asset packs licensed to MindAttic, reworked for this game.")
    out += ["", "FONTS"]
    out += [f"{r['Title']} - {r['Licence']}" for r in sorted(used(covered, "font"), key=lambda r: r["Title"])]
    out += ["", "ICONS"]
    for r in used(covered, "image"):
        if r["Id"] == "game-icons":
            out += ["Status, ability, item and interface icons are pixel-art renditions of silhouettes from game-icons.net",
                    f"({r['Source']}) by {icon_authors()},", f"licensed {r['Licence']} ({r['LicenceUrl']})."]
    for r in used(covered, "image"):
        if r["Id"] not in ("game-icons", "own-art", "own-brand"):
            out += ["", r["Heading"].upper(), r.get("Credit") or f"\"{r['Title']}\" by {r['Author']} ({short(r['Source'])}) - {r['Licence']}"]
    out += ["", "Inspired by the pincer battles of Terra Battle and the timeline of Grandia II.", "Built with Unity."]
    return "\n".join(out) + "\n"


def notices_text(current, covered):
    """ThirdPartyNotices.txt: the engine and code notices as written, then the asset sections from the records."""
    head = current.replace("\r\n", "\n").split("\nFONTS\n")[0].rstrip("\n")
    fonts = sorted(used(covered, "font"), key=lambda r: r["Title"])
    out = [head, "", "FONTS", f"Licensed under the {fonts[0]['Licence']} ({fonts[0]['LicenceUrl']}):"]
    out += [f"{r['Title']}: {r['Author']} ({r['Source']})" for r in fonts]
    out += ["", "MUSIC"]
    for (author, source, licence, url, changes), titles in attributed_music(covered).items():
        out.append(f"{', '.join(sorted(titles))} by {author} ({short(source)}), licensed under {licence} ({url}). {changes}")
    for r in used(covered, "image"):
        if r["Id"] == "game-icons":
            out += ["", "ICONS", "Status, ability, item and interface icons are pixel-art renditions of silhouettes from game-icons.net by "
                    f"{icon_authors()}, licensed under {r['Licence']} ({r['LicenceUrl']})."]
    return "\n".join(out) + "\n"


# ---------------------------------------------------------------- the ledger

def ledger_text(files, covered, missing):
    out = ["# Asset licences", "",
           "Generated by `python tools/credits.py --write` (GG-T3140); do not hand-edit. Every picture, sound, track, font and",
           "effect in the build, with its licence and source. Both products ship every file under `Resources`, so this is the",
           "list for Convergence: Prologue and for Convergence: Fall of Somnolith alike.", "",
           "Adding an asset: a sound gets its row in `tools/sfx_src/SOURCES.md` (or the private repo's `SOURCES.md`), one of the",
           "owner's tracks is recorded by `import_music.py`, and anything else gets a record in `tools/asset_licences.json`. Then",
           "run the command above. A release build stops while a shipped asset has no record.", "",
           "| Kind | Files | Title | By | Source | Licence |", "|---|---:|---|---|---|---|"]
    count = defaultdict(int)
    for r in covered.values():
        count[id(r)] += 1
    for kind in KINDS:
        for r in used(covered, kind):
            if r["Id"] != "sound-table":
                url = r.get("LicenceUrl")
                out.append(f"| {kind} | {count[id(r)]} | {r['Title']} | {r['Author']} | {r['Source']} | "
                           + (f"[{r['Licence']}]({url})" if url else r["Licence"]) + " |")
    doubts = [r for k in KINDS for r in used(covered, k) if r.get("Unconfirmed")]
    if doubts:
        out += ["", "## For the owner to confirm", ""] + [f"- **{r['Title']}** ({r['Id']}): {r['Unconfirmed']}" for r in doubts]
    if missing:
        out += ["", "## No licence record", ""] + [f"- `{f}`" for f in missing]
    out += ["", "## Sounds from elsewhere, file by file", "", "| File | Original | Source | Licence |", "|---|---|---|---|"]
    out += [f"| `{f.rsplit('/', 1)[1]}` | {r['Title']} | {r['Source']} | {r['Licence']} |"
            for f, r in covered.items() if r["Id"] == "sound-table"]
    return "\n".join(out) + "\n"


def main():
    ap = argparse.ArgumentParser(description="Credits and licences of every shipped asset (GG-T3140).")
    ap.add_argument("--write", action="store_true", help="write Credits.txt, ThirdPartyNotices.txt and docs/ASSET_LICENCES.md")
    ap.add_argument("--check", action="store_true", help="exit 1 when an asset has no licence record or a written file is stale")
    a = ap.parse_args()
    files = shipped()
    records, problems = load_records()
    covered, missing, unused = cover(files, records)
    problems += [f"no licence record: {f}" for f in missing]
    problems += [f"recorded, but nothing ships under that name: {f}" for f in unused]
    texts = {CREDITS: credits_text(covered), NOTICES: notices_text(read(NOTICES), covered), LEDGER: ledger_text(files, covered, missing)}
    if a.write:
        import asset_guard
        record = asset_guard.recorder()
        for path, text in texts.items():
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(text)
            if path != LEDGER:
                record(path)
            print("wrote", os.path.relpath(path, ROOT))
    elif a.check:
        problems += [f"stale: {os.path.relpath(p, ROOT)} (run python tools/credits.py --write)"
                     for p, text in texts.items() if not os.path.exists(p) or read(p) != text]
    for p in problems:
        print("LICENCE:", p)
    for r in (r for k in KINDS for r in used(covered, k) if r.get("Unconfirmed")):
        print(f"owner to confirm: {r['Title']}: {r['Unconfirmed']}")
    print(f"{len(covered)} of {len(files)} shipped assets have a licence record; {len(problems)} problem(s)")
    return 1 if problems and (a.check or a.write) else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
