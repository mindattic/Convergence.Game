"""Show one ability's 3D effect alone, or film every one of them.

    python tools/effects.py play fireball            launch the game into the Developer Scene on that effect, and leave it open
    python tools/effects.py shoot                    film every effect whose recipe or drawing code changed since its last film
    python tools/effects.py shoot fireball heal      film just these (always)
    python tools/effects.py index                    rebuild artifacts/effects/index.html from what is filmed

MA:ARCH(GG-T3717 < GG-T3699) Effect launcher and gallery
  Purpose:   the owner sees each ability effect outside a battle: launched live in the Developer Scene, or as a clip and stills.
  Shape:     play <abilityId>: start the deployed game straight into the Developer Scene on that effect.
             shoot [ids...]:   drive the Developer Scene through the automation server; per effect write
                               artifacts/effects/<id>.png (four moments side by side) and <id>.mp4.
             index:            artifacts/effects/index.html, every effect by hero, playable from disk, with its launch command.
  Contracts: one game player at a time, muted, never touching the owner's mouse. A recipe whose hash is unchanged is not refilmed.
  Files:     this, tools/harness.py (launch, call), tools/scenario.py (window size), App/Dev/Lab/EffectScene.cs.
"""
import argparse
import hashlib
import html
import json
import os
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import harness
import scenario

ROOT = harness.ROOT
CONTENT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content")
OUT = os.path.join(ROOT, "artifacts", "effects")
HASHES = os.path.join(OUT, "hashes.json")
DEPLOYED = r"R:\Apps\Convergence.Game\Convergence.Game.exe"
# What every effect is drawn with: a change here makes every film stale.
DRAWN_BY = [os.path.join(ROOT, "Assets", "Convergence", p) for p in (
    "App/Battle/Cinematic/CastFx.cs", "App/Battle/Cinematic/CastProps.cs", "App/Battle/Cinematic/CastProps.More.cs",
    "App/Battle/Cinematic/PropMotion.cs", "App/Battle/CastCinematic.cs", "Resources/Shaders/CastFx.shader",
    "Resources/Shaders/CastProp.shader", "Resources/Shaders/CastHologram.shader")]
FPS = 30
# Seconds the cinematic adds round the effect itself: the board tipping back, the caster rising, the tip back up.
AROUND = 1.05
FX_AT, BEFORE_SHOT = 0.39, 0.1
STILL_WIDTH = 270


def load(name):
    data = json.load(open(os.path.join(CONTENT, name + ".json"), encoding="utf-8"))
    return data if isinstance(data, list) else next(v for v in data.values() if isinstance(v, list))


def recipes():
    return {e["Id"]: e for e in load("cinematics")}


def hash_of(recipe, code):
    return hashlib.sha256((json.dumps(recipe, sort_keys=True) + code).encode()).hexdigest()[:16]


def code_hash():
    h = hashlib.sha256()
    for p in DRAWN_BY:
        if os.path.exists(p):
            h.update(open(p, "rb").read())
    return h.hexdigest()


def ffmpeg():
    exe = shutil.which("ffmpeg") or r"C:\ProgramData\chocolatey\bin\ffmpeg.exe"
    if not os.path.exists(exe):
        sys.exit("ffmpeg is not installed: no clips can be made")
    return exe


def play(ability):
    if ability not in recipes():
        sys.exit(f"no effect recipe for '{ability}'")
    exe = DEPLOYED if os.path.exists(DEPLOYED) else harness.EXE
    w, h = scenario.window_size("iphone15pro")
    subprocess.Popen([exe, "-scenario", "lab:effect:" + ability, "-screen-width", str(w), "-screen-height", str(h),
                      "-screen-fullscreen", "0"], cwd=os.path.dirname(exe), close_fds=True,
                     creationflags=subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP)
    print(f"{ability}: opened in {exe}")


def film(ability, recipe):
    """Records one effect from its first frame, then keeps an mp4 and a strip of four moments."""
    from PIL import Image
    seconds = AROUND + recipe["Seconds"]
    frames = int(round((seconds + BEFORE_SHOT) * FPS)) + 2
    rec = harness.call("effect", id=ability, record="effects_rec", frames=frames, step=1 / FPS)
    if "dir" not in rec:
        raise RuntimeError(f"{ability}: {rec}")
    names = sorted(f for f in os.listdir(rec["dir"]) if f.endswith(".png"))
    if len(names) < frames * 0.8:
        raise RuntimeError(f"{ability}: only {len(names)} of {frames} frames")
    mp4 = os.path.join(OUT, ability + ".mp4")
    r = subprocess.run([ffmpeg(), "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", os.path.join(rec["dir"], "f%03d.png"),
                        "-vf", "scale=trunc(iw/2)*2:trunc(ih/2)*2", "-c:v", "libx264", "-crf", "21", "-pix_fmt", "yuv420p",
                        "-movflags", "+faststart", mp4], capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError(f"{ability}: ffmpeg {r.stderr[-300:]}")
    impact = recipe.get("Impact", 0.55)
    cells = []
    for u in (impact * 0.45, impact * 0.9, min(0.95, impact + 0.08), min(0.97, impact + 0.3)):
        i = min(len(names) - 1, int(round((BEFORE_SHOT + FX_AT + u * recipe["Seconds"]) * FPS)))
        im = Image.open(os.path.join(rec["dir"], names[i])).convert("RGB")
        cells.append(im.resize((STILL_WIDTH, im.height * STILL_WIDTH // im.width)))
    strip = Image.new("RGB", (STILL_WIDTH * len(cells), cells[0].height))
    for i, c in enumerate(cells):
        strip.paste(c, (i * STILL_WIDTH, 0))
    strip.save(os.path.join(OUT, ability + ".png"), optimize=True)
    shutil.rmtree(rec["dir"], ignore_errors=True)


def shoot(ids):
    os.makedirs(OUT, exist_ok=True)
    all_, code = recipes(), code_hash()
    done = json.load(open(HASHES, encoding="utf-8")) if os.path.exists(HASHES) else {}
    want = {i: hash_of(r, code) for i, r in all_.items()}
    unknown = [i for i in ids if i not in all_]
    if unknown:
        sys.exit("no effect recipe for: " + ", ".join(unknown))
    todo = ids or [i for i in all_ if done.get(i) != want[i] or not os.path.exists(os.path.join(OUT, i + ".mp4"))]
    print(f"{len(todo)} of {len(all_)} effects to film")
    failed = []
    if todo:
        harness.launch("effects-run", extra=("-scenario", "lab:effect"))
        if not harness._wait_screen("effects", 60):
            harness.call("quit", timeout=3)
            sys.exit("the game never reached the Developer Scene (artifacts/effects-run/player.log)")
        time.sleep(3)
        try:
            for n, i in enumerate(todo, 1):
                try:
                    film(i, all_[i])
                    done[i] = want[i]
                    json.dump(done, open(HASHES, "w", encoding="utf-8"), indent=0, sort_keys=True)
                    print(f"{n}/{len(todo)} {i}", flush=True)
                except RuntimeError as e:
                    failed.append(i)
                    print("FAILED", e, flush=True)
        finally:
            try:
                harness.call("quit", timeout=3)
            except Exception:
                pass
    index()
    if failed:
        sys.exit(f"{len(failed)} not filmed: " + ", ".join(failed))


def index():
    os.makedirs(OUT, exist_ok=True)
    all_ = recipes()
    abilities = {a["Id"]: a for a in load("abilities")}
    groups, seen = [], set()
    for team in ("Hero", "Enemy"):
        for c in sorted((c for c in load("classes") if c.get("Team") == team), key=lambda c: c["Name"]):
            ids = [i for i in dict.fromkeys(c.get("Abilities", [])) if i in all_ and i not in seen]
            seen.update(ids)
            if ids:
                groups.append((c["Name"], ids))
    rest = [i for i in all_ if i not in seen]
    if rest:
        groups.append(("Items and everything else", rest))
    e = html.escape
    out = ["<!doctype html><html lang=en><meta charset=utf-8><title>Ability effects</title><style>",
           "body{background:#10131f;color:#e8ebf5;font:16px/1.45 system-ui;margin:0 auto;padding:24px;max-width:1500px}",
           "h2{margin:36px 0 12px}.g{display:grid;grid-template-columns:repeat(auto-fill,minmax(250px,1fr));gap:18px}",
           ".c{background:#1a1f31;border-radius:10px;padding:12px}video,img{width:100%;border-radius:6px;background:#000;display:block}",
           ".c b{display:block;margin:8px 0 2px}code{font-size:12px;color:#9fb0d8;word-break:break-all}input{font:inherit;padding:8px;width:100%;max-width:420px}",
           "</style><h1>Ability effects</h1><p>Tap a clip to play it. The command under it opens the game on just that effect.</p>",
           "<input placeholder='Find an ability or a hero' oninput=\"for(const c of document.querySelectorAll('.c'))c.hidden=!c.dataset.t.includes(this.value.toLowerCase())\">"]
    filmed = 0
    for name, ids in groups:
        out.append(f"<h2>{e(name)}</h2><div class=g>")
        for i in ids:
            a = abilities.get(i, {})
            has = os.path.exists(os.path.join(OUT, i + ".mp4"))
            filmed += has
            media = (f"<video src='{e(i)}.mp4' preload=none poster='{e(i)}.png' controls loop muted playsinline></video>" if has else "<p>Not filmed yet</p>")
            out.append(f"<div class=c data-t='{e((name + ' ' + a.get('Name', i) + ' ' + i).lower())}'>{media}<b>{e(a.get('Name', i))}</b>"
                       f"{e(all_[i].get('Brief', ''))}<br><code>python tools/effects.py play {e(i)}</code></div>")
        out.append("</div>")
    path = os.path.join(OUT, "index.html")
    open(path, "w", encoding="utf-8", newline="\n").write("\n".join(out))
    print(f"{filmed} of {len(all_)} filmed -> {path}")


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    sub.add_parser("play").add_argument("ability")
    sub.add_parser("shoot").add_argument("ids", nargs="*")
    sub.add_parser("index")
    a = p.parse_args()
    if a.cmd == "play":
        play(a.ability)
    elif a.cmd == "shoot":
        shoot(a.ids)
    else:
        index()


if __name__ == "__main__":
    main()
