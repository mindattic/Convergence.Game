"""
GG-T1802: show the owner a spot in the game without playing to it.

    python tools/scenario.py <preset|target> [--spec file.json] [--device iphone15pro|<device>|<shape>] [--replace] [--build] [--no-show]

A preset is tools/scenarios/<name>.json; a target is first-boss, boss:N, boss:<class>, final-boss, stage:<id>,
region:<theme>[:<entry>] (that region's list at the entry), screen:<id>, lab:<room> (GG-T3348: a feel lab room, dev builds
only, e.g. lab:empty; docs/FEEL_LAB.md) or camp. --spec runs a spec file instead. A spec's "open" (GG-T2129) opens a state on
the landed screen with no taps: "abilities:consumables", "abilities:spells/fire", "info", "scroll:<share>" or "rename:<text>" (a region entry shown
with a long name, for marquee shots: GG-T2734) or "win:trust" (fill the wanderer's trust, then win: GG-T2758; "camp" taps a region list's Make camp row, landing on the camped hub: GG-T2747)
(ScenarioLander.Openers). A spec's "requests" puts test-only requests into content (request-* presets). The player is launched detached on a throwaway
"Scenario" profile, sized like the device with its safe area and camera cutout / screen corners (GG-T2119) applied,
and left open. --device takes any device id in
tools/devices.json or a shape id (its representative device).
"""
import argparse, json, os, re, subprocess, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import devices
import harness

ROOT = harness.ROOT
# device id: (width, height, safe-area top, safe-area bottom), all in device pixels, from tools/devices.json.
DEVICES = {d: devices.screen(d) for d in devices.DEVICES}


def device_arg(name):
    try:
        return devices.device_id(name)
    except ValueError as e:
        raise argparse.ArgumentTypeError(str(e))


def work_area_height():
    try:
        import ctypes
        from ctypes import wintypes
        r = wintypes.RECT()
        ctypes.windll.user32.SystemParametersInfoW(0x30, 0, ctypes.byref(r), 0)
        return r.bottom - r.top
    except Exception:
        return 1392


def window_size(device):
    w, h, _, _ = DEVICES[device]
    k = min(1.0, (work_area_height() - 80) / h)
    return int(w * k) // 2 * 2, int(h * k) // 2 * 2


def tap_px(device, k):
    """GG-T2144: window px of the platform's minimum tap target (48 dp on Android, 44 pt on iOS) for a device drawn at k
    window px per device px; the player reads it as -tapPx, since a desktop player's dpi is the monitor's."""
    _, per_unit, unit = devices.metrics(device)
    return (44 if unit == "pt" else 48) * per_unit * k


def newest_asset():
    newest = 0.0
    for base, _, files in os.walk(os.path.join(ROOT, "Assets")):
        for f in files:
            if not f.endswith(".meta"):
                newest = max(newest, os.path.getmtime(os.path.join(base, f)))
    return newest


def built_at():
    """When the Windows dev player was last built: the newest file under the exe and its _Data folder. GG-T3574: Unity's
    incremental player build rewrites only what changed, so Convergence.exe (the launcher stub) and UnityPlayer.dll keep
    their first-build time forever; the exe's own mtime made every check read stale and --build rebuilt every run."""
    newest = os.path.getmtime(harness.EXE)
    for base, _, files in os.walk(harness._data_dir(harness.EXE)):
        for f in files:
            newest = max(newest, os.path.getmtime(os.path.join(base, f)))
    return newest


def ensure_build(build):
    stale = not os.path.exists(harness.EXE) or built_at() < newest_asset()
    if not stale:
        print("build is up to date")
        return
    if not build:
        print(f"WARNING: {os.path.relpath(harness.EXE, harness.ROOT)} is older than Assets/ (or missing); pass --build to rebuild", flush=True)
        return
    print("building the Windows dev player ...", flush=True)
    r = subprocess.run(["powershell", "-NoProfile", "-File", os.path.join(ROOT, "tools", "unity.ps1"),
                        "-Method", "Convergence.EditorTools.ConvergenceBuild.BuildWindowsDev"])
    if r.returncode:
        sys.exit(f"build failed ({r.returncode})")


def refuse_or_replace(replace):
    others = harness._other_players()
    if not others:
        return
    names = ", ".join(f"PID {pid}" + (f" (run {run})" if run else "") for pid, run in others)
    if not replace:
        sys.exit(f"a Convergence player is already running: {names}. One game instance at a time; pass --replace to close it.")
    try:
        if harness.alive():
            harness.call("quit", timeout=3)
    except Exception:
        pass
    time.sleep(2)
    for pid, _ in harness._other_players():
        subprocess.run(["taskkill", "/F", "/T", "/PID", str(pid)], capture_output=True)
    deadline = time.time() + 10
    while harness._other_players() and time.time() < deadline:
        time.sleep(0.25)
    time.sleep(1)


def bring_to_front(pid):
    ps = f"(New-Object -ComObject WScript.Shell).AppActivate({pid}) | Out-Null"
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, timeout=30)


def read_summary(log, timeout=60):
    end = time.time() + timeout
    while time.time() < end:
        try:
            text = open(log, encoding="utf-8", errors="replace").read()
        except OSError:
            text = ""
        m = re.search(r"\[Scenario\] (\{.*\})", text)
        if m:
            return json.loads(m.group(1))
        failed = re.search(r"\[Scenario\] -scenario .*", text)
        if failed:
            sys.exit("scenario failed: " + failed.group(0))
        time.sleep(0.5)
    return None


def describe(s):
    t = s["target"]
    if t.get("region"):
        what = f"region {t['region']} at {t.get('entry')}"
    elif t.get("screen"):
        what = f"screen {t['screen']}"
    elif t.get("stage"):
        what = f"{t['kind']} {t['stage']}" + (f" wave {t['wave']}" if t.get("wave") else "")
    else:
        what = t["kind"]
    gear = "; ".join(f"{h}: {', '.join(g)}" for h, g in (s.get("gear") or {}).items()) or "none"
    reserve = f" (reserve: {', '.join(s['reserve'])})" if s.get("reserve") else ""
    caravan = f"open, level {s['caravan']}" if s.get("caravanOpen") else "not open"
    return "\n".join([
        f"target:  {what}",
        "party:   " + ", ".join(f"{p['hero']} L{p['level']}" for p in s["party"]) + reserve,
        f"gear:    {gear}",
        f"cleared: {s['cleared']} stages",
        f"caravan: {caravan}",
        f"gold:    {s['gold']}   food: {s['food']}   camp kits: {s.get('campSupplies', 0)}" + ("   camped" if s.get("camped") else "   on the road"),
    ])


def start(arg, device, run):
    harness._ensure_port()
    art = os.path.join(ROOT, "artifacts", run)
    saves = os.path.join(art, "saves")
    os.makedirs(saves, exist_ok=True)
    log = os.path.join(art, "player.log")
    for attempt in range(5):
        if not os.path.exists(log):
            break
        try:
            os.remove(log)
            break
        except PermissionError:
            time.sleep(1)
    else:
        try:
            open(log, "w").close()
            print(f"player.log still locked after retries; truncated {log}")
        except OSError:
            log = os.path.join(art, f"player-{int(time.time())}.log")
            print(f"player.log still locked; logging to {log}")
    ww, wh = window_size(device)
    dw, dh, top, bottom = DEVICES[device]
    cmd = [harness.EXE, "-automation", str(harness.PORT), "-artifacts", art, "-saveRoot", saves,
           "-screen-width", str(ww), "-screen-height", str(wh), "-screen-fullscreen", "0",
           "-logFile", log, "-scenario", arg, "-tapPx", f"{tap_px(device, ww / dw):.2f}"]
    proc = subprocess.Popen(cmd, cwd=ROOT, close_fds=True,
                            creationflags=subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP)
    for _ in range(120):
        if harness.alive():
            break
        time.sleep(0.5)
    else:
        sys.exit("player did not start")
    harness.call("safearea", top=top, bottom=bottom, ref=dh)
    frame = devices.frame(device)
    if frame:
        harness.call("deviceframe", **frame)

    summary = read_summary(log)
    end = time.time() + 30
    screen = None
    while time.time() < end:
        try:
            screen = harness.call("state").get("screen")
        except Exception:
            screen = None
        if screen and screen not in ("splash", "title", "loading"):
            break
        time.sleep(0.5)
    time.sleep(2.5)
    return proc, summary, screen


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter,
                                 epilog="shapes (--device <shape> runs its representative device):\n" + devices.shapes_help()
                                 + "\n\ndevices: " + ", ".join(sorted(DEVICES)))
    ap.add_argument("scenario", nargs="?", help="a preset name or a target")
    ap.add_argument("--spec", help="a spec JSON file instead of a preset or target")
    ap.add_argument("--device", default=devices.DEFAULT, type=device_arg, help="a device id or a shape id (listed below)")
    ap.add_argument("--replace", action="store_true", help="close a running Convergence player first")
    ap.add_argument("--build", action="store_true", help="rebuild the Windows dev player if it is stale")
    ap.add_argument("--no-show", action="store_true", help="skip the preview set")
    a = ap.parse_args()
    arg = os.path.abspath(a.spec) if a.spec else a.scenario
    if not arg:
        ap.error("give a preset, a target or --spec")
    name = re.sub(r"[^A-Za-z0-9_-]+", "-", os.path.splitext(os.path.basename(arg))[0] if a.spec else arg).strip("-")
    # GG-T2591: the built player looks for presets beside its own data folder (Build/Windows), not the project
    # root, so hand it the preset's absolute path when tools/scenarios/<name>.json exists.
    if not a.spec:
        preset = os.path.join(ROOT, "tools", "scenarios", arg if arg.lower().endswith(".json") else arg + ".json")
        if os.path.isfile(preset):
            arg = preset

    refuse_or_replace(a.replace)  # GG-T3765: before the build, which refuses while a player runs from Build/Windows
    ensure_build(a.build)
    run = f"scenario-{name}"
    proc, summary, screen = start(arg, a.device, run)
    ww, wh = window_size(a.device)
    png = harness.shot(run)
    bring_to_front(proc.pid)

    print(f"{name} on {a.device} ({ww}x{wh}), screen: {screen}, player PID {proc.pid}, left open")
    if summary:
        print(describe(summary))
    else:
        print("(no [Scenario] summary in player.log)")
    print("screenshot:", png)
    if not a.no_show:
        subprocess.run(["powershell", "-NoProfile", "-File", r"D:\Projects\MindAttic\mindattic-agent-standard\preview.ps1",
                        "-Title", f"Scenario: {name}", "-Repo", "Convergence.Game", "-File", png])


if __name__ == "__main__":
    main()
