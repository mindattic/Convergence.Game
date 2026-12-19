#!/usr/bin/env python3
"""Check docs/ABILITY_ROSTER.md against its own roster rules and the content files.

A doc checker, not a test suite (GG-T3544). It reads the batch sections (5.1-5.7) of the roster and
checks:

  * 70 hero classes x 4 = 280 actives, every id on one hero only (rule 1);
  * per hero: exactly 4 rows, >= 3 C-codes, >= 2 distinct C-codes, <= 1 S-code (rules 1-3);
  * across the roster: every C-code >= 3 owning heroes, every element (C3-C8) >= 4 (rule 4);
  * "seed" and "re-homed" ids exist in abilities.json; "new" ids read <class>_<verb> and, once in abilities.json
    before their hero is applied, are reported as authored and pending (GG-T3569), not failed;
  * each hero's "Retired from this hero" list equals its Skill/Spell actives in classes.json today
    minus its four (until the apply tickets GG-T3512..GG-T3518 rewrite classes.json, after which
    the check reports the hero as applied instead);
  * threat coverage: every threat-map code (C1-C17) has at least --min-answers owning heroes
    (default 3); enemy families of the threat map named by fewer heroes' Answers cells are listed
    for the reader but do not fail (cells often name a tag such as "Plated foes" instead).

Prints a summary and exits 1 on any failure.

Usage: python tools/ability_roster_check.py [--doc docs/ABILITY_ROSTER.md] [--content DIR]
       [--min-answers 3]
"""
import argparse
import collections
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DOC = os.path.join(ROOT, "docs", "ABILITY_ROSTER.md")
DEFAULT_CONTENT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content")

HEROES_EXPECTED = 70
ELEMENTS = {"C3", "C4", "C5", "C6", "C7", "C8"}
C_CODES = [f"C{i}" for i in range(1, 18)]
S_CODES = ["S1", "S2", "S3"]

HERO_RE = re.compile(r"^### (\w+) - ")
BATCH_RE = re.compile(r"^## 5\.(\d) Batch")
ROW_RE = re.compile(r"^\| (\d) \| `(\w+)` \| ([\w-]+) \| (\w+) \| ([^|]*) \|")
RETIRED_RE = re.compile(r"^Retired from this hero(?: besides the shared ones)?: (.*)$")
TICK_RE = re.compile(r"`(\w+)`")


def code_key(c):
    return (c[0], int(c[1:]))


def stem(token):
    """Family stem of an enemy id or range: harpy01-03 -> harpy, techgremlin00/02 -> techgremlin."""
    return re.sub(r"\d+([-/]\d+)*$", "", token)


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def parse_roster(doc):
    body = doc[doc.index("## 5.1 Batch 1"):]
    end = re.search(r"^## 6\b", body, re.M)
    if end:
        body = body[:end.start()]
    heroes = collections.OrderedDict()
    batch_of, retired = {}, collections.defaultdict(list)
    batch, cur = None, None
    for line in body.splitlines():
        m = BATCH_RE.match(line)
        if m:
            batch, cur = int(m.group(1)), None
            continue
        m = HERO_RE.match(line)
        if m:
            cur = m.group(1)
            heroes[cur] = []
            batch_of[cur] = batch
            continue
        if cur is None:
            continue
        m = ROW_RE.match(line)
        if m:
            heroes[cur].append({"slot": int(m.group(1)), "id": m.group(2), "new": m.group(3),
                                "code": m.group(4), "answers": m.group(5)})
            continue
        m = RETIRED_RE.match(line)
        if m:
            # Only the leading backticked ids before any parenthesised reason count.
            text = re.sub(r"\([^)]*\)", "", m.group(1))
            retired[cur].extend(TICK_RE.findall(text))
    return heroes, batch_of, retired


def threat_families(doc, enemy_stems):
    """Enemy family stems named in column 2 of the section 2 threat map, per code."""
    sec = doc[doc.index("## 2. Threat map"):doc.index("### 2.1")]
    out = collections.OrderedDict()
    for line in sec.splitlines():
        m = re.match(r"^\| (C\d+) [^|]*\| ([^|]*) \|", line)
        if not m:
            continue
        fams = []
        for tok in TICK_RE.findall(m.group(2)) + re.findall(r"`([\w/-]+)`", m.group(2)):
            s = stem(tok)
            if s in enemy_stems and s not in fams:
                fams.append(s)
        out[m.group(1)] = fams
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--doc", default=DEFAULT_DOC)
    ap.add_argument("--content", default=DEFAULT_CONTENT)
    ap.add_argument("--min-answers", type=int, default=3)
    args = ap.parse_args()

    doc = open(args.doc, encoding="utf-8").read()
    abilities = {a["Id"]: a for a in load(os.path.join(args.content, "abilities.json"))}
    classes = load(os.path.join(args.content, "classes.json"))
    hero_classes = {c["Id"]: c for c in classes if c.get("Team") == "Hero"}
    enemy_stems = {stem(c["Id"]) for c in classes if c.get("Team") != "Hero"}

    heroes, batch_of, retired = parse_roster(doc)
    bad, notes = [], []

    if len(heroes) != HEROES_EXPECTED:
        bad.append(f"{len(heroes)} hero blocks, expected {HEROES_EXPECTED}")
    missing = sorted(set(hero_classes) - set(heroes))
    if missing:
        bad.append("hero classes with no block: " + ", ".join(missing))
    extra = sorted(set(heroes) - set(hero_classes))
    if extra:
        bad.append("blocks that are not hero classes: " + ", ".join(extra))

    seen, owners = {}, collections.defaultdict(set)
    new_by_batch = collections.defaultdict(list)
    kinds = collections.Counter()
    for h, rows in heroes.items():
        if len(rows) != 4:
            bad.append(f"{h}: {len(rows)} rows, expected 4")
        if [r["slot"] for r in rows] != list(range(1, len(rows) + 1)):
            bad.append(f"{h}: slots out of order")
        cs = [r["code"] for r in rows if r["code"].startswith("C")]
        ss = [r["code"] for r in rows if r["code"].startswith("S")]
        for r in rows:
            if r["code"] not in C_CODES and r["code"] not in S_CODES:
                bad.append(f"{h}: {r['id']} has unknown code {r['code']}")
        if len(cs) < 3:
            bad.append(f"{h}: only {len(cs)} C-codes (rule 2)")
        if len(ss) > 1:
            bad.append(f"{h}: {len(ss)} S-codes (rule 2)")
        if len(set(cs)) < 2:
            bad.append(f"{h}: fewer than 2 distinct C-codes (rule 3)")
        # Applied: classes.json already carries exactly this hero's four as its Skill/Spell actives.
        cls = hero_classes.get(h)
        actives = [] if cls is None else [x for x in cls.get("Abilities", [])
                                          if abilities.get(x, {}).get("Kind") in ("Skill", "Spell")]
        four = {r["id"] for r in rows}
        applied = cls is not None and set(actives) == four
        for r in rows:
            a = r["id"]
            if a in seen:
                bad.append(f"{a} on both {seen[a]} and {h} (rule 1)")
            seen[a] = h
            owners[r["code"]].add(h)
            kinds[r["new"]] += 1
            if r["new"] == "new":
                new_by_batch[batch_of[h]].append(a)
                # GG-T3569: a new id already in abilities.json is fine - its hero is applied, or the record was
                # authored ahead of its classes.json apply (e.g. GG-T3567 before GG-T3568): pending, not a failure.
                if a in abilities and not applied:
                    notes.append(f"{h}: {a} authored in abilities.json, pending its classes.json apply")
                if not a.startswith(h + "_"):
                    bad.append(f"{h}: new id {a} is not <class>_<verb> (rule 6)")
            elif r["new"] in ("seed", "re-homed"):
                if a not in abilities:
                    bad.append(f"{h}: {a} marked {r['new']} but not in abilities.json")
            else:
                bad.append(f"{h}: {a} has unknown New? value {r['new']}")

        # Retired list vs classes.json today.
        if cls is None:
            continue
        if applied:
            notes.append(f"{h}: classes.json already carries its four (applied); retired list not compared")
            continue
        want = sorted(set(actives) - four)
        got = sorted(set(retired.get(h, [])))
        if want != got:
            extra_r = sorted(set(got) - set(want))
            miss_r = sorted(set(want) - set(got))
            msg = f"{h}: retired list differs from classes.json"
            if miss_r:
                msg += " - missing " + ", ".join(miss_r)
            if extra_r:
                msg += " - not on hero today " + ", ".join(extra_r)
            bad.append(msg)

    total = sum(len(r) for r in heroes.values())
    if total != HEROES_EXPECTED * 4 or len(seen) != total:
        bad.append(f"{total} rows / {len(seen)} unique ids, expected {HEROES_EXPECTED * 4}")

    for c in C_CODES:
        need = 4 if c in ELEMENTS else 3
        if len(owners[c]) < need:
            bad.append(f"{c}: {len(owners[c])} owners, rule 4 asks {need}")

    # Threat coverage: enemy families of the threat map vs the Answers column.
    answers_by_stem = collections.defaultdict(set)
    for h, rows in heroes.items():
        for r in rows:
            for tok in re.findall(r"[A-Za-z_]+\d*(?:[-/]\d+)*", r["answers"]):
                s = stem(tok.lower())
                if s in enemy_stems:
                    answers_by_stem[s].add(h)
    fams = threat_families(doc, enemy_stems)
    all_fams = []
    for c, fs in fams.items():
        for f in fs:
            if f not in all_fams:
                all_fams.append(f)
    short = [(f, len(answers_by_stem[f])) for f in all_fams if len(answers_by_stem[f]) < args.min_answers]

    # Summary.
    print(f"{len(heroes)} heroes, {total} rows, {len(seen)} unique ids "
          f"({kinds['seed']} seed, {kinds['new']} new, {kinds['re-homed']} re-homed)")
    print("owners: " + " ".join(f"{c}:{len(owners[c])}" for c in sorted(owners, key=code_key)))
    print("new per batch: " + " ".join(f"5.{b}:{len(v)}" for b, v in sorted(new_by_batch.items())))
    print(f"threat codes: {len(fams)}, each owned by >= {args.min_answers} heroes: "
          f"{all(len(owners[c]) >= args.min_answers for c in fams)}")
    print(f"threat-map enemy families: {len(all_fams)}; named in Answers by >= {args.min_answers} "
          f"heroes: {len(all_fams) - len(short)} (the rest listed below, informational)")
    for c in fams:
        if len(owners[c]) < args.min_answers:
            bad.append(f"threat map {c}: {len(owners[c])} owning heroes, need {args.min_answers}")
    for f, n in short:
        # Informational: Answers cells often name a tag or brain ("Plated foes", "Tech") rather than
        # every family, so a family named by few heroes may still be answered through its code.
        print(f"  named by few: {f} ({n}: {', '.join(sorted(answers_by_stem[f])) or '-'})")
    for n in notes:
        print("note: " + n)
    if bad:
        print("PROBLEMS")
        for b in bad:
            print("  " + b)
        return 1
    print("OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
