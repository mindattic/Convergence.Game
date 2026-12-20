"""Film the cast cinematic for the ten reference casters, then assemble the clips for review.

MA:ARCH(GG-T3688 < GG-T2397) Cast cinematic reference films
  Purpose:   play ten fixed casts (one per hero, every cast shape and shot) on a fixed stage and seed, with
             cast.cinematic on and/or off, record each with MindAttic.Capture, then cut named clips and an
             all.mp4 that shows the earlier take beside the new one, so the owner can judge a camera change at full speed.
  Shape:     CASTS = {party: [(n, hero cls, slot-0 entry, label, target)]}, target = self | ally:<cls> | enemy.
             Each take writes one line per cast to <OUT>/logs/takes-<party>.log:
               "<n> <hero> <entry> (<x>, <y>) <secs>s err: ... clip: True None ['<R:\\...mp4>']"
               "shots <n> <arm> [('<Shot>', '<sign>', '<dutch>', '<caster>')]"   (parsed from player.log)
  Flow:      film:     wait for RAM >= 3.3 GB and no Unity editor -> harness.launch (capture video hq, muted)
                       -> scenario camp with the party -> replay start STAGE SEED with cast.cinematic:<arm>
                       -> per cast: guard until the hero may act, setbar slot 0, givemana, set HP so heals show,
                          start a capture clip, issue the use command, wait out the beats -> quit -> read the shots.
             assemble: read every takes-*.log -> per cast cut "<n>-<hero>-<label>-<shot>-on.mp4" with a caption
                       -> hstack with the v1 "on" clip -> concat all pairs into all.mp4.
  Contracts: never touches the owner's mouse or other windows; closes the player after each arm; one player at a time.
             A take whose clip is missing ("Capture is disabled") is refilmed, never faked.
  Files:     tools/cast_film.py (this), tools/harness.py (launch, call, capture), tools/scenario.py (window_size),
             artifacts/feel/cast-cinematic/2026-12-19 (v1), artifacts/feel/cast-cinematic/2026-12-19-v2 (v2 + logs).
  Mockup:    python tools/cast_film.py film swamp-06 7 B 1 7,8,9,10
               -> films Monk Meditate, Black Witch Shadowbolt, Alchemist Firebomb, Paladin Hi-Potion with the cinematic on
             python tools/cast_film.py assemble
               -> 2026-12-19-v2/01-cleric-heal-arc-dutch-on.mp4 ... and all.mp4 (v1 on | v2 on, one pair per cast)
  History:   moved here from a session scratchpad (film2.py, assemble2.py) after the 2026-12-20 crash nearly lost them (GG-T3696).

State on 2026-12-20, after the crash: v2 takes 1-6 are good (filmed 05:36-05:44Z, after the framing fix 354533e0).
Takes 7 and 8 have no clip (capture was off), and 9 and 10 were filmed before 354533e0.
"""
# MA:PLAN(GG-T3688 < GG-T2397): refilm party B with the cinematic on: python tools/cast_film.py film swamp-06 7 B 1 7,8,9,10
#   (Monk and Black Witch had no clip, Alchemist and Paladin predate the framing fix); check each log line shows clip: True.
# MA:PLAN(GG-T3688 < GG-T2397): python tools/cast_film.py assemble, look at all.mp4 at full speed for snaps,
#   show the owner with the preview skill, then close GG-T3688 (this unblocks GG-T3689 and GGS-T160) and delete both markers.
import ast
import json
import os
import re
import subprocess
import sys
import threading
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools"))

FFMPEG = r"C:\ProgramData\chocolatey\bin\ffmpeg.exe"
V1 = os.path.join(ROOT, "artifacts", "feel", "cast-cinematic", "2026-12-19")
OUT = os.path.join(ROOT, "artifacts", "feel", "cast-cinematic", "2026-12-19-v2")
LOGS = os.path.join(OUT, "logs")
FONT = "C\\:/Windows/Fonts/arialbd.ttf"

PARTIES = {
    "A": ["cleric", "redmage", "barbarian", "sister", "drifter", "knight"],
    "B": ["monk", "blackwitch", "alchemist", "paladin"],
}
# (n, hero cls, entry for slot 0, label, target: self | ally:<cls> | enemy)
CASTS = {
    "A": [(1, "cleric", "heal", "heal", "ally:barbarian"),
          (2, "redmage", "fireball", "fireball", "enemy"),
          (3, "barbarian", "barbarian_hurl_axe", "hurl-axe", "enemy"),
          (4, "sister", "mass_heal", "mass-heal", "self"),
          (5, "drifter", "drifter_frostnova", "frostnova", "enemy"),
          (6, "knight", "item:healing_potion_basic", "potion", "self")],
    "B": [(7, "monk", "meditate", "meditate", "self"),
          (8, "blackwitch", "blackwitch_shadowbolt", "shadowbolt", "enemy"),
          (9, "alchemist", "alchemist_firebomb", "firebomb", "enemy"),
          (10, "paladin", "item:hi_potion", "hi-potion", "ally:monk")],
}
LABELS = {c[0]: (c[1], c[3]) for party in CASTS.values() for c in party}


class Log:
    """Collects a take's lines, printing each as it comes, and appends them to its party's log file."""

    def __init__(self, party):
        self.path = os.path.join(LOGS, f"takes-{party}.log")
        self.lines = []

    def __call__(self, *parts):
        line = " ".join(str(p) for p in parts)
        print(line, flush=True)
        self.lines.append(line)

    def save(self):
        os.makedirs(LOGS, exist_ok=True)
        with open(self.path, "a", encoding="utf-8") as f:
            f.write("\n".join(self.lines) + "\n")


def wait_for_room(log):
    """Hold until 3.3 GB of RAM is free and no Unity editor runs, so filming never starves a build (checks for 30 min)."""
    for _ in range(120):
        out = subprocess.run(["powershell", "-NoProfile", "-Command",
                              "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024); "
                              "[int][bool](Get-Process Unity -ErrorAction SilentlyContinue)"],
                             capture_output=True, text=True).stdout.split()
        if len(out) == 2 and int(out[0]) >= 3300 and out[1] == "0":
            return
        log("  waiting for RAM / builds", out)
        time.sleep(15)


def film_one(harness, scenario, devices, stage, seed, party, arm, n, log):
    """Film cast n of party with cast.cinematic set to arm (1 on, 0 off) in a fresh player, then quit it."""
    def units():
        return harness.call("state").get("battle", {}).get("units", [])

    def wait_idle():
        for _ in range(40):
            if not harness.call("state").get("battle", {}).get("busy"):
                return
            time.sleep(0.5)

    wait_for_room(log)
    run = f"feel-cast-film2-{n:02d}{arm}"
    ww, wh = scenario.window_size(devices.DEFAULT)
    harness.launch(run, ww, wh, extra=["-capture", "video", "hq"], muted=True, kill_existing=True)
    time.sleep(5)
    log("capture", harness.capture("status"))
    harness.call("scenario", spec=json.dumps({"target": "camp", "party": PARTIES[party]}))
    time.sleep(3)
    r = harness.call("replay", op="start", stage=stage, seed=seed, dials=f"cast.cinematic:{arm},core.recharge-start:1")
    log("start", arm, str(r)[:120])
    time.sleep(2.0)
    _, hero, entry, label, target = next(c for c in CASTS[party] if c[0] == n)
    h, us = None, []
    for _ in range(6):
        us = units()
        h = next((u for u in us if u.get("cls") == hero), None)
        if not h or "TooLittleTime" not in (h.get("bar") or [""])[0] and h.get("may_act"):
            break
        log("  guard: ", hero, h.get("bar"), h.get("may_act"))
        harness.call("replay", op="cmd", json=json.dumps({"type": "guard", "held": 0}))
        wait_idle()
        time.sleep(0.8)
    if not h:
        log("no hero", hero, [(u.get("cls"), u.get("Id")) for u in us])
    else:
        log("hero", n, h["Id"])
        harness.call("setbar", unit=h["Id"], slot=0, entry=entry)
        harness.call("givemana", n=12)
        # Wound whoever a heal lands on, so the heal numbers show.
        wounded = {1: ["barbarian"], 10: ["monk"]}.get(n, [])
        for u in us:
            if u.get("cls") in wounded:
                harness.call("devhp", unit=u["Id"], hp=max(1, u.get("Hp", 40) // 3))
            elif n == 4 and u.get("team") == "Hero" and u.get("cls") != "sister":
                harness.call("devhp", unit=u["Id"], hp=max(1, u.get("Hp", 40) * 2 // 3))
        hx, hy = h["x"], h["y"]
        if target == "self":
            tx, ty = hx, hy
        elif target.startswith("ally:"):
            a = next(u for u in us if u.get("cls") == target[5:])
            tx, ty = a["x"], a["y"]
        else:
            foe = min((u for u in us if u.get("team") != "Hero"), key=lambda u: abs(u["x"] - hx) + abs(u["y"] - hy))
            tx, ty = foe["x"], foe["y"]
        time.sleep(1.5)
        tag = f"{n:02d}-{hero}-{label}-{'on' if arm else 'off'}"
        res = {}
        th = threading.Thread(target=lambda: res.update(clip=harness.capture("clip", timeout=60, after=11, tag=tag)))
        th.start()
        time.sleep(0.4)
        t0 = time.time()
        r = harness.call("replay", op="cmd", json=json.dumps({"type": "use", "hero": h["Id"], "slot": 0, "target": [tx, ty]}))
        dt = time.time() - t0
        th.join()
        err = r.get("error") if isinstance(r, dict) else r
        b = harness.call("state").get("battle", {})
        c = res.get("clip") or {}
        log(n, hero, entry, (tx, ty), f"{dt:.1f}s", "err:", err, "beats:", b.get("beats"), "phase:", b.get("phase"),
            "clip:", c.get("ok"), c.get("error"), [f for f in (c.get("files") or []) if f.endswith(".mp4")])
        wait_idle()
        time.sleep(0.5)
    try:
        harness.call("quit", timeout=3)
    except Exception:
        pass
    time.sleep(4)
    pl = os.path.join(ROOT, "artifacts", run, "player.log")
    text = open(pl, encoding="utf-8", errors="replace").read() if os.path.exists(pl) else ""
    shots = re.findall(r"\[cast-cinematic\] shot (\w+) sign (-?\d) dutch (\w+) caster (-?\d+)", text)
    log("shots", n, arm, shots)


def film(stage, seed, party, arms, only=None):
    """Film every cast of party (or only the numbers listed) once per arm, appending the results to takes-<party>.log."""
    import devices
    import harness
    import scenario
    log = Log(party)
    try:
        for c in CASTS[party]:
            if only and c[0] not in only:
                continue
            for arm in arms:
                film_one(harness, scenario, devices, stage, seed, party, arm, c[0], log)
    finally:
        log.save()


def read_takes():
    """Latest good clip, shot list and hero unit id per cast, from every takes-*.log (later lines win)."""
    takes, shots, ids = {}, {}, {}
    for name in sorted(os.listdir(LOGS)) if os.path.isdir(LOGS) else []:
        if not name.startswith("takes-"):
            continue
        for line in open(os.path.join(LOGS, name), encoding="utf-8", errors="replace"):
            m = re.match(r"(\d+) (\w+) (\S+) .*'(R:[^']+\.mp4)'", line)
            if m:
                takes[int(m.group(1))] = m.group(4).replace("\\\\", "\\")
            m = re.match(r"shots (\d+) 1 (\[.*\])", line)
            if m:
                shots[int(m.group(1))] = ast.literal_eval(m.group(2))
            m = re.match(r"hero (\d+) (\d+)", line)
            if m:
                ids[int(m.group(1))] = m.group(2)
    return takes, shots, ids


def assemble():
    """Cut each cast's v2 "on" clip with its shot name, pair it with the v1 clip, and concatenate the pairs into all.mp4."""
    takes, shots, ids = read_takes()
    os.makedirs(OUT, exist_ok=True)
    pairs = []
    missing = [n for n in sorted(LABELS) if n not in takes]
    for n in sorted(takes):
        hero, label = LABELS[n]
        picked = [s for s in shots.get(n, []) if ids.get(n) is None or s[3] == ids[n]] or shots.get(n, [])
        shot = picked[-1] if picked else ("unknown", "1", "False", "")
        sname = shot[0].lower() + ("-dutch" if shot[2] == "True" else "")
        name = os.path.join(OUT, f"{n:02d}-{hero}-{label}-{sname}-on.mp4")
        cap = f"v2 {hero} - {label} - {sname}"
        vf = (f"fps=30,drawtext=fontfile='{FONT}':text='{cap}':x=10:y=h-40:fontsize=22:fontcolor=white:box=1:"
              "boxcolor=black@0.6:boxborderw=6,scale=trunc(iw/2)*2:trunc(ih/2)*2")
        subprocess.run([FFMPEG, "-hide_banner", "-loglevel", "error", "-y", "-i", takes[n], "-an", "-vf", vf,
                        "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p",
                        "-movflags", "+faststart", name], check=True)
        v1 = os.path.join(V1, f"{n:02d}-{hero}-{label}-on.mp4")
        if os.path.exists(v1):
            sbs = os.path.join(OUT, f"{n:02d}-{hero}-{label}-v1-vs-v2.mp4")
            subprocess.run([FFMPEG, "-hide_banner", "-loglevel", "error", "-y", "-i", v1, "-i", name, "-filter_complex",
                            "[0:v]scale=-2:1280,setsar=1[a];[1:v]scale=-2:1280,setsar=1[b];"
                            "[a][b]hstack=inputs=2:shortest=1,fps=30[v]", "-map", "[v]",
                            "-c:v", "libx264", "-crf", "21", "-pix_fmt", "yuv420p", "-movflags", "+faststart", sbs],
                           check=True)
            pairs.append(sbs)
        print(n, hero, label, sname, name)
    if pairs:
        lst = os.path.join(LOGS, "concat.txt")
        with open(lst, "w", encoding="utf-8") as f:
            f.write("".join(f"file '{p}'\n" for p in pairs))
        subprocess.run([FFMPEG, "-hide_banner", "-loglevel", "error", "-y", "-f", "concat", "-safe", "0", "-i", lst,
                        "-c", "copy", "-movflags", "+faststart", os.path.join(OUT, "all.mp4")], check=True)
        print("all.mp4")
    if missing:
        print("no clip yet for casts", missing)


def main(argv):
    if len(argv) >= 5 and argv[0] == "film":
        only = {int(x) for x in argv[5].split(",")} if len(argv) > 5 else None
        film(argv[1], int(argv[2]), argv[3], [int(x) for x in argv[4].split(",")], only)
    elif argv[:1] == ["assemble"]:
        assemble()
    else:
        print(__doc__.split("\n")[0])
        print("usage: cast_film.py film STAGE SEED PARTY ARMS [CASTS] | cast_film.py assemble")
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
