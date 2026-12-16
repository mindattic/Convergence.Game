"""Turn-mode comparison soak (GG-T778, docs/TURN_MODES.md).

For each requested turn mode and difficulty, runs the HeldTurnSoakReport bot soak headlessly
(`dotnet test --filter`) with CONVERGENCE_TURN_MODE set to that mode, on one fixed stage list and seed set, for the smart
(greedy, randomness 0) and casual (randomness 0.5) bots, once per action economy (GG-T3339, CONVERGENCE_ACTION_ECONOMY).
The soak writes turn-mode-<mode>-<economy>-<bot>.json per bot (GG-T913); this script gathers them into
artifacts/turn-modes/<date>/ as turn-mode-<mode>-<economy>-<bot>-d<difficulty>.json and prints one markdown comparison
table (the docs/TURN_MODES.md metrics, all listed stages pooled), plus a per-stage win table with --per-stage.

    python tools/turn_modes.py                              # AnyHeroEveryTurn (Mode A), both bots, difficulty 5 and 10
    python tools/turn_modes.py --modes AnyHeroEveryTurn --per-stage --label baseline   # the Mode A re-baseline (GG-T3337)
    python tools/turn_modes.py --modes PartyWindow,AnyHeroEveryTurn --bots smart --seeds 1-30
    python tools/turn_modes.py --economies Today,Momentum   # both action-economy arms (GG-T3339)
    python tools/turn_modes.py --dry-run                    # print the dotnet commands and env, run nothing
    python tools/turn_modes.py --table artifacts/turn-modes/2026-11-24   # re-print the table from gathered JSONs

The soak knobs it sets (HeldTurnSoakReport): CONVERGENCE_TURN_MODE, CONVERGENCE_ACTION_ECONOMY, CONVERGENCE_DIFFICULTY, CONVERGENCE_SOAK_STAGES (the
campaign is still played in order up to the last listed stage, only the listed ones are tallied), CONVERGENCE_SOAK_SEEDS
and CONVERGENCE_SOAK_OUT.

GG-T3337: every stage id is checked against campaign.json before anything runs. A fixed-list stage that is gone is
replaced by the nearest stage of the same region in the same boss slot (a stage straight after a boss_intro_* dialogue
is a boss stage) and the swap is printed and written to stage-replacements.json; an id given with --stages that is gone
fails with that id.
"""
import argparse
import datetime
import glob
import json
import os
import re
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJ = os.path.join(ROOT, "Tests", "Core.Tests", "Core.Tests.csproj")
CAMPAIGN = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "campaign.json")

MODES = ("PartyWindow", "AnyHeroEveryTurn", "UnmovedThisRound", "HeroTimeline")
ECONOMIES = ("Today", "Momentum")
# The soak's own test-case labels: "smart" is the greedy HeroBot (randomness 0).
BOTS = {"smart": "greedy", "casual": "casual"}
DIFFICULTIES = (5, 10)
# One stage per main-campaign region (the nine themes before the greenvalley-04 wall, GG-T742/GG-T919), spanning early,
# mid and late campaign. Since the GG-T2636 re-cut, cave-03 (cyclopes) and cathedral-03 (hierarch, the finale) are its
# boss stages. Fixed: every mode is measured on exactly these (a stage that is gone is replaced, see check_stages).
STAGES = ("greenvalley-01", "lanternroad-02", "desert-02", "swamp-01", "cave-03",
          "still-02", "cityruins-02", "cathedral-03", "bloom-03")
# The fixed list's boss stages, so a missing one is replaced by a boss stage (check_stages).
BOSS_STAGES = ("cave-03", "cathedral-03")
SEEDS = (1, 2, 3)

# (column, json key, format) for the ALL row of each run, docs/TURN_MODES.md metric order.
COLUMNS = (
    ("win %", "winPct", "{:.0f}"),
    ("runs", "runs", "{}"),
    ("capped", "capped", "{}"),
    ("hero acts/run", "heroActionsPerRun", "{:.1f}"),
    ("enemy turns/run", "enemyTurnsPerRun", "{:.1f}"),
    ("secs/run", "secondsPerRun", "{:.0f}"),
    ("heroes/turn", "heroesPerTurn", "{:.2f}"),
    ("legal acts/turn", "legalActionsPerTurn", "{:.1f}"),
    ("hero acts/enemy turn", "heroActionsPerEnemyTurn", "{:.2f}"),
    ("downtime max", "downtimeMax", "{}"),
    ("downtime avg", "downtimeAvg", "{:.1f}"),
    ("enemy-s/stretch", "enemyOnlySecondsPerStretch", "{:.2f}"),
    ("pincers", "pincers", "{}"),
    ("chains", "chains", "{}"),
    ("guard forced/chosen", None, None),
    ("skill/spell/item", None, None),
    ("mana guard/pincer/other", None, None),
    ("refusals", "refusals", "{}"),
    # GG-T3337: the Mode A re-baseline metrics (SoakMetrics).
    ("party turns/battle", "partyTurnsPerBattle", "{:.1f}"),
    ("abilities/party turn", "abilitiesPerPartyTurn", "{:.2f}"),
    ("skill/spell/item/gear", None, None),
    ("abilities with a move", "abilitiesWithMove", "{}"),
    ("foe dmg pincer/ability %", None, None),
    ("pips/walls", None, None),
    ("weak/resist/immune", None, None),
    ("combo ranks", None, None),
    ("mana pincer/kill/guard/weak/other", None, None),
)


def csv(value):
    return [v.strip() for v in value.split(",") if v.strip()]


def seeds(value):
    """A comma list of seeds and inclusive ranges: "1-30", "1,2,5-8"."""
    out = []
    for part in csv(value):
        m = re.fullmatch(r"(\d+)-(\d+)", part)
        if m:
            lo, hi = int(m.group(1)), int(m.group(2))
            if lo > hi:
                raise ValueError(f"seed range {part!r} runs backwards")
            out += [n for n in range(lo, hi + 1) if n not in out]
        elif int(part) not in out:
            out.append(int(part))
    return out


def campaign_regions(path=CAMPAIGN):
    """Region id -> its stages in play order, each (stage id, boss slot). A stage is in a boss slot when a boss_intro_*
    dialogue comes after the stage before it."""
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    regions = {}
    for theme in data.get("Themes", []):
        stages, boss = [], False
        for e in theme.get("Entries", []):
            if e.get("Kind") == "Dialogue" and str(e.get("Id", "")).startswith("boss_intro"):
                boss = True
            elif e.get("Kind") == "Stage":
                stages.append((e["Id"], boss))
                boss = False
        regions[theme["Id"]] = stages
    return regions


def check_stages(wanted, fixed, regions):
    """Every id in wanted must be a campaign stage. A missing id of the fixed list is replaced by the nearest stage
    (by its number) of the region its prefix names, in the same boss slot as the stage it had before; returns
    (stages, replacements). Raises ValueError naming any other missing id."""
    known = {sid for stages in regions.values() for sid, _ in stages}
    out, replaced, missing = [], [], []
    for sid in wanted:
        if sid in known:
            out.append(sid)
            continue
        prefix, _, num = sid.rpartition("-")
        region = next((r for r, st in regions.items() if any(x.rpartition("-")[0] == prefix for x, _ in st)), None)
        if sid not in fixed or region is None or not num.isdigit():
            missing.append(sid)
            continue
        boss = sid in BOSS_STAGES
        pool = [(abs(int(x.rpartition("-")[2]) - int(num)), x) for x, b in regions[region]
                if b == boss and x.rpartition("-")[2].isdigit() and x not in out and x not in wanted]
        if not pool:
            missing.append(sid)
            continue
        new = min(pool)[1]
        out.append(new)
        replaced.append({"was": sid, "now": new, "region": region, "boss": boss})
    if missing:
        raise ValueError(f"not campaign stages in {os.path.relpath(CAMPAIGN, ROOT)}: {', '.join(missing)}")
    return out, replaced


def parse_args(argv):
    p = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--modes", default="AnyHeroEveryTurn",
                   help=f"comma list of {', '.join(MODES)} (default AnyHeroEveryTurn, the only mode in play since GG-T2445)")
    p.add_argument("--economies", default="Today", help=f"comma list of {', '.join(ECONOMIES)} (default Today)")
    p.add_argument("--bots", default="smart,casual", help="comma list of smart, casual (default both)")
    p.add_argument("--difficulties", default=",".join(map(str, DIFFICULTIES)), help="comma list of 1..10 (default 5,10)")
    p.add_argument("--stages", default=",".join(STAGES), help="comma list of campaign stage ids (default: the fixed list)")
    p.add_argument("--seeds", default=",".join(map(str, SEEDS)), help="comma list of seeds and ranges, e.g. 1-30 (default 1,2,3)")
    p.add_argument("--label", help="name the output folder artifacts/turn-modes/<today>-<label>")
    p.add_argument("--out", help="output folder (default artifacts/turn-modes/<today>[-<label>])")
    p.add_argument("--per-stage", action="store_true", help="also print a per-stage win-rate table")
    p.add_argument("--dry-run", action="store_true", help="print each dotnet command and its env, run nothing")
    p.add_argument("--table", metavar="DIR", help="only print the table from the JSONs already gathered in DIR")
    a = p.parse_args(argv)
    a.modes = csv(a.modes)
    a.economies = csv(a.economies)
    a.bots = csv(a.bots)
    a.difficulties = [int(d) for d in csv(a.difficulties)]
    a.stages = csv(a.stages)
    try:
        a.seeds = seeds(a.seeds)
    except ValueError as e:
        p.error(f"--seeds: {e}")
    if a.label and not re.fullmatch(r"[A-Za-z0-9_.-]+", a.label):
        p.error(f"--label {a.label!r}: letters, digits, '.', '_' and '-' only")
    for m in a.modes:
        if m not in MODES:
            p.error(f"unknown mode {m!r} (one of {', '.join(MODES)})")
    for e in a.economies:
        if e not in ECONOMIES:
            p.error(f"unknown economy {e!r} (one of {', '.join(ECONOMIES)})")
    for b in a.bots:
        if b not in BOTS:
            p.error(f"unknown bot {b!r} (one of {', '.join(BOTS)})")
    for d in a.difficulties:
        if not 1 <= d <= 10:
            p.error(f"difficulty {d} is outside 1..10")
    return a


def soak_filter(bots):
    names = "|".join(f"Name~{BOTS[b]}" for b in bots)
    return f"FullyQualifiedName~HeldTurnSoakReport&({names})"


def run_one(args, mode, economy, difficulty, out, scratch, failed):
    """One dotnet test run: both requested bots for one mode and economy at one difficulty. Returns the gathered JSON paths."""
    arm = f"{mode}-{economy}"
    raw = os.path.join(scratch, f"{arm}-d{difficulty}")
    env = {
        "CONVERGENCE_TURN_MODE": mode,
        "CONVERGENCE_ACTION_ECONOMY": economy,
        "CONVERGENCE_DIFFICULTY": str(difficulty),
        "CONVERGENCE_SOAK_STAGES": ",".join(args.stages),
        "CONVERGENCE_SOAK_SEEDS": ",".join(map(str, args.seeds)),
        "CONVERGENCE_SOAK_OUT": raw,
    }
    cmd = ["dotnet", "test", PROJ, "--filter", soak_filter(args.bots), "--logger", "console;verbosity=normal"]
    if args.dry_run:
        print(" ".join(f"{k}={v}" for k, v in env.items()))
        print("  " + subprocess.list2cmdline(cmd))
        return []
    os.makedirs(raw, exist_ok=True)
    print(f"== {mode}, {economy}, difficulty {difficulty}: {', '.join(args.bots)} ==", flush=True)
    log = os.path.join(out, f"soak-{arm}-d{difficulty}.log")
    with open(log, "w", encoding="utf-8") as f:
        r = subprocess.run(cmd, cwd=ROOT, env={**os.environ, **env}, stdout=f, stderr=subprocess.STDOUT)
    if r.returncode != 0:
        print(f"   dotnet test exited {r.returncode}; see {log}", file=sys.stderr)
        failed.append(f"{arm}-d{difficulty}")
    gathered = []
    for bot in args.bots:
        src = os.path.join(raw, f"turn-mode-{arm}-{BOTS[bot]}.json")
        if not os.path.exists(src):
            print(f"   missing {src}", file=sys.stderr)
            failed.append(f"{arm}-{bot}-d{difficulty}")
            continue
        dst = os.path.join(out, f"turn-mode-{arm}-{bot}-d{difficulty}.json")
        shutil.copyfile(src, dst)
        held = os.path.join(raw, f"held-turn-{BOTS[bot]}.json")
        if os.path.exists(held):
            shutil.copyfile(held, os.path.join(out, f"held-turn-{arm}-{bot}-d{difficulty}.json"))
        gathered.append(dst)
    return gathered


def load(out, paths=None):
    """Runs from the given paths, or (--table) every turn-mode-*-d*.json in out."""
    runs = []
    for path in sorted(glob.glob(os.path.join(out, "turn-mode-*-d*.json")) if paths is None else paths):
        name = os.path.basename(path)[len("turn-mode-"):-len(".json")]
        mode, economy, bot, diff = name.rsplit("-", 3)
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        runs.append((MODES.index(mode) if mode in MODES else 99, mode, economy, bot, int(diff[1:]), data))
    runs.sort(key=lambda r: (r[0], r[4], r[3], ECONOMIES.index(r[2]) if r[2] in ECONOMIES else 99))
    return runs


def cell(row, key, fmt, column):
    if column == "guard forced/chosen":
        return f"{row.get('guardsForced', 0)}/{row.get('guardsChosen', 0)}"
    if column == "skill/spell/item":
        u = row.get("uses", {})
        return f"{u.get('Skill', 0)}/{u.get('Spell', 0)}/{u.get('Item', 0)}"
    if column == "mana guard/pincer/other":
        m = row.get("mana", {})
        other = sum(v for k, v in m.items() if k not in ("guard", "pincer"))
        return f"{m.get('guard', 0)}/{m.get('pincer', 0)}/{other}"
    if column == "skill/spell/item/gear":
        u = row.get("usesPerPartyTurn")
        if u is None:
            return "-"
        return "/".join(f"{u.get(k, 0):.2f}" for k in ("Skill", "Spell", "Item", "Gear"))
    if column == "foe dmg pincer/ability %":
        if "foeDamagePincerPct" not in row:
            return "-"
        return f"{row['foeDamagePincerPct']:.0f}/{row.get('foeDamageAbilityPct', 0):.0f}"
    if column == "pips/walls":
        return "-" if "pipsStripped" not in row else f"{row['pipsStripped']}/{row.get('wallsBroken', 0)}"
    if column == "weak/resist/immune":
        return "-" if "weakHits" not in row else f"{row['weakHits']}/{row.get('resistHits', 0)}/{row.get('immuneHits', 0)}"
    if column == "combo ranks":
        ranks = row.get("comboRanks")
        return "-" if ranks is None else " ".join(f"{k}:{v}" for k, v in ranks.items()) or "0"
    if column == "mana pincer/kill/guard/weak/other":
        m = row.get("manaBySource")
        return "-" if m is None else "/".join(str(m.get(k, 0)) for k in ("pincer", "kill", "guard", "weak", "other"))
    v = row.get(key)
    return "-" if v is None else fmt.format(v)


def table(runs, per_stage):
    lines = ["| mode | economy | bot | diff | " + " | ".join(c[0] for c in COLUMNS) + " |",
             "|---|---|---|---|" + "---|" * len(COLUMNS)]
    for _, mode, economy, bot, diff, data in runs:
        row = data.get("all", {})
        lines.append(f"| {mode} | {economy} | {bot} | {diff} | " + " | ".join(cell(row, k, f, c) for c, k, f in COLUMNS) + " |")
    if per_stage and runs:
        stages = []
        for *_, data in runs:
            for s in data.get("stages", {}):
                if s not in stages:
                    stages.append(s)
        lines += ["", "Per-stage win % (wins/runs):", "",
                  "| mode | economy | bot | diff | " + " | ".join(stages) + " |",
                  "|---|---|---|---|" + "---|" * len(stages)]
        for _, mode, economy, bot, diff, data in runs:
            st = data.get("stages", {})
            cells = [f"{st[s]['winPct']:.0f} ({st[s]['wins']}/{st[s]['runs']})" if s in st else "-" for s in stages]
            lines.append(f"| {mode} | {economy} | {bot} | {diff} | " + " | ".join(cells) + " |")
    return "\n".join(lines)


def main(argv=None):
    args = parse_args(sys.argv[1:] if argv is None else argv)
    if args.table:
        print(table(load(args.table), args.per_stage))
        return 0
    folder = datetime.date.today().isoformat() + (f"-{args.label}" if args.label else "")
    out = args.out or os.path.join(ROOT, "artifacts", "turn-modes", folder)
    scratch = os.path.join(out, "raw")
    try:
        args.stages, replaced = check_stages(args.stages, STAGES, campaign_regions())
    except ValueError as e:
        print(f"turn_modes: {e}", file=sys.stderr)
        return 2
    for r in replaced:
        print(f"stage {r['was']} is gone: replaced by {r['now']} ({r['region']}, {'boss' if r['boss'] else 'non-boss'} slot)")
    print(f"modes: {', '.join(args.modes)}; economies: {', '.join(args.economies)}")
    print(f"stages: {', '.join(args.stages)}")
    print(f"seeds: {', '.join(map(str, args.seeds))}; bots: {', '.join(args.bots)}; difficulties: "
          f"{', '.join(map(str, args.difficulties))}; out: {out}")
    if not args.dry_run:
        os.makedirs(out, exist_ok=True)
        if replaced:
            with open(os.path.join(out, "stage-replacements.json"), "w", encoding="utf-8") as f:
                json.dump(replaced, f, indent=2)
    failed, gathered = [], []
    for mode in args.modes:
        for economy in args.economies:
            for diff in args.difficulties:
                gathered += run_one(args, mode, economy, diff, out, scratch, failed)
    if args.dry_run:
        return 0
    md = table(load(out, gathered), args.per_stage)
    with open(os.path.join(out, "table.md"), "w", encoding="utf-8") as f:
        f.write(md + "\n")
    print()
    print(md)
    if failed:
        print("FAILED: " + ", ".join(failed), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
