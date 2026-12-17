"""Test gap report (GG-T3094). A static scan: it reads source and runs no tests and no game player.

  Core/Meta  every public type and public method under Assets/Convergence/Core and Assets/Convergence/Meta, checked
             against the identifiers Tests/Core.Tests uses (comments and string literals stripped, so a name only in
             a comment or a message does not count; nameof() does).
  App        every GameScreen (a class with `override string Id => ...`) under Assets/Convergence/App, checked against
             the quoted screen ids and class names in tools/harness.py and tools/uicheck.py.

Matching is by name, so it is a pointer, not a proof. A method counts as referenced when its name appears in the tests
and so does its type's name, or when no other Core/Meta type declares a method by that name; a common name on an
unreferenced type (Apply, Get) stays a gap. A screen whose id is built at run time ("settlement-vendor-" + id) counts by
its literal prefix; one with no literal at all (Active.Id) is listed as dynamic.

Gaps are ranked by risk, highest first: save (a lost or refused save), product gate (the demo/full split, paywall,
microtransactions that must stay off), economy (gold, prices, rewards) and storyline (scenes, dialogue, quests that can
soft-lock a run), then everything else. A type's score is its risk weight times (its untested public methods, plus 3 when
the tests never name the type, 1 when such a type has no methods). Object and collection plumbing (ToString, Equals,
GetEnumerator, Add...) is left out.

  python -I tools/test_gaps.py [REPO_ROOT] [--out docs/TEST_GAPS.md] [--json OUT.json] [--top N]

Writes docs/TEST_GAPS.md (--out - skips it) and prints a short summary; --json writes the full report ('-' for stdout,
which then prints nothing else) for the nightly upkeep job.
"""
import argparse
import datetime
import glob
import json
import os
import re
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

CODE_DIRS = (("Core", os.path.join("Assets", "Convergence", "Core")), ("Meta", os.path.join("Assets", "Convergence", "Meta")))
APP_DIR = os.path.join("Assets", "Convergence", "App")
TEST_DIR = os.path.join("Tests", "Core.Tests")
UI_FILES = (os.path.join("tools", "harness.py"), os.path.join("tools", "uicheck.py"))

# Risk areas, highest first. Matched against the words of a type or screen's name, its file name and (for Meta/Save and
# Meta/Economy) its folder, split at camel case and punctuation, so "load" does not catch Loadout nor "offer" Offered.
# Each pattern starts at a word boundary; a word may run on only where the pattern says so (\w*).
RISKS = [
    ("save", 5, r"\b(?:save\w*|load|migrat\w*|serializ\w*|deserializ\w*|profiles?|checkpoints?|transfer|slots?|"
                r"backup|restore|sync)\b"),
    ("product gate", 5, r"\b(?:demo\w*|paywall|product\w*|pioneer|season|purchases?|iap|entitle\w*|store|"
                        r"offers?|gacha|loot|box|diamonds?|summon\w*|features?|unlocks?|gate)\b"),
    ("economy", 3, r"\b(?:econom\w*|gold|prices?|costs?|purse|wallet|shop\w*|merchant|vendor\w*|buy|sell|rewards?|dust|"
                   r"bargains?|repair|restock|forg\w*|brew\w*|craft\w*|enchant\w*|smith\w*|alchem\w*|aether\w*|"
                   r"currency|wages?|bount\w*|inn|supplies|spend\w*|haul|tickets?|exchange)\b"),
    ("storyline", 3, r"\b(?:story|stories|dialogues?|quests?|campaign|chapters?|scenes?|codex|side|regions?|road|onboarding|"
                     r"prologue|crawl|credits|ending|talk\w*|objectives?|drills?|tutorial|coach|caravan|wanderers?|stops?|"
                     r"choice|bonds?)\b"),
]
OTHER_WEIGHT = 1
TYPE_UNNAMED_BONUS = 3  # a type the tests never name that has public methods
DATA_UNNAMED_BONUS = 1  # one with none (a save record, an enum): the tests may still reach it through its owner
# Interface and object plumbing, not behaviour a test would name.
PLUMBING = {"ToString", "Equals", "GetHashCode", "GetEnumerator", "CopyTo", "CompareTo", "Dispose", "Add", "Remove",
            "Clear", "Contains", "IndexOf", "Insert", "RemoveAt", "TryGetValue", "ContainsKey"}
WORD_RE = re.compile(r"[A-Z]+(?=[A-Z][a-z])|[A-Z]?[a-z]+|[A-Z]+|\d+")

TYPE_RE = re.compile(r"\b((?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|ref|unsafe|new)\s+)*)"
                     r"(class|struct|interface|enum|record(?:\s+(?:class|struct))?)\s+([A-Za-z_]\w*)")
METHOD_RE = re.compile(r"\bpublic\s+((?:(?:static|virtual|override|abstract|sealed|async|new|extern|unsafe|partial|readonly)\s+)*)"
                       r"([A-Za-z_][\w<>\[\],.?\s]*?)\s+([A-Za-z_]\w*)\s*(?:<[^<>()]*>)?\s*\(")
IDENT_RE = re.compile(r"[A-Za-z_]\w*")
SCREEN_RE = re.compile(r"\bclass\s+([A-Za-z_]\w*)[^{;]*\{")
ID_RE = re.compile(r"override\s+string\s+Id\s*=>\s*([^;]+);")
STRING_RE = re.compile(r'"((?:[^"\\\n]|\\.)*)"')
QUOTED_RE = re.compile(r"""(?:"([^"\\\n]*)"|'([^'\\\n]*)')""")
NOT_A_TYPE = {"return", "new", "await", "else", "throw", "operator", "implicit", "explicit", "delegate", "event", "using"}


def strip_code(src, keep_strings=False):
    """C# source with comments removed and (unless keep_strings) string and char literal bodies blanked; offsets kept."""
    out = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        two = src[i:i + 2]
        if two == "//":
            j = src.find("\n", i)
            j = n if j < 0 else j
            out.append(" " * (j - i))
            i = j
        elif two == "/*":
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append(re.sub(r"[^\n]", " ", src[i:j]))
            i = j
        elif c == '"' or (c in "@$" and src[i + 1:i + 2] == '"') or (two in ("@$", "$@") and src[i + 2:i + 3] == '"'):
            start = i
            prefix = ""
            while src[i] != '"':
                prefix += src[i]
                i += 1
            verbatim = "@" in prefix
            i += 1
            while i < n:
                if verbatim and src[i:i + 2] == '""':
                    i += 2
                    continue
                if not verbatim and src[i] == "\\":
                    i += 2
                    continue
                if src[i] == '"' or (not verbatim and src[i] == "\n"):
                    i += 1
                    break
                i += 1
            body = src[start:i]
            out.append(body if keep_strings else '"' + re.sub(r"[^\n]", " ", body[1:-1]) + '"' if len(body) >= 2 else body)
        elif c == "'":
            j = i + 1
            while j < n and src[j] != "'" and src[j] != "\n":
                j += 2 if src[j] == "\\" else 1
            j = min(j + 1, n)
            out.append(src[i:j] if keep_strings else " " * (j - i))
            i = j
        else:
            out.append(c)
            i += 1
    return "".join(out)


def read(path):
    with open(path, encoding="utf-8-sig", errors="replace") as f:
        return f.read()


def cs_files(root, rel):
    return sorted(p for p in glob.glob(os.path.join(root, rel, "**", "*.cs"), recursive=True)
                  if os.sep + "Tests" + os.sep not in p[len(os.path.join(root, rel)):])


def risk_of(*texts):
    """(area, weight) for the highest-weighted risk area the words of any text match; ('other', 1) when none does."""
    blob = " ".join(w.lower() for t in texts if t for w in WORD_RE.findall(t))
    for area, weight, pat in RISKS:
        if re.search(pat, blob):
            return area, weight
    return "other", OTHER_WEIGHT


def where(rel):
    """The part of a file's repo path that says what it is: its name, and the Save or Economy folder it sits in."""
    parts = rel.split("/")
    name = os.path.splitext(parts[-1])[0]
    return " ".join([p for p in parts[:-1] if p in ("Save", "Economy")] + [name])


def rel_path(root, p):
    return os.path.relpath(p, root).replace(os.sep, "/")


def scan_code(root):
    """Public types under Core and Meta with their public methods: [{type, layer, file, line, methods: [{name, line}]}]."""
    types = []
    for layer, rel in CODE_DIRS:
        for path in cs_files(root, rel):
            code = strip_code(read(path))
            decls = []  # (offset, name, public) for every type declaration, for nesting
            for m in TYPE_RE.finditer(code):
                mods = m.group(1).split()
                decls.append((m.start(), m.group(3), "public" in mods))
            by_name = {}
            for off, name, public in decls:
                if public and name not in by_name:
                    t = {"type": name, "layer": layer, "file": rel_path(root, path),
                         "line": code.count("\n", 0, off) + 1, "methods": []}
                    by_name[name] = t
                    types.append(t)
            for m in METHOD_RE.finditer(code):
                ret = m.group(2).strip()
                if not ret or ret.split()[0] in NOT_A_TYPE or "operator" in ret.split() or "=" in ret:
                    continue
                owner = None
                for off, name, public in decls:
                    if off > m.start():
                        break
                    owner = (name, public)
                if owner is None or not owner[1] or owner[0] not in by_name:
                    continue
                name = m.group(3)
                if name == owner[0] or name in PLUMBING:
                    continue  # a constructor the return-type group swallowed, or interface plumbing
                methods = by_name[owner[0]]["methods"]
                if all(x["name"] != name for x in methods):
                    methods.append({"name": name, "line": code.count("\n", 0, m.start()) + 1})
    return types


def test_identifiers(root):
    names = set()
    files = sorted(glob.glob(os.path.join(root, TEST_DIR, "**", "*.cs"), recursive=True))
    files = [p for p in files if os.sep + "obj" + os.sep not in p and os.sep + "bin" + os.sep not in p]
    for path in files:
        names.update(IDENT_RE.findall(strip_code(read(path))))
    return names, len(files)


def code_gaps(root):
    types = scan_code(root)
    names, nfiles = test_identifiers(root)
    declared_by = {}
    for t in types:
        for m in t["methods"]:
            declared_by.setdefault(m["name"], set()).add(t["type"])
    rows = []
    for t in types:
        named = t["type"] in names
        untested = []
        for m in t["methods"]:
            hit = m["name"] in names and (named or len(declared_by[m["name"]]) == 1)
            if not hit:
                untested.append(m)
        area, weight = risk_of(where(t["file"]), t["type"])
        gap = len(untested) + (0 if named else TYPE_UNNAMED_BONUS if t["methods"] else DATA_UNNAMED_BONUS)
        rows.append({"type": t["type"], "layer": t["layer"], "file": t["file"], "line": t["line"], "risk": area,
                     "weight": weight, "named_in_tests": named, "methods": len(t["methods"]),
                     "untested_methods": [m["name"] for m in untested], "score": weight * gap})
    rows.sort(key=lambda r: (-r["score"], -r["weight"], r["file"], r["type"]))
    return rows, nfiles


def scan_screens(root):
    screens = []
    for path in cs_files(root, APP_DIR):
        raw = read(path)
        code = strip_code(raw, keep_strings=True)
        classes = [(m.start(), m.group(1)) for m in SCREEN_RE.finditer(strip_code(raw))]
        for m in ID_RE.finditer(code):
            owner = None
            for off, name in classes:
                if off > m.start():
                    break
                owner = name
            expr = m.group(1).strip()
            lits = [s for s in STRING_RE.findall(expr) if s]
            # A literal followed by '+' is a prefix ("camp-group-" + group); the rest are whole ids.
            prefixes = [s for s in lits if re.search(re.escape('"' + s + '"') + r"\s*\+", expr)]
            ids = [s for s in lits if s not in prefixes]
            screens.append({"class": owner or "?", "file": rel_path(root, path), "line": code.count("\n", 0, m.start()) + 1,
                            "ids": ids, "prefixes": prefixes, "expr": expr})
    return screens


def screen_gaps(root):
    screens = scan_screens(root)
    quoted, text = set(), ""
    for rel in UI_FILES:
        path = os.path.join(root, rel)
        if not os.path.exists(path):
            continue
        src = read(path)
        text += src
        for a, b in QUOTED_RE.findall(src):
            quoted.add(a or b)
    idents = set(IDENT_RE.findall(text))
    rows = []
    for s in screens:
        covered = [i for i in s["ids"] if i in quoted]
        covered += [p + "*" for p in s["prefixes"] if any(q.startswith(p) and len(q) > len(p) for q in quoted)]
        by_class = s["class"] in idents
        dynamic = not s["ids"] and not s["prefixes"]
        all_ids = s["ids"] + [p + "*" for p in s["prefixes"]]
        missing = [i for i in all_ids if i not in covered]
        area, weight = risk_of(where(s["file"]), s["class"], *all_ids)
        status = "covered" if not missing and not dynamic else "partial" if covered or by_class else \
            "dynamic" if dynamic else "uncovered"
        rows.append({"screen": s["class"], "file": s["file"], "line": s["line"], "ids": all_ids, "expr": s["expr"],
                     "covered_ids": covered, "missing_ids": missing, "named_by_class": by_class, "status": status,
                     "risk": area, "weight": weight,
                     "score": 0 if status == "covered" else weight * (len(missing) or 1)})
    rows.sort(key=lambda r: (-r["score"], -r["weight"], r["file"], r["screen"]))
    return rows


def report(root):
    code, nfiles = code_gaps(root)
    screens = screen_gaps(root)
    areas = [a for a, _, _ in RISKS] + ["other"]

    def by_area(rows, gap):
        return {a: {"total": sum(1 for r in rows if r["risk"] == a), "gaps": sum(1 for r in rows if r["risk"] == a and gap(r))}
                for a in areas}

    return {
        "ticket": "GG-T3094",
        "generated": datetime.date.today().isoformat(),
        "test_files": nfiles,
        "totals": {
            "types": len(code),
            "types_unnamed": sum(1 for r in code if not r["named_in_tests"]),
            "methods": sum(r["methods"] for r in code),
            "methods_untested": sum(len(r["untested_methods"]) for r in code),
            "screens": len(screens),
            "screens_uncovered": sum(1 for r in screens if r["status"] != "covered"),
        },
        "by_risk": {"code": by_area(code, lambda r: r["score"] > 0), "screens": by_area(screens, lambda r: r["status"] != "covered")},
        "code": code,
        "screens": screens,
    }


def summary(rep):
    t = rep["totals"]
    lines = [f"test gaps ({rep['generated']}, {rep['test_files']} test files):",
             f"  Core/Meta: {t['types_unnamed']} of {t['types']} public types never named in the tests, "
             f"{t['methods_untested']} of {t['methods']} public methods unreferenced",
             f"  App: {t['screens_uncovered']} of {t['screens']} screens not fully covered by harness/uicheck"]
    for area, v in rep["by_risk"]["code"].items():
        s = rep["by_risk"]["screens"][area]
        lines.append(f"  {area:>12}: {v['gaps']}/{v['total']} types with gaps, {s['gaps']}/{s['total']} screens")
    return "\n".join(lines)


def markdown(rep, top):
    t = rep["totals"]
    md = ["# Test gaps", "",
          f"Generated by `python -I tools/test_gaps.py` on {rep['generated']} (GG-T3094). A static scan: it reads the source "
          "and runs no tests. Matching is by name, so a row is a pointer to look at, not proof of a missing test; see the "
          "script's docstring for the rules. Regenerate it rather than editing it by hand.", "",
          "Ranked by risk: **save** and **product gate** weigh 5, **economy** and **storyline** 3, everything else 1. A "
          f"type's score is its weight times (its unreferenced public methods, plus {TYPE_UNNAMED_BONUS} when the tests never "
          f"name the type, {DATA_UNNAMED_BONUS} for a type with no methods); a screen's is its weight times its uncovered ids.", "",
          "## Summary", "",
          f"- {rep['test_files']} files in Tests/Core.Tests.",
          f"- Core/Meta: {t['types_unnamed']} of {t['types']} public types never named in the tests; "
          f"{t['methods_untested']} of {t['methods']} public methods unreferenced.",
          f"- App: {t['screens_uncovered']} of {t['screens']} screens not fully reached by tools/harness.py or tools/uicheck.py.", "",
          "| Risk | Core/Meta types with gaps | Screens with gaps |", "|---|---|---|"]
    for area, v in rep["by_risk"]["code"].items():
        s = rep["by_risk"]["screens"][area]
        md.append(f"| {area} | {v['gaps']} / {v['total']} | {s['gaps']} / {s['total']} |")

    gaps = [r for r in rep["code"] if r["score"] > 0]
    md += ["", f"## Core and Meta: top {min(top, len(gaps))} of {len(gaps)} types with gaps", "",
           "| # | Score | Risk | Type | Named in tests | Unreferenced methods |", "|---|---|---|---|---|---|"]
    for i, r in enumerate(gaps[:top], 1):
        un = r["untested_methods"]
        shown = ", ".join(un[:8]) + (f", +{len(un) - 8} more" if len(un) > 8 else "")
        md.append(f"| {i} | {r['score']} | {r['risk']} | `{r['type']}` ({r['file']}:{r['line']}) | "
                  f"{'yes' if r['named_in_tests'] else '**no**'} | {len(un)}/{r['methods']}{': ' + shown if un else ''} |")

    sg = [r for r in rep["screens"] if r["status"] != "covered"]
    md += ["", f"## App screens: {len(sg)} not fully covered", "",
           "Covered means tools/harness.py or tools/uicheck.py quotes the screen's id (a prefix id such as `camp-group-*` "
           "counts when any quoted string extends it). Partial: some ids, or only the class name, appear. Dynamic: the id "
           "has no literal to look for.", "",
           "| # | Score | Risk | Screen | Status | Missing ids |", "|---|---|---|---|---|---|"]
    for i, r in enumerate(sg, 1):
        miss = ", ".join(f"`{x}`" for x in r["missing_ids"]) or f"`{r['expr']}`"
        md.append(f"| {i} | {r['score']} | {r['risk']} | `{r['screen']}` ({r['file']}:{r['line']}) | {r['status']} | {miss} |")
    md.append("")
    return "\n".join(md)


def main(argv=None):
    ap = argparse.ArgumentParser(description="Static test gap report (GG-T3094); runs no tests.")
    ap.add_argument("root", nargs="?", default=os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    help="Convergence.Game checkout (default: this script's repo)")
    ap.add_argument("--out", default=os.path.join("docs", "TEST_GAPS.md"),
                    help="markdown report, relative to the root ('-' to skip); default docs/TEST_GAPS.md")
    ap.add_argument("--json", help="write the full JSON report here ('-' for stdout)")
    ap.add_argument("--top", type=int, default=60, help="Core/Meta rows in the markdown (default 60)")
    a = ap.parse_args(argv)
    rep = report(a.root)
    if a.out != "-":
        out = a.out if os.path.isabs(a.out) else os.path.join(a.root, a.out)
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            f.write(markdown(rep, a.top))
    if a.json == "-":
        print(json.dumps(rep, indent=1))
        return 0
    if a.json:
        with open(a.json, "w", encoding="utf-8") as f:
            json.dump(rep, f, indent=1)
    print(summary(rep))
    return 0


if __name__ == "__main__":
    sys.exit(main())
