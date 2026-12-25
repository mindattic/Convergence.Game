"""Engine boundary scan (GG-T3105): title literals in engine code.

docs/ENGINE.md section 1: engine code (Core, Meta, App) never names a title's content as a literal. It reads storyline
ids, region themes, content ids, product names and the world name (Somnolith) from the title's data, because a literal
is a place where a sequel has to fork the engine instead of shipping new data. This lists every one that exists now,
with file:line, and keeps a baseline so a NEW one can fail the release lint while the old ones are worked off.

    python tools/engine_boundary.py            # summary table
    python tools/engine_boundary.py --write    # regenerate docs/ENGINE_COUPLING.md (does not touch the baseline)
    python tools/engine_boundary.py --check    # exit 1 if a literal is not in the baseline
    python tools/engine_boundary.py --update-baseline   # accept every current literal (say why in the commit)
    python tools/engine_boundary.py --json     # machine-readable: every finding, and which are new

Only C# string literals are scanned, outside Tests folders (tests pin the title's data on purpose; comments and doc comments are skipped: naming the title in prose is fine). The
title vocabulary is read from the title's own data, so a new region, storyline or item is covered without editing this
file:
  somnolith   a literal containing "Somnolith" (the world name), any case
  product     a literal containing a product name (PRODUCT_NAMES below; products.json once GG-T3064 lands it)
  storyline   a storyline id (Content/storylines/index.json) as a whole literal or a token in one ("crawl:story/cdos/x")
  region      a region theme id or name (campaign.json Themes) as a whole literal or a token in one
  content     a whole literal equal to a content id (the Id of a row in Content/*.json) of 4+ characters; mechanic
              vocabularies (MECHANIC_FILES) are left out, and a plain one-word id only counts from NAMED_FILES

The baseline (tools/engine_boundary_baseline.json) counts literals per (category, file, literal), not per line, so
moving code does not fail the check; adding a second copy of a baselined literal in the same file does.
"""
import glob
import json
import os
import re
import sys
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONV = os.path.join(ROOT, "Assets", "Convergence")
CONTENT = os.path.join(CONV, "Resources", "Content")
SCAN_DIRS = ("Core", "Meta", "App")
DOC = os.path.join(ROOT, "docs", "ENGINE_COUPLING.md")
BASELINE = os.path.join(ROOT, "tools", "engine_boundary_baseline.json")
CATEGORIES = ("somnolith", "product", "storyline", "region", "content")

# Product names (docs/ENGINE.md section 2). Read from products.json when it exists; these are the two products of
# Fall of Somnolith until then.
PRODUCT_NAMES = ["Fall of Somnolith", "Convergence: Prologue"]
MIN_CONTENT_ID = 4  # shorter ids ("hp", "red") are too often plain engine words to be worth a row
# Mechanic vocabularies: ids the engine's rules are keyed on (statuses, orders, families, breeds, enchants, region
# rules, pickups, traps). Naming one is the engine implementing its own mechanic, not naming a title's content.
MECHANIC_FILES = {"buffs.json", "glossary.json", "orders.json", "families.json", "breeds.json", "enchants.json",
                  "armorenchants.json", "regionrules.json", "pickups.json", "traps.json", "patterns.json"}
# A plain one-word id ("gold", "small", "heal") is counted only from these files, whose ids are proper names; from any
# other file it collides with ordinary engine words far more often than it names content.
NAMED_FILES = {"classes.json", "settlements.json", "stages.json", "bounties.json", "quests.json", "armorsets.json",
               "factions.json", "dialogues.json", "seasons.json", "banners.json", "offers.json"}
PLAIN_WORD = re.compile(r"^[a-z]+$")


def load(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def rel(path):
    return os.path.relpath(path, ROOT).replace("\\", "/")


def vocabulary():
    """The title's names, from its data: storylines, regions, content ids, products."""
    sl_dir = os.path.join(CONTENT, "storylines")
    storylines = set()
    idx = os.path.join(sl_dir, "index.json")
    if os.path.exists(idx):
        storylines.update(s for s in load(idx) if isinstance(s, str))
    for p in glob.glob(os.path.join(sl_dir, "*.json")):
        d = load(p)
        if isinstance(d, dict) and isinstance(d.get("Id"), str):
            storylines.add(d["Id"])
    regions = set()
    camp = os.path.join(CONTENT, "campaign.json")
    if os.path.exists(camp):
        for t in load(camp).get("Themes") or []:
            for k in ("Id", "Name", "Backgrounds"):
                if isinstance(t.get(k), str) and t[k].strip():
                    regions.add(t[k])
    content = set()
    for p in glob.glob(os.path.join(CONTENT, "*.json")):
        base = os.path.basename(p)
        if base in MECHANIC_FILES:
            continue
        d = load(p)
        for r in d if isinstance(d, list) else []:
            i = r.get("Id") if isinstance(r, dict) else None
            if isinstance(i, str) and len(i) >= MIN_CONTENT_ID and (base in NAMED_FILES or not PLAIN_WORD.match(i)):
                content.add(i)
    products = list(PRODUCT_NAMES)
    for p in glob.glob(os.path.join(CONTENT, "products.json")) + glob.glob(os.path.join(CONV, "Resources", "products.json")):
        d = load(p)
        for r in (d.get("Products") if isinstance(d, dict) else d) or []:
            if isinstance(r, dict) and isinstance(r.get("Name"), str) and r["Name"] not in products:
                products.append(r["Name"])
    return storylines, regions, content - storylines - regions, products


def literals(text):
    """(line, value) for every C# string literal; // and /* */ comments are skipped. Handles "..", @"..", $"..",
    $@"..", @$"..", raw \"\"\"..\"\"\" and char literals (skipped). Interpolation holes are kept as text: good enough
    for spotting a title name."""
    i, n, line = 0, len(text), 1
    while i < n:
        c = text[i]
        if c == "\n":
            line += 1
            i += 1
        elif text.startswith("//", i):
            j = text.find("\n", i)
            i = n if j < 0 else j
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            line += text.count("\n", i, j)
            i = j
        elif c == "'":
            j = i + 1
            while j < n and text[j] != "'" and text[j] != "\n":
                j += 2 if text[j] == "\\" else 1
            i = j + 1
        elif text.startswith('"""', i):
            q = i
            while q < n and text[q] == '"':
                q += 1
            fence = text[i:q]
            j = text.find(fence, q)
            j = n if j < 0 else j
            yield line, text[q:j]
            line += text.count("\n", i, j)
            i = j + len(fence)
        elif c == '"' or (c in "@$" and re.match(r'[@$]{1,2}"', text[i:i + 3])):
            verbatim = False
            while text[i] != '"':
                verbatim |= text[i] == "@"
                i += 1
            j, buf = i + 1, []
            while j < n:
                ch = text[j]
                if verbatim and ch == '"' and text.startswith('""', j):
                    buf.append('"')
                    j += 2
                elif ch == '"' or (ch == "\n" and not verbatim):
                    break
                elif ch == "\\" and not verbatim and j + 1 < n:
                    buf.append(text[j:j + 2])
                    j += 2
                else:
                    buf.append(ch)
                    j += 1
            yield line, "".join(buf)
            line += text.count("\n", i, j)
            i = j + 1
        elif c.isalnum() or c == "_":
            j = i + 1
            while j < n and (text[j].isalnum() or text[j] == "_"):
                j += 1
            i = j
        else:
            i += 1


def token_re(words):
    """Matches any word as a whole token: not glued to a letter, digit, _ or - on either side."""
    words = sorted((w for w in words if w), key=len, reverse=True)
    if not words:
        return None
    return re.compile(r"(?<![\w-])(?:" + "|".join(re.escape(w) for w in words) + r")(?![\w-])", re.I)


def classify(s, storylines, regions, content, products, sl_re, rg_re):
    if "somnolith" in s.lower():
        return "somnolith"
    low = s.lower()
    if any(p.lower() in low for p in products):
        return "product"
    if s in storylines or (sl_re and sl_re.search(s)):
        return "storyline"
    if s in regions or (rg_re and rg_re.search(s)):
        return "region"
    if s in content:
        return "content"
    return None


def scan():
    """Every title literal in Core, Meta and App: list of (category, file, line, literal), in file order."""
    storylines, regions, content, products = vocabulary()
    sl_re, rg_re = token_re(storylines), token_re(regions)
    found = []
    for sub in SCAN_DIRS:
        for d, _, fs in sorted(os.walk(os.path.join(CONV, sub))):
            if "Tests" in rel(d).split("/"):
                continue  # tests pin the title's data on purpose: they are title-side
            for fn in sorted(fs):
                if not fn.endswith(".cs"):
                    continue
                p = os.path.join(d, fn)
                with open(p, encoding="utf-8-sig", errors="replace") as fh:
                    text = fh.read()
                for ln, s in literals(text):
                    cat = classify(s, storylines, regions, content, products, sl_re, rg_re)
                    if cat:
                        found.append((cat, rel(p), ln, s))
    return found


def key(f):
    return f"{f[0]}|{f[1]}|{f[3]}"


def load_baseline():
    if not os.path.exists(BASELINE):
        return Counter()
    return Counter(load(BASELINE).get("literals") or {})


def new_findings(found, base):
    """Findings beyond the baseline's count for their (category, file, literal): the later occurrences are new."""
    seen, new = Counter(), []
    for f in found:
        k = key(f)
        seen[k] += 1
        if seen[k] > base.get(k, 0):
            new.append(f)
    return new


def write_baseline(found):
    counts = Counter(key(f) for f in found)
    data = {"_comment": "GG-T3105: title literals in engine code accepted as of this baseline, counted per "
                        "category|file|literal. tools/engine_boundary.py --check fails on any beyond these. Shrink it "
                        "as literals move into the title's data; grow it only on purpose (--update-baseline).",
            "literals": dict(sorted(counts.items()))}
    with open(BASELINE, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=1, ensure_ascii=False)
        f.write("\n")


def md_cell(s):
    s = s.replace("|", "\\|").replace("`", "'")
    return s if len(s) <= 80 else s[:77] + "..."


def write_doc(found, base):
    new = set(map(tuple, new_findings(found, base)))
    by_cat = defaultdict(list)
    for f in found:
        by_cat[f[0]].append(f)
    out = [
        "# Engine coupling: title literals in engine code",
        "",
        "Generated by `python tools/engine_boundary.py --write` (GG-T3105); do not edit by hand. The rule and its *why*",
        "are in [ENGINE.md](ENGINE.md) section 1: engine code (Core, Meta, App) reads a title's names from its data and",
        "never spells them as a literal, because each literal is a place a sequel would have to fork the engine.",
        "",
        "Each row is one C# string literal (comments are not scanned). The baseline,",
        "`tools/engine_boundary_baseline.json`, accepts the ones that exist today; `--check` (run by",
        "`tools/release_lint.py` as `engine-literal`) flags any literal beyond it. Work the list down by moving a literal",
        "into the title's data, then run `--update-baseline` so it cannot come back.",
        "",
        "| Category | Literals | Files | Not in baseline |",
        "|---|---:|---:|---:|",
    ]
    for c in CATEGORIES:
        fl = by_cat.get(c, [])
        out.append(f"| {c} | {len(fl)} | {len({f[1] for f in fl})} | {sum(1 for f in fl if f in new)} |")
    out.append(f"| **total** | **{len(found)}** | **{len({f[1] for f in found})}** | **{len(new)}** |")
    out.append("")
    for c in CATEGORIES:
        fl = by_cat.get(c, [])
        if not fl:
            continue
        out += [f"## {c} ({len(fl)})", "", "| Where | Literal |", "|---|---|"]
        for f in fl:
            mark = " **(new)**" if f in new else ""
            out.append(f"| `{f[1]}:{f[2]}`{mark} | `{md_cell(f[3])}` |")
        out.append("")
    with open(DOC, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(out))


def main():
    found = scan()
    if "--update-baseline" in sys.argv:
        write_baseline(found)
    base = load_baseline()
    new = new_findings(found, base)
    if "--write" in sys.argv or "--update-baseline" in sys.argv:
        write_doc(found, base)
    if "--json" in sys.argv:
        cols = ("category", "file", "line", "literal")
        print(json.dumps({"findings": [dict(zip(cols, f)) for f in found],
                          "new": [dict(zip(cols, f)) for f in new]}, indent=2, ensure_ascii=False))
    else:
        print("Engine boundary: title literals in Core/Meta/App (GG-T3105)\n")
        print(f"{'category':<12}{'found':>7}{'new':>6}")
        for c in CATEGORIES:
            print(f"{c:<12}{sum(1 for f in found if f[0] == c):>7}{sum(1 for f in new if f[0] == c):>6}")
        for f in new[:40]:
            print(f"  NEW {f[0]:<10} {f[1]}:{f[2]}  {f[3][:70]}")
        if len(new) > 40:
            print(f"  ... {len(new) - 40} more (--json lists all)")
    if "--check" in sys.argv and new:
        sys.exit(1)


if __name__ == "__main__":
    main()
