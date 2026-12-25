"""Only Convergence.Studio puts assets in the game (GGS-T201): its record of them, tools/asset_record.json, checked and kept.

    findings()                      # check_assets.py: every guarded file under Resources the record doesn't agree with
    record = recorder()             # a tool here that writes assets: call before writing (exits if the Studio isn't there)
    record(written_path, ...)       # and right after, naming only what it wrote

The Studio writes the record with each asset it writes; its AssetRecordStore.cs describes the file. Never edit it, or run
a tool to bless a hand edit: put the file in with cnv. What it leaves out is its "notGuarded" list, plus every
git-ignored file (the licensed audio private-assets.ps1 copies in). A Git LFS pointer counts by its oid, which is the
SHA-256 of the file it stands for.
"""
import fnmatch
import hashlib
import importlib.util
import json
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES_REL = "Assets/Convergence/Resources"
RESD = os.path.join(ROOT, *RES_REL.split("/"))
RECORD = os.path.join(ROOT, "tools", "asset_record.json")
LFS_OID = re.compile(rb"^oid sha256:([0-9a-f]{64})\r?$", re.M)


def digest(path):
    with open(path, "rb") as f:
        data = f.read()
    if len(data) < 1024 and data.startswith(b"version https://git-lfs.github.com/spec/"):
        oid = LFS_OID.search(data)
        if oid:
            return oid.group(1).decode()
    return hashlib.sha256(data).hexdigest()


def ignored(rels):
    """Those of rels git ignores (a tracked file never is)."""
    if not rels:
        return set()
    r = subprocess.run(["git", "-C", ROOT, "check-ignore", "-z", "--stdin"], capture_output=True,
                       input="\0".join(f"{RES_REL}/{rel}" for rel in rels).encode())
    if r.returncode not in (0, 1):   # 1: none is ignored
        raise SystemExit(f"asset guard: git check-ignore failed: {r.stderr.decode(errors='replace').strip()}")
    return {p[len(RES_REL) + 1:] for p in r.stdout.decode().split("\0") if p}


def command(rel):
    """The cnv command that puts this file in the game and records it."""
    folder, name = os.path.split(rel)
    stem, ext = os.path.splitext(name)
    if folder == "Audio/Sfx":
        return f"cnv asset sfx {stem} <audio>"
    if folder == "Audio/Music":
        return f"cnv asset music {stem} <audio> (a new track: cnv asset music-add)"
    if folder == "Vfx" and ext == ".prefab":
        return f"cnv asset vfx put {stem} <prefab>"
    if rel in ("Credits.txt", "Legal/ThirdPartyNotices.txt"):
        return "python tools/credits.py --write"
    if folder in PUT_FOLDERS and ext.lower() in (".png", ".jpg"):
        kind = "portraitmasks" if folder == "Portraits" and stem.endswith("-mask") else folder.replace("/", "").lower()
        return f"cnv asset put {kind} {name} <image>"
    return f'cnv asset file put "{rel}" <file>'


PUT_FOLDERS = ("AbilityIcons", "Backgrounds", "Icons", "ItemIcons", "Portraits", "StatusIcons", "Tiles", "Tutorial",
               "UI", "UI/Icons")


def findings():
    """One line per guarded file that is unrecorded, changed or gone."""
    try:
        with open(RECORD, encoding="utf-8-sig") as f:
            data = json.load(f)
        patterns, recorded = [p.lower() for p in data["notGuarded"]], data["assets"]
    except (OSError, ValueError, KeyError) as e:
        return [f"tools/asset_record.json is not readable ({e}): restore it with git"]

    def guarded(rel):
        return not any(fnmatch.fnmatchcase(rel.lower(), p) for p in patterns)

    now = {}
    for top, _, files in os.walk(RESD):
        for name in files:
            rel = os.path.relpath(os.path.join(top, name), RESD).replace("\\", "/")
            if guarded(rel):
                now[rel] = digest(os.path.join(top, name))
    wrong = {rel: "is not in the record" if rel not in recorded else "is not the file the Studio put there"
             for rel, h in now.items() if recorded.get(rel) != h}
    wrong.update({rel: "is recorded but gone; restore it with git, and to change it" for rel in recorded if rel not in now and guarded(rel)})
    skip = ignored(sorted(wrong))
    return [f"{rel} {why}: {command(rel)}" for rel, why in sorted(wrong.items()) if rel not in skip]


def recorder():
    """record(*written) into this checkout's record, by the Studio's own tools/asset_record.py: $CONVERGENCE_STUDIO, else the
    Convergence.Studio beside this checkout or, in a worktree, beside the main one."""
    places = [os.environ.get("CONVERGENCE_STUDIO"), os.path.join(os.path.dirname(ROOT), "Convergence.Studio")]
    git = subprocess.run(["git", "-C", ROOT, "rev-parse", "--path-format=absolute", "--git-common-dir"],
                         capture_output=True, text=True)
    if git.returncode == 0:
        places.append(os.path.join(os.path.dirname(os.path.dirname(git.stdout.strip())), "Convergence.Studio"))
    path = next((p for p in (os.path.join(d, "tools", "asset_record.py") for d in places if d) if os.path.isfile(p)), None)
    if not path:
        sys.exit("This writes game assets, which Convergence.Studio must record: check it out beside this repo or set "
                 "CONVERGENCE_STUDIO. Nothing was written.")
    spec = importlib.util.spec_from_file_location("studio_asset_record", path)
    studio = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(studio)
    return lambda *written: studio.update(ROOT, written)
