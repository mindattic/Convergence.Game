"""The owner's sign-off of every shipped asset, and the gate that keeps an unsigned one from being published (GG-T3718).

    python tools/signoff.py status                              # counts per kind and state
    python tools/signoff.py list [--kind portraits] [--state pending] [--json]
    python tools/signoff.py approve <id...> --by <name> [--note "..."]     # the owner's act only, never an agent's
    python tools/signoff.py reject <id...> --by <name> [--note "..."]
    python tools/signoff.py check [--product prologue|fall-of-somnolith] [--json]   # exit 1 when anything is unsigned

--root <checkout> points every command at a copy. docs/signoff/README.md is the full contract.

MA:ARCH
  Purpose:   one ledger the Studio (or this CLI) writes and the release build reads, so nothing ships that the owner
             has not judged in the form it ships.
  Flow:      Assets/Convergence/Resources and AppIcon files, docs/store images + Content/cinematics.json -> scan() -> {asset id: Asset(files, hash)}
             docs/signoff/signoff.json -> load_ledger() -> state_of(asset, entry): pending | approved | changed | rejected
             approve/reject -> save_ledger(); check -> exit code -> tools/build.ps1 (release builds) -> tools/release.ps1.
  Contracts: an asset is what the owner judges as one thing; its id is '<kind>:<name>', kind and name being the Studio
             asset manifest's (Convergence.Studio.Core AssetManifest.KindOf / IdOf) so both sides name it alike.
             Absent from the ledger = pending. Approved with another hash = changed = unsigned.
             approve/reject name each asset, never a pattern, and nothing here approves on its own.
  Files:     tools/signoff.py (this), docs/signoff/signoff.json (ledger), docs/signoff/README.md (contract).
"""
import argparse
import datetime
import glob
import hashlib
import json
import os
import re
import sys
from collections import Counter, namedtuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import asset_names  # noqa: E402
import release_products  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join("Assets", "Convergence")
LEDGER = os.path.join("docs", "signoff", "signoff.json")

# kind -> its folder under Resources. The kind is that folder lowercased (Audio/X: X), as the Studio names it.
FOLDERS = {
    "portraits": "Portraits", "abilityicons": "AbilityIcons", "itemicons": "ItemIcons", "statusicons": "StatusIcons",
    "icons": "Icons", "ui": "UI", "tiles": "Tiles", "backgrounds": "Backgrounds", "roads": "Roads", "skies": "Skies",
    "sky": "Sky", "somnolith": "Somnolith", "tutorial": "Tutorial", "music": "Audio/Music", "sfx": "Audio/Sfx",
    "vfx": "Vfx", "fonts": "Fonts",
}
# kind -> its folder in the checkout: what a store or a home screen shows of the game, outside Resources.
APPICON = "appicon"
OUTSIDE = {APPICON: os.path.join(GAME, "AppIcon"), "store": os.path.join("docs", "store")}
EFFECT = "effect"
# The ability kinds that must have an effect record (Core CastEffectSheet).
CASTABLE = ("Skill", "Spell", "Item")
KINDS = [*FOLDERS, *OUTSIDE, EFFECT]
ASSET_EXTS = {".png", ".jpg", ".jpeg", ".ogg", ".mp3", ".wav", ".prefab", ".fbx", ".ttf", ".otf"}
TEXT_EXTS = {".prefab", ".mat", ".shader", ".controller", ".anim", ".asset", ".json", ".txt"}
# Files that only make sense with another: a breed's recolour mask, and a model's extra texture maps.
MASK = re.compile(r"^(.*-\d\d)-mask$")
# One icon is baked at many sizes: app-icon-ios-1024-00 and app-icon-ios-20-00 are both app-icon-ios.
ICON_SIZE = re.compile(r"^(.*?)(?:-\d+)?-\d\d$")
MAP = re.compile(r"^(.*)-(?:metallic|normal)(-\d\d)$")

STATES = ("pending", "changed", "rejected", "approved")
FIELDS = ("state", "hash", "by", "at", "note")

Asset = namedtuple("Asset", "id kind files hash")


class SignoffError(Exception):
    pass


def read(path):
    with open(path, "rb") as f:
        data = f.read()
    return data.replace(b"\r\n", b"\n") if os.path.splitext(path)[1].lower() in TEXT_EXTS else data


def digest(root, files):
    h = hashlib.sha256()
    for f in sorted(files):
        h.update(read(os.path.join(root, f)))
    return h.hexdigest()


def asset_name(kind, key):
    """The asset a file belongs to, from its path under the kind's folder without the extension."""
    for companion in (MASK, MAP):
        m = companion.match(key)
        if m:
            key = "".join(m.groups())
    if kind == APPICON and (m := ICON_SIZE.match(key)):
        return m.group(1)
    if kind == "sfx":
        parsed = asset_names.parse(key)
        key = parsed[0] if parsed else key
    return key


GUID = re.compile(rb"guid: ([0-9a-f]{32})")


class Prefabs:
    """What a prefab draws with: the materials, textures, meshes and shaders under Assets/Convergence it leads to."""

    def __init__(self, root):
        self.root = root
        self.uses = {}
        self.by_guid = {}
        for meta in glob.glob(os.path.join(glob.escape(os.path.join(root, GAME)), "**", "*.meta"), recursive=True):
            path = meta[:-len(".meta")]
            if not os.path.isfile(path) or path.endswith(".cs"):
                continue
            with open(meta, "rb") as f:
                m = GUID.search(f.read(400))
            if m:
                self.by_guid[m.group(1)] = rel(root, path)

    def direct(self, file):
        if file not in self.uses:
            found = GUID.findall(read(os.path.join(self.root, file))) if os.path.splitext(file)[1].lower() in TEXT_EXTS else []
            self.uses[file] = {self.by_guid[g] for g in found if g in self.by_guid}
        return self.uses[file]

    def closure(self, file):
        seen, todo = {file}, [file]
        while todo:
            new = self.direct(todo.pop()) - seen
            seen |= new
            todo.extend(new)
        return seen


def rel(root, path):
    return os.path.relpath(path, root).replace("\\", "/")


def load_json(path):
    try:
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)
    except ValueError as e:
        raise SignoffError(f"{path} is not readable JSON: {e}")


def content(root, name):
    return os.path.join(root, GAME, "Resources", "Content", name)


def effect_records(root):
    """{ability id: its cast effect record}, or None while Content/cinematics.json doesn't exist."""
    path = content(root, "cinematics.json")
    return {r["Id"]: r for r in load_json(path)["Effects"]} if os.path.exists(path) else None


def scan(root):
    """{asset id: Asset} for everything the owner judges."""
    resources = os.path.join(root, GAME, "Resources")
    if not os.path.isdir(resources):
        raise SignoffError(f"no {rel(root, resources)} under {root}")
    groups = {}
    tops = {**{k: os.path.join(resources, f) for k, f in FOLDERS.items()}, **{k: os.path.join(root, f) for k, f in OUTSIDE.items()}}
    for kind, top in tops.items():
        for d, _, names in os.walk(top):
            for n in names:
                stem, ext = os.path.splitext(n)
                if ext.lower() in ASSET_EXTS:
                    name = asset_name(kind, rel(top, os.path.join(d, stem)))
                    groups.setdefault((kind, name), set()).add(rel(root, os.path.join(d, n)))
    prefabs = Prefabs(root)
    assets = {}
    for (kind, name), files in groups.items():
        if kind == "vfx":
            files = set().union(*(prefabs.closure(f) for f in files))
        assets[f"{kind}:{name}"] = Asset(f"{kind}:{name}", kind, sorted(files), digest(root, files))
    for ability, record in (effect_records(root) or {}).items():
        canonical = json.dumps(record, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
        assets[f"{EFFECT}:{ability}"] = Asset(f"{EFFECT}:{ability}", EFFECT, [rel(root, content(root, "cinematics.json"))],
                                              hashlib.sha256(canonical).hexdigest())
    return dict(sorted(assets.items(), key=lambda a: (KINDS.index(a[1].kind), a[0])))


def load_ledger(root):
    path = os.path.join(root, LEDGER)
    if not os.path.exists(path):
        return {}
    ledger = load_json(path)
    for id_, e in ledger.items():
        if e.get("state") not in ("approved", "rejected") or not e.get("hash"):
            raise SignoffError(f"{path}: {id_} needs a state of approved or rejected and a hash")
    return ledger


def save_ledger(root, ledger):
    rows = [f"  {json.dumps(k, ensure_ascii=False)}: "
            + json.dumps({f: ledger[k].get(f, "") for f in FIELDS}, ensure_ascii=False) for k in sorted(ledger)]
    path = os.path.join(root, LEDGER)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path + ".tmp", "w", encoding="utf-8", newline="\n") as f:
        f.write("{\n" + ",\n".join(rows) + "\n}\n" if rows else "{}\n")
    os.replace(path + ".tmp", path)


def state_of(asset, entry):
    if not entry:
        return "pending"
    if entry["state"] == "approved" and entry["hash"] != asset.hash:
        return "changed"
    return entry["state"]


def judge(root, state, ids, by, note):
    """Records the owner's verdict on each named asset, all or none."""
    if not by.strip():
        raise SignoffError("--by needs the name of the person who judged it")
    assets = scan(root)
    for id_ in ids:
        if id_.lower() == "all" or any(c in id_ for c in "*?["):
            raise SignoffError(f"'{id_}': name each asset; one sign-off is one look at one asset")
        if id_ not in assets:
            raise SignoffError(f"'{id_}' is not an asset here (see: signoff.py list)")
    ledger = load_ledger(root)
    at = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
    for id_ in ids:
        ledger[id_] = {"state": state, "hash": assets[id_].hash, "by": by, "at": at, "note": note}
    save_ledger(root, ledger)
    for id_ in ids:
        print(f"{state} {id_} {assets[id_].hash[:12]}")


def table(assets, ledger):
    """Prints a row of state counts per kind and returns the totals."""
    counts = Counter((a.kind, state_of(a, ledger.get(a.id))) for a in assets.values())
    total = Counter()
    print(f"{'kind':<14}" + "".join(f"{s:>10}" for s in STATES) + f"{'total':>10}")
    for kind in KINDS:
        row = {s: counts[(kind, s)] for s in STATES}
        total.update(row)
        print(f"{kind:<14}" + "".join(f"{row[s]:>10}" for s in STATES) + f"{sum(row.values()):>10}")
    print(f"{'all':<14}" + "".join(f"{total[s]:>10}" for s in STATES) + f"{sum(total.values()):>10}")
    return total


def problems(root):
    """Reasons a release can't be judged at all, beside its unsigned assets."""
    records = effect_records(root) or {}
    abilities = content(root, "abilities.json")
    bare = [a["Id"] for a in load_json(abilities) if a.get("Kind") in CASTABLE and a["Id"] not in records] if os.path.exists(abilities) else []
    if not bare:
        return []
    return [f"{len(bare)} castable abilities have no effect in Content/cinematics.json to sign off: {', '.join(bare[:5])}"
            + (" ..." if len(bare) > 5 else "")]


def cmd_list(root, a):
    ledger = load_ledger(root)
    rows = [(state_of(x, ledger.get(x.id)), x) for x in scan(root).values()]
    rows = [(s, x) for s, x in rows if (not a.kind or x.kind == a.kind) and (not a.state or s == a.state)]
    if a.json:
        print(json.dumps([{"id": x.id, "kind": x.kind, "state": s, "hash": x.hash, "files": x.files,
                           "signoff": ledger.get(x.id)} for s, x in rows], indent=1, ensure_ascii=False))
        return 0
    for s, x in rows:
        note = (ledger.get(x.id) or {}).get("note")
        print(f"{s:<9} {x.id}" + (f"  ({note})" if note else ""))
    print(f"{len(rows)} assets")
    return 0


def cmd_status(root, a):
    assets, ledger = scan(root), load_ledger(root)
    table(assets, ledger)
    for p in problems(root):
        print(f"note: {p}")
    gone = [k for k in ledger if k not in assets]
    if gone:
        print(f"note: {len(gone)} ledger entries name no asset here: {', '.join(gone[:5])}" + (" ..." if len(gone) > 5 else ""))
    return 0


def cmd_judge(root, a):
    judge(root, {"approve": "approved", "reject": "rejected"}[a.command], a.ids, a.by, a.note)
    return 0


def cmd_check(root, a):
    # Both products ship every file under Resources (the Prologue gates content, not files), so both need every asset.
    # Icons and store art are the same files for both today.
    assets, ledger, blocked = scan(root), load_ledger(root), problems(root)
    unsigned = {x.id: s for x in assets.values() if (s := state_of(x, ledger.get(x.id))) != "approved"}
    ok = not unsigned and not blocked
    if a.json:
        print(json.dumps({"ok": ok, "product": a.product, "assets": len(assets), "counts": {s: list(unsigned.values()).count(s) for s in STATES[:-1]},
                          "problems": blocked, "unsigned": unsigned}, indent=1, ensure_ascii=False))
        return 0 if ok else 1
    if not ok:
        table(assets, ledger)
        for p in blocked:
            print(f"BLOCKED: {p}")
        if unsigned:
            print(f"NOT SIGNED OFF: {len(unsigned)} of {len(assets)} assets in {a.product or 'both products'} are not approved as they are now. "
                  "The owner signs them off in Convergence.Studio (docs/signoff/README.md).")
        return 1
    print(f"signed off: all {len(assets)} assets in {a.product or 'both products'}")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    shared = argparse.ArgumentParser(add_help=False)
    shared.add_argument("--root", default=ROOT, help="the checkout to work on (default: this one)")
    sub = ap.add_subparsers(dest="command", required=True)
    p = sub.add_parser("list", parents=[shared], help="every asset and its state")
    p.add_argument("--kind", choices=KINDS)
    p.add_argument("--state", choices=STATES)
    p.add_argument("--json", action="store_true")
    p.set_defaults(run=cmd_list)
    p = sub.add_parser("status", parents=[shared], help="counts per kind and state")
    p.set_defaults(run=cmd_status)
    for verb in ("approve", "reject"):
        p = sub.add_parser(verb, parents=[shared], help=f"{verb} the named assets (the owner's act only)")
        p.add_argument("ids", nargs="+", metavar="id")
        p.add_argument("--by", required=True, help="who judged it")
        p.add_argument("--note", default="")
        p.set_defaults(run=cmd_judge)
    p = sub.add_parser("check", parents=[shared], help="exit 1 when anything shipped is not approved")
    release_products.product_arg(p, default=None)
    p.add_argument("--json", action="store_true")
    p.set_defaults(run=cmd_check)
    a = ap.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        return a.run(os.path.abspath(a.root), a)
    except SignoffError as e:
        print(f"signoff: {e}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
