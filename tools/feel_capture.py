"""Side-by-side replay (GG-T3350, feel lab GG-T3347, epic GG-T3335 decision 7; docs/FEEL_LAB.md).

Plays one recorded battle twice through the player's automation server, once per arm, captures a frame at fixed
command steps, and composes the two runs side by side: a PNG per step, one PNG strip of every step, and an MP4 when
ffmpeg is on PATH. Everything goes to artifacts/feel/<date>/<name>/.

An arm is an action economy (Today, SharedBar: "Momentum") or a set of feel dials (FeelDials ids, docs/FEEL_LAB.md):

    python tools/feel_capture.py play RECORD.json --arms Today,SharedBar [--every 2] [--max-steps 20] [--dry-run]
    python tools/feel_capture.py play RECORD.json --dials-a lab.response-flash=0.12 --dials-b lab.response-flash=0.3
    python tools/feel_capture.py play RECORD_A.json --record-b RECORD_B.json            (each arm plays its own record)
    python tools/feel_capture.py compose FRAMES_A FRAMES_B [--out DIR] [--labels A,B]   (no player: frames to strip)
    python tools/feel_capture.py selfcheck                                              (the composer on two fixture frames)

RECORD is a BattleRecorder record (BattleScreen writes them to <artifacts>/records/ or the player's battle-records
folder), or a spec {"stage": "<id>", "seed": N, "actionEconomy": "Today", "turnMode": "...", "commands": [...]} whose
commands are the record's "command" objects (CommandCodec's shape). The replay builds the record's stage, seed, turn
mode and economy on the player's loaded save, so the party is the save's, not the record's; both arms get the same
one, which is what a comparison needs. A command the replay refuses (a hero id the save does not field) is logged and
skipped.

--dry-run prints the plan, the frames each arm would capture, and launches nothing. A real run launches a player
(tools/harness.py launch, artifacts/feel-capture/), so it is the owner's to run, or a scenario run the owner asks for;
agents write and dry-run it, never launch it unasked. The replay endpoint is App/Automation's `replay`
(op=start|cmd|end), dev builds only.
"""
import argparse
import datetime
import json
import os
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FEEL_DIR = os.path.join(ROOT, "artifacts", "feel")
ECONOMIES = ("Today", "SharedBar")  # Core/Battle/ActionEconomy.cs; SharedBar is the Momentum arm
LABEL_BAR = 28
STRIP_SIDE_HEIGHT = 480  # each side of a strip row is scaled to this height


# -- Reading a record ------------------------------------------------------------------------------------------------

def load_replay(path):
    """A record or a spec as {stage, seed, economy, turn_mode, difficulty, commands, source}. A record's refused commands
    (accepted false) stay in, since the record shows the player tried them; the replay skips what the player refuses."""
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    if not isinstance(doc, dict) or not doc.get("stage"):
        raise ValueError(f"{path}: not a battle record or replay spec (no stage)")
    if "turns" in doc:
        commands = [t["command"] for t in doc["turns"] if isinstance(t.get("command"), dict)]
    else:
        commands = list(doc.get("commands") or [])
    bad = [c for c in commands if c.get("type") not in ("move", "use", "guard", "talk", "scene", "dev", "order")]
    if bad:
        raise ValueError(f"{path}: command type(s) CommandCodec cannot read: {sorted({c.get('type') for c in bad})}")
    return {
        "path": path,
        "stage": doc["stage"],
        "seed": int(doc.get("seed", 0)),
        "economy": doc.get("actionEconomy") or "Today",
        "turn_mode": doc.get("turnMode"),
        "difficulty": doc.get("difficulty") or None,
        "commands": commands,
        "source": doc.get("source", "spec"),
    }


def parse_dials(text):
    """'id=v,id=v' -> {id: float}."""
    dials = {}
    for pair in filter(None, (p.strip() for p in (text or "").split(","))):
        key, sep, value = pair.partition("=")
        if not sep or not key:
            raise argparse.ArgumentTypeError(f"dial '{pair}' is not id=value")
        dials[key] = float(value)
    return dials


def steps_for(n_commands, every, max_steps):
    """The command counts after which a frame is taken: 0 (the opening), every Nth, and the last."""
    last = n_commands if max_steps is None else min(n_commands, max_steps)
    steps = list(range(0, last + 1, max(1, every)))
    if steps[-1] != last:
        steps.append(last)
    return steps


def build_arms(args):
    """Two arms: {label, replay, economy, dials}."""
    a = load_replay(args.record)
    b = load_replay(args.record_b) if args.record_b else a
    arms = [{"label": "A", "replay": a, "economy": a["economy"], "dials": {}},
            {"label": "B", "replay": b, "economy": b["economy"], "dials": {}}]
    if args.arms:
        names = [x.strip() for x in args.arms.split(",")]
        if len(names) != 2 or any(n not in ECONOMIES for n in names):
            sys.exit(f"--arms takes two of {', '.join(ECONOMIES)}, e.g. Today,SharedBar")
        for arm, name in zip(arms, names):
            arm["economy"], arm["label"] = name, name
    if args.dials_a or args.dials_b:
        arms[0]["dials"], arms[1]["dials"] = parse_dials(args.dials_a), parse_dials(args.dials_b)
        if not args.arms:
            arms[0]["label"], arms[1]["label"] = "dials A", "dials B"
    if not args.arms and not (args.dials_a or args.dials_b) and not args.record_b:
        sys.exit("nothing differs between the arms: give --arms, --dials-a/--dials-b or --record-b")
    return arms


def plan(args, arms):
    lines = []
    for arm in arms:
        r = arm["replay"]
        steps = steps_for(len(r["commands"]), args.every, args.max_steps)
        dials = ", ".join(f"{k}={v:g}" for k, v in arm["dials"].items()) or "the device's own"
        mode = r["turn_mode"] or "the profile's"
        lines.append(f"arm {arm['label']}: {os.path.basename(r['path'])} ({r['source']}), stage {r['stage']}, seed {r['seed']}, "
                     f"economy {arm['economy']}, turn mode {mode}, dials {dials}")
        lines.append(f"  {len(r['commands'])} command(s); {len(steps)} frame(s) after command(s): {', '.join(map(str, steps))}")
        for s in steps:
            what = "opening" if s == 0 else describe(r["commands"][s - 1])
            lines.append(f"    step-{s:03d}.png  {what}")
    return lines


def describe(cmd):
    t = cmd.get("type")
    if t == "move":
        return f"move hero {cmd.get('hero')} along {len(cmd.get('path') or [])} tile(s)"
    if t == "use":
        return f"hero {cmd.get('hero')} uses slot {cmd.get('slot')} at {cmd.get('target')}"
    if t == "order":
        return f"order {cmd.get('order')}"
    return t


# -- Playing an arm --------------------------------------------------------------------------------------------------

def play_arm(harness, arm, steps, frames_dir):
    """Replays the arm's commands and takes step-NNN.png after each command count in steps; returns the frame paths."""
    r = arm["replay"]
    os.makedirs(frames_dir, exist_ok=True)
    harness.call("autoplay", on="0")
    start = harness.call("replay", op="start", stage=r["stage"], seed=r["seed"], economy=arm["economy"],
                         turnmode=r["turn_mode"], difficulty=r["difficulty"],
                         dials=",".join(f"{k}:{v:g}" for k, v in arm["dials"].items()) or None)
    if isinstance(start, dict) and start.get("error"):
        raise RuntimeError(f"arm {arm['label']}: replay start refused: {start['error']}")
    harness.call("autoplay", on="0")
    frames, done = [], 0
    try:
        for s in steps:
            while done < s:
                reply = harness.call("replay", op="cmd", json=json.dumps(r["commands"][done], separators=(",", ":")))
                if isinstance(reply, dict) and reply.get("error"):
                    print(f"  [{arm['label']}] command {done + 1} skipped: {reply['error']}", flush=True)
                done += 1
            shot = harness.call("screenshot", name=f"feel-{arm['label']}-{s:03d}".replace(" ", "-"))
            src = shot.get("file") if isinstance(shot, dict) else None
            if not src or not os.path.exists(src):
                raise RuntimeError(f"arm {arm['label']}: screenshot at step {s} failed: {shot}")
            dst = os.path.join(frames_dir, f"step-{s:03d}.png")
            shutil.copyfile(src, dst)
            frames.append(dst)
    finally:
        harness.call("replay", op="end")
    return frames


def play(args):
    arms = build_arms(args)
    for line in plan(args, arms):
        print(line)
    if args.dry_run:
        print("dry run: no player launched")
        return 0
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import harness
    name = args.name or datetime.datetime.now().strftime("%H%M%S")
    out = os.path.join(FEEL_DIR, datetime.date.today().isoformat(), name)
    harness.launch("feel-capture")
    dirs = []
    try:
        for i, arm in enumerate(arms):
            steps = steps_for(len(arm["replay"]["commands"]), args.every, args.max_steps)
            d = os.path.join(out, f"{'ab'[i]}-{safe(arm['label'])}")
            print(f"arm {arm['label']}: {len(steps)} frame(s) -> {d}", flush=True)
            play_arm(harness, arm, steps, d)
            dirs.append(d)
    finally:
        harness._quit_launched()  # the player this run launched goes away, finished or failed
    result = compose(dirs[0], dirs[1], out, (arms[0]["label"], arms[1]["label"]))
    print(json.dumps(result, indent=2))
    return 0


def safe(text):
    return "".join(c if c.isalnum() or c in "-_" else "-" for c in text).strip("-") or "arm"


# -- Composing -------------------------------------------------------------------------------------------------------

def _font(size):
    from PIL import ImageFont
    for name in ("arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def side_by_side(a, b, labels, title=None):
    """One image: a on the left, b on the right at a's height, a label bar over each."""
    from PIL import Image, ImageDraw
    h = max(a.height, b.height)
    a = a if a.height == h else a.resize((round(a.width * h / a.height), h))
    b = b if b.height == h else b.resize((round(b.width * h / b.height), h))
    gap = 8
    img = Image.new("RGB", (a.width + gap + b.width, h + LABEL_BAR), (16, 16, 20))
    img.paste(a.convert("RGB"), (0, LABEL_BAR))
    img.paste(b.convert("RGB"), (a.width + gap, LABEL_BAR))
    draw, font = ImageDraw.Draw(img), _font(LABEL_BAR - 10)
    draw.text((6, 4), labels[0] + (f"  {title}" if title else ""), fill=(235, 220, 160), font=font)
    draw.text((a.width + gap + 6, 4), labels[1], fill=(235, 220, 160), font=font)
    return img


def frame_pairs(dir_a, dir_b):
    """(name, path_a, path_b) for every PNG name both folders hold, in name order; names only one side has are listed."""
    names_a = {f for f in os.listdir(dir_a) if f.lower().endswith(".png")}
    names_b = {f for f in os.listdir(dir_b) if f.lower().endswith(".png")}
    both = sorted(names_a & names_b)
    return [(n, os.path.join(dir_a, n), os.path.join(dir_b, n)) for n in both], sorted(names_a ^ names_b)


def compose(dir_a, dir_b, out, labels=("A", "B")):
    """Pairs the frames of two folders by name: pairs/<name> side by side, strip.png (every pair, one row each) and,
    with ffmpeg on PATH, side-by-side.mp4 (one pair a second). Returns what it wrote."""
    from PIL import Image
    pairs, unpaired = frame_pairs(dir_a, dir_b)
    if not pairs:
        raise RuntimeError(f"no frame names in common between {dir_a} and {dir_b}")
    pair_dir = os.path.join(out, "pairs")
    os.makedirs(pair_dir, exist_ok=True)
    rows, written = [], []
    for name, pa, pb in pairs:
        with Image.open(pa) as a, Image.open(pb) as b:
            img = side_by_side(a, b, labels, os.path.splitext(name)[0])
        path = os.path.join(pair_dir, name)
        img.save(path)
        written.append(path)
        k = min(1.0, (STRIP_SIDE_HEIGHT + LABEL_BAR) / img.height)
        rows.append(img if k == 1.0 else img.resize((round(img.width * k), round(img.height * k))))
    width = max(r.width for r in rows)
    strip = Image.new("RGB", (width, sum(r.height for r in rows) + 4 * (len(rows) - 1)), (0, 0, 0))
    y = 0
    for r in rows:
        strip.paste(r, (0, y))
        y += r.height + 4
    strip_path = os.path.join(out, "strip.png")
    strip.save(strip_path)
    result = {"pairs": len(written), "pair_dir": pair_dir, "strip": strip_path, "unpaired": unpaired, "mp4": None}
    ffmpeg = shutil.which("ffmpeg")
    if ffmpeg and len(written) > 0:
        mp4 = os.path.join(out, "side-by-side.mp4")
        listing = os.path.join(out, "frames.txt")
        with open(listing, "w", encoding="utf-8") as f:
            for p in written + written[-1:]:  # the concat demuxer drops the last entry's duration without a repeat
                f.write(f"file '{p.replace(os.sep, '/')}'\nduration 1\n")
        r = subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", listing,
                            "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2,format=yuv420p", "-r", "30", "-c:v", "libx264", mp4],
                           capture_output=True, text=True)
        if r.returncode == 0:
            result["mp4"] = mp4
        else:
            result["mp4_error"] = r.stderr.strip()[-400:]
    return result


def selfcheck():
    """The composer on two generated fixture frames (and one unpaired frame): checks the pair's size, the strip and the
    unpaired list. No player, no ffmpeg needed (an MP4 is checked only when ffmpeg is on PATH)."""
    from PIL import Image
    work = tempfile.mkdtemp(prefix="feel_capture_selfcheck_")
    try:
        da, db, out = (os.path.join(work, n) for n in ("a", "b", "out"))
        os.makedirs(da)
        os.makedirs(db)
        Image.new("RGB", (60, 100), (200, 40, 40)).save(os.path.join(da, "step-000.png"))
        Image.new("RGB", (30, 50), (40, 40, 200)).save(os.path.join(db, "step-000.png"))  # half size: scaled to A's height
        Image.new("RGB", (60, 100), (0, 0, 0)).save(os.path.join(da, "step-001.png"))  # B has no step-001
        result = compose(da, db, out, ("Today", "SharedBar"))
        assert result["pairs"] == 1, result
        assert result["unpaired"] == ["step-001.png"], result
        with Image.open(os.path.join(result["pair_dir"], "step-000.png")) as pair:
            assert pair.size == (60 + 8 + 60, 100 + LABEL_BAR), pair.size
            assert pair.getpixel((30, LABEL_BAR + 50)) == (200, 40, 40), "A belongs on the left"
            assert pair.getpixel((60 + 8 + 30, LABEL_BAR + 50)) == (40, 40, 200), "B belongs on the right"
        with Image.open(result["strip"]) as strip:
            assert strip.size == (128, 100 + LABEL_BAR), strip.size
        if shutil.which("ffmpeg"):
            assert result["mp4"] and os.path.getsize(result["mp4"]) > 0, result
        assert steps_for(5, 2, None) == [0, 2, 4, 5] and steps_for(5, 1, 3) == [0, 1, 2, 3] and steps_for(0, 1, None) == [0]
        print("feel_capture selfcheck: ok")
        return 0
    finally:
        shutil.rmtree(work, ignore_errors=True)


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    pl = sub.add_parser("play", help="replay a record twice and compose the frames")
    pl.add_argument("record")
    pl.add_argument("--record-b", help="arm B plays this record instead of the first")
    pl.add_argument("--arms", help="two action economies, e.g. Today,SharedBar")
    pl.add_argument("--dials-a", help="feel dials for arm A: id=value,id=value")
    pl.add_argument("--dials-b", help="feel dials for arm B: id=value,id=value")
    pl.add_argument("--every", type=int, default=1, help="a frame every N commands (default 1)")
    pl.add_argument("--max-steps", type=int, help="stop after this many commands")
    pl.add_argument("--name", help="the run's folder under artifacts/feel/<date>/ (default the time)")
    pl.add_argument("--dry-run", action="store_true", help="print the plan and the frames; launch nothing")
    co = sub.add_parser("compose", help="compose two frame folders side by side")
    co.add_argument("frames_a")
    co.add_argument("frames_b")
    co.add_argument("--out", help="default artifacts/feel/<date>/compose-<time>")
    co.add_argument("--labels", default="A,B")
    sub.add_parser("selfcheck", help="the composer on two fixture frames")
    args = p.parse_args(argv)
    if args.cmd == "play":
        return play(args)
    if args.cmd == "compose":
        out = args.out or os.path.join(FEEL_DIR, datetime.date.today().isoformat(), "compose-" + datetime.datetime.now().strftime("%H%M%S"))
        labels = tuple((args.labels.split(",") + ["B"])[:2])
        print(json.dumps(compose(args.frames_a, args.frames_b, out, labels), indent=2))
        return 0
    return selfcheck()


if __name__ == "__main__":
    sys.exit(main())
