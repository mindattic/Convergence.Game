"""Region wave budgets: an authoring guide for a region's 10 hand-crafted stages (GG-T2640, docs/REGIONS.md rules 2, 3
and 7, BIBLE 34.2 items 3, 8 and 9). Read-only; no game, no soak.

A foe's power is a rough static threat at its fight level: its max HP (Formulas.MaxHp at Formulas.StatsAtLevel, plus
armour plate) times its best attack stat (Strength or Intelligence), over 100, times its footprint (a 2x2 boss counts
4). Every foe fights at the stage's level (BattleRunner.Setup: max(spawn level, the stage's LevelOverride)), so a wave's
budget is the sum of its foes' power at that level, and a stage's is the sum of its waves.

    python -I tools/region_waves.py pool greenvalley      the region's foes by family tag and power tier
    python -I tools/region_waves.py budget greenvalley    each stage and wave: power now, and the target to author to
    python -I tools/region_waves.py check greenvalley     exit 1 when the region breaks an authoring rule
    python -I tools/region_waves.py check all             every region

`check` rules: a region lists exactly 10 stages; each stage's power is at least 90% of the stage before it (difficulty
rises across the 10, with room for a breather after a boss; a stage with a board rule counts 25% more, since the floor
fights too); inside a stage the last wave is the strongest or within
10% of it, and no wave is weaker than 60% of the first (the waves rise); no wave's roster repeats another wave anywhere
in the region; the region's stage 10 fields a boss (a class with boss phases or a footprint larger than 1x1).
"""
import argparse
import collections
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONTENT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content")
STATS = ("Strength", "Vitality", "Agility", "Speed", "Intelligence", "Wisdom")
PLATE_PIP_HP = 6        # a plate pip weighs about 6 HP of body (GG-T3224: pips are fixed, no level scaling; a guide, not the rules)
STAGES_PER_REGION = 10  # ThemeDef.RegionStages
RISE_FLOOR = 0.90       # a stage may dip to 90% of the one before
LAST_WAVE_SLACK = 0.90  # the last wave is the strongest, or within 10% of it
FIRST_WAVE_FLOOR = 0.60
RULE_BONUS = 1.25       # a stage with a board rule (slime, barricades, flood...) fights harder than its roster
# Stages kept short on purpose: static power counts long fights as hard ones, so the rise and last-wave rules are skipped.
PACED = {
    "cave-05": "GG-T3675: the Chain Warden and the Skelepede stand alone; the coiler's tail and the Warden's rule are not in power",
}


def load(name):
    with open(os.path.join(CONTENT, name), encoding="utf-8-sig") as f:
        return json.load(f)


def stats_at(cls, level):
    """Formulas.StatsAtLevel: base, plus growth per level past 1, plus milestone growth at its level; floored."""
    s = {k: float((cls.get("BaseStats") or {}).get(k, 0)) for k in STATS}
    growth = cls.get("Growth") or {}
    miles = {m.get("Level"): m.get("Growth") or {} for m in cls.get("Milestones") or [] if isinstance(m, dict)}
    for lv in range(2, max(1, level) + 1):
        for k in STATS:
            s[k] += growth.get(k, 0) + miles.get(lv, {}).get(k, 0)
    return {k: int(v) for k, v in s.items()}


def power(cls, level):
    if not cls:
        return 0.0
    s = stats_at(cls, level)
    hp = 12 + s["Vitality"] * 5 + level
    plate = sum(w.get("Pips", 0) for w in cls.get("Plates") or []) * PLATE_PIP_HP
    fp = cls.get("Footprint") or {}
    area = max(1, int(fp.get("W", 1) or 1) * int(fp.get("H", 1) or 1))
    return (hp + plate) * max(s["Strength"], s["Intelligence"]) / 100.0 * area


def is_boss(cls):
    fp = (cls or {}).get("Footprint") or {}
    return bool((cls or {}).get("BossPhases")) or (fp.get("W", 1) or 1) * (fp.get("H", 1) or 1) > 1


class Db:
    def __init__(self):
        self.classes = {c["Id"]: c for c in load("classes.json")}
        self.stages = {s["Id"]: s for s in load("stages.json")}
        self.groups = {g["Id"]: g for g in load("encounters.json")}
        self.themes = {t["Id"]: t for t in load("campaign.json").get("Themes") or []}

    def region_stages(self, theme):
        t = self.themes[theme]
        return [e["Id"] for e in t.get("Entries") or [] if e.get("Kind") == "Stage" and e.get("Id")]

    def wave_foes(self, wave):
        """A wave's foe class ids: its Enemies, or its encounter Group's."""
        if wave.get("Enemies") is not None:
            return [e.get("Class") for e in wave["Enemies"] if e.get("Class")]
        g = self.groups.get(wave.get("Group") or "")
        return [e.get("Class") for e in (g or {}).get("Enemies") or [] if e.get("Class")]

    def stage_waves(self, sid):
        """[(foe ids, wave power)] for each wave of stage sid at its level."""
        st = self.stages[sid]
        lv = st.get("LevelOverride") or 1
        out = []
        for w in st.get("Waves") or []:
            foes = self.wave_foes(w)
            # A spawn's Level lifts that foe above the stage's (the game fields max(spawn, stage level), BattleRunner.Setup).
            levels = [max(lv, e.get("Level") or 1) for e in w["Enemies"] if e.get("Class")] if w.get("Enemies") is not None else [lv] * len(foes)
            out.append((foes, sum(power(self.classes.get(c), l) for c, l in zip(foes, levels))))
        return out


def target_curve(n_stages=STAGES_PER_REGION):
    """Relative targets: stage k rises ~6% a stage (the level climbs too), wave j from 0.8 to 1.2 of the stage mean."""
    return [[(1 + 0.06 * k) * (0.8 + 0.1 * j) for j in range(5)] for k in range(n_stages)]


def cmd_pool(db, theme):
    seen = collections.Counter()
    for sid in db.region_stages(theme):
        for foes, _ in db.stage_waves(sid):
            seen.update(foes)
    lv = db.stages[db.region_stages(theme)[0]].get("LevelOverride") or 1
    by_tag = collections.defaultdict(list)
    for c, n in seen.items():
        cls = db.classes.get(c) or {}
        tag = (cls.get("Tags") or ["(untagged)"])[0]
        by_tag[tag].append((power(cls, lv), c, n, is_boss(cls)))
    print(f"{theme}: {len(seen)} foe classes, power at level {lv}")
    for tag in sorted(by_tag):
        rows = sorted(by_tag[tag], reverse=True)
        print(f"  {tag}: " + ", ".join(f"{c}{' [boss]' if b else ''} {p:.0f} (x{n})" for p, c, n, b in rows))


def cmd_budget(db, theme):
    ids = db.region_stages(theme)
    waves = [db.stage_waves(s) for s in ids]
    first = sum(p for _, p in waves[0]) / 5 if waves and waves[0] else 1
    curve = target_curve(len(ids))
    print(f"{theme}: stage power now -> target (relative to stage 1's mean wave {first:.0f})")
    for k, (sid, ws) in enumerate(zip(ids, waves)):
        lv = db.stages[sid].get("LevelOverride")
        cells = "  ".join(f"{p:5.0f}>{first * curve[k][j]:5.0f}" for j, (_, p) in enumerate(ws))
        print(f"  {k + 1:2} {sid:<17} L{lv:<3} total {sum(p for _, p in ws):6.0f}  | {cells}")


def check(db, theme):
    probs = []
    ids = db.region_stages(theme)
    if len(ids) != STAGES_PER_REGION:
        probs.append(f"lists {len(ids)} stages, not {STAGES_PER_REGION}")
    rosters = {}
    prev_total = None
    for k, sid in enumerate(ids):
        ws = db.stage_waves(sid)
        total = sum(p for _, p in ws) * (RULE_BONUS if db.stages[sid].get("Rules") else 1)
        if sid not in PACED and prev_total and total < RISE_FLOOR * prev_total:
            probs.append(f"stage {k + 1} {sid}: power {total:.0f} is under {RISE_FLOOR:.0%} of the stage before ({prev_total:.0f})")
        prev_total = total
        if ws:
            top = max(p for _, p in ws)
            if sid not in PACED and ws[-1][1] < LAST_WAVE_SLACK * top:
                probs.append(f"stage {k + 1} {sid}: last wave {ws[-1][1]:.0f} is not its strongest ({top:.0f})")
            for j, (_, p) in enumerate(ws[1:], 2):
                if p < FIRST_WAVE_FLOOR * ws[0][1]:
                    probs.append(f"stage {k + 1} {sid}: wave {j} ({p:.0f}) is under {FIRST_WAVE_FLOOR:.0%} of wave 1 ({ws[0][1]:.0f})")
        for j, (foes, _) in enumerate(ws, 1):
            key = tuple(sorted(foes))
            if key in rosters:
                probs.append(f"stage {k + 1} {sid} wave {j}: same roster as {rosters[key]}")
            else:
                rosters[key] = f"{sid} wave {j}"
    if ids and not any(is_boss(db.classes.get(c)) for foes, _ in db.stage_waves(ids[-1]) for c in foes):
        probs.append(f"stage 10 {ids[-1]}: fields no boss")
    return probs


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("command", choices=["pool", "budget", "check"])
    ap.add_argument("theme", help="a campaign theme id (greenvalley, bloom, ...), or 'all' for check")
    a = ap.parse_args(argv)
    db = Db()
    themes = list(db.themes) if a.theme == "all" else [a.theme]
    for t in themes:
        if t not in db.themes:
            ap.error(f"unknown theme '{t}' ({', '.join(db.themes)})")
    if a.command == "pool":
        for t in themes:
            cmd_pool(db, t)
        return 0
    if a.command == "budget":
        for t in themes:
            cmd_budget(db, t)
        return 0
    bad = 0
    for t in themes:
        probs = check(db, t)
        print(f"{t}: {'ok' if not probs else str(len(probs)) + ' problem(s)'}")
        for p in probs:
            print("  " + p)
        bad += len(probs)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
