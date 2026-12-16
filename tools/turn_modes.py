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
    python tools/turn_modes.py --economies Today,SharedBar   # both action-economy arms (GG-T3339)
    python tools/turn_modes.py --dry-run                    # print the dotnet commands and env, run nothing
    python tools/turn_modes.py --table artifacts/turn-modes/2026-11-24   # re-print the table from gathered JSONs
    python tools/turn_modes.py --ab Today,SharedBar --label ab   # the paired A/B and its pass bands (GG-T3344)
    python tools/turn_modes.py --table artifacts/turn-modes/2026-12-17-ab  # re-print the table and the A/B bands

The soak knobs it sets (HeldTurnSoakReport): CONVERGENCE_TURN_MODE, CONVERGENCE_ACTION_ECONOMY, CONVERGENCE_DIFFICULTY, CONVERGENCE_SOAK_STAGES (the
campaign is still played in order up to the last listed stage, only the listed ones are tallied), CONVERGENCE_SOAK_SEEDS
and CONVERGENCE_SOAK_OUT.

GG-T3344, --ab <base>,<arm>: paired runs. Both arms play the same stages, seeds (1-30 unless --seeds), bots and
difficulties with CONVERGENCE_SOAK_PAIRED=on, so each battle's seed depends only on (seed, stage, attempt) and only a
stage's first attempt is tallied; the arms pair on (stage, seed, attempt). The boss stages are played again with
CONVERGENCE_SOAK_PREP=off (the camp buys no stage counters) into <out>/prep-off/. The report gives, per cell (stage x bot
x difficulty) and pooled, win % per arm with a Wilson 95% CI and paired differences (mean and 95% CI) of party turns,
seconds, ability uses per party turn and pincer damage share, then PASS or FAIL per band of AB_BANDS, and is written to
<out>/ab-<date>.md. --table on such a folder prints it again.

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
ECONOMIES = ("Today", "SharedBar")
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
AB_SEEDS = "1-30"

# GG-T3344 (epic GG-T3335 decision 6): the A/B pass bands, as data. "base" is the first --ab arm (Today), "arm" the
# second (SharedBar). Each band is judged per mode x bot x difficulty and passes only when every one of its checks does.
AB_BANDS = (
    {"id": "a", "name": "Ability use goes up", "check": "uses_up",
     "rule": "arm's ability uses per party turn (all stages): 95% CI low end above base's mean"},
    {"id": "b", "name": "Pincers still win early stages", "check": "pincers_early",
     "stages": ("greenvalley-01", "lanternroad-02", "desert-02"), "min_pincer_pct": 60.0,
     "rule": "on each stage: arm's pincer damage share >= 60% and arm's win % not below base's Wilson CI"},
    {"id": "c", "name": "Gate stages reward preparing", "check": "prep_gap",
     "stages": BOSS_STAGES, "min_gap_points": 15.0,
     "rule": "on each boss stage: arm's win % prep-on minus prep-off >= 15 points, and not smaller than base's"},
    {"id": "d", "name": "Battles are not longer", "check": "not_longer", "max_rise": 0.10,
     "rule": "mean paired difference in party turns per battle (all stages) <= +10% of base's mean"},
)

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
    p.add_argument("--seeds", help=f"comma list of seeds and ranges, e.g. 1-30 (default 1,2,3; {AB_SEEDS} with --ab)")
    p.add_argument("--label", help="name the output folder artifacts/turn-modes/<today>-<label>")
    p.add_argument("--out", help="output folder (default artifacts/turn-modes/<today>[-<label>])")
    p.add_argument("--per-stage", action="store_true", help="also print a per-stage win-rate table")
    p.add_argument("--dry-run", action="store_true", help="print each dotnet command and its env, run nothing")
    p.add_argument("--table", metavar="DIR", help="only print the table (and the A/B bands) from the JSONs already gathered in DIR")
    p.add_argument("--ab", metavar="BASE,ARM", help="paired A/B of two economies, e.g. Today,SharedBar, with the pass bands (GG-T3344)")
    a = p.parse_args(argv)
    a.modes = csv(a.modes)
    a.economies = csv(a.economies)
    a.bots = csv(a.bots)
    a.difficulties = [int(d) for d in csv(a.difficulties)]
    a.stages = csv(a.stages)
    if a.ab is not None:
        a.ab = csv(a.ab)
        if len(a.ab) != 2 or a.ab[0] == a.ab[1]:
            p.error("--ab takes two different economies, base first (e.g. Today,SharedBar)")
        a.economies = list(a.ab)
    try:
        a.seeds = seeds(a.seeds or (AB_SEEDS if a.ab else ",".join(map(str, SEEDS))))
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


def run_one(args, mode, economy, difficulty, out, scratch, failed, stages=None, extra=None, tag=""):
    """One dotnet test run: both requested bots for one mode and economy at one difficulty (stages default to --stages;
    extra env and a tag such as "prep-off" for the --ab runs). Returns the gathered JSON paths."""
    arm = f"{mode}-{economy}"
    raw = os.path.join(scratch, f"{arm}-d{difficulty}{'-' + tag if tag else ''}")
    env = {
        "CONVERGENCE_TURN_MODE": mode,
        "CONVERGENCE_ACTION_ECONOMY": economy,
        "CONVERGENCE_DIFFICULTY": str(difficulty),
        "CONVERGENCE_SOAK_STAGES": ",".join(stages or args.stages),
        "CONVERGENCE_SOAK_SEEDS": ",".join(map(str, args.seeds)),
        "CONVERGENCE_SOAK_OUT": raw,
        **(extra or {}),
    }
    cmd = ["dotnet", "test", PROJ, "--filter", soak_filter(args.bots), "--logger", "console;verbosity=normal"]
    if args.dry_run:
        print(" ".join(f"{k}={v}" for k, v in env.items()))
        print("  " + subprocess.list2cmdline(cmd))
        return []
    os.makedirs(raw, exist_ok=True)
    os.makedirs(out, exist_ok=True)
    print(f"== {mode}, {economy}, difficulty {difficulty}{', ' + tag if tag else ''}: {', '.join(args.bots)} ==", flush=True)
    log = os.path.join(out, f"soak-{arm}-d{difficulty}.log")
    with open(log, "w", encoding="utf-8") as f:
        r = subprocess.run(cmd, cwd=ROOT, env={**os.environ, **env}, stdout=f, stderr=subprocess.STDOUT)
    if r.returncode != 0:
        print(f"   dotnet test exited {r.returncode}; see {log}", file=sys.stderr)
        failed.append(f"{arm}-d{difficulty}{'-' + tag if tag else ''}")
    gathered = []
    for bot in args.bots:
        src = os.path.join(raw, f"turn-mode-{arm}-{BOTS[bot]}.json")
        if not os.path.exists(src):
            print(f"   missing {src}", file=sys.stderr)
            failed.append(f"{arm}-{bot}-d{difficulty}{'-' + tag if tag else ''}")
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
        return f"{row.get('forfeitTurnForAbilityCurrencyForced', 0)}/{row.get('forfeitTurnForAbilityCurrencyChosen', 0)}"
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
        m = row.get("abilityCurrencyBySource")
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


# ---- GG-T3344: the paired A/B ------------------------------------------------------------------------------------

PREP_OFF = "prep-off"
Z95 = 1.96
# Two-sided 95% Student t quantiles by degrees of freedom; past 30 the normal 1.96 is used.
T95 = (12.706, 4.303, 3.182, 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228, 2.201, 2.179, 2.160, 2.145, 2.131,
       2.120, 2.110, 2.101, 2.093, 2.086, 2.080, 2.074, 2.069, 2.064, 2.060, 2.056, 2.052, 2.048, 2.045, 2.042)


def wilson(wins, n, z=Z95):
    """Wilson score interval of a win rate, in percent: (low, high). (0, 100) when there are no runs."""
    if n <= 0:
        return 0.0, 100.0
    p = wins / n
    centre = (p + z * z / (2 * n)) / (1 + z * z / n)
    half = z / (1 + z * z / n) * ((p * (1 - p) / n + z * z / (4 * n * n)) ** 0.5)
    return 100 * max(0.0, centre - half), 100 * min(1.0, centre + half)


def mean_ci(values):
    """(mean, low, high) of a sample, 95% Student t interval; None for an empty sample, a zero-width interval for one value."""
    n = len(values)
    if n == 0:
        return None
    m = sum(values) / n
    if n == 1:
        return m, m, m
    sd = (sum((v - m) ** 2 for v in values) / (n - 1)) ** 0.5
    t = T95[n - 2] if n - 1 <= len(T95) else Z95
    half = t * sd / n ** 0.5
    return m, m - half, m + half


def uses_per_turn(b):
    return b["abilityUses"] / b["partyTurns"] if b.get("partyTurns") else None


def pincer_pct(b):
    return 100.0 * b["pincerDamage"] / b["foeDamage"] if b.get("foeDamage") else None


# (column, per-battle value) of the paired differences.
AB_DIFFS = (
    ("party turns", lambda b: b.get("partyTurns")),
    ("secs", lambda b: b.get("seconds")),
    ("uses/party turn", uses_per_turn),
    ("pincer dmg %", pincer_pct),
)


def pair_key(b):
    return b["stage"], b["seed"], b.get("attempt", 0)


def paired_diffs(base, arm, value):
    """arm minus base of value(battle) over the battles both arms played (same stage, seed and attempt); a pair where
    either side has no value is left out."""
    by_key = {pair_key(b): b for b in base}
    out = []
    for b in arm:
        a = by_key.get(pair_key(b))
        if a is None:
            continue
        va, vb = value(a), value(b)
        if va is not None and vb is not None:
            out.append(vb - va)
    return out


def win_pct(battles):
    return 100.0 * sum(1 for b in battles if b.get("win")) / len(battles) if battles else None


def pooled_pincer_pct(battles):
    total = sum(b.get("foeDamage", 0) for b in battles)
    return 100.0 * sum(b.get("pincerDamage", 0) for b in battles) / total if total else None


def on_stage(battles, stage):
    return [b for b in battles if b["stage"] == stage]


def band_stages(band, replaced):
    """A band's stage ids after the run's stage replacements (stage-replacements.json)."""
    now = {r["was"]: r["now"] for r in replaced or []}
    return [now.get(s, s) for s in band.get("stages", ())]


def check_band(band, base, arm, base_off, arm_off, replaced=None):
    """One band for one mode x bot x difficulty: a list of (ok, detail), ok None when there is no data to judge."""
    kind = band["check"]
    if kind == "uses_up":
        b = mean_ci([v for v in map(uses_per_turn, base) if v is not None])
        a = mean_ci([v for v in map(uses_per_turn, arm) if v is not None])
        if b is None or a is None:
            return [(None, "no battles")]
        return [(a[1] > b[0], f"arm low {a[1]:.2f} vs base mean {b[0]:.2f}")]
    if kind == "pincers_early":
        out = []
        for st in band_stages(band, replaced):
            sb, sa = on_stage(base, st), on_stage(arm, st)
            share = pooled_pincer_pct(sa)
            if not sb or not sa or share is None:
                out.append((None, f"{st}: no battles"))
                continue
            lo, _ = wilson(sum(1 for x in sb if x.get("win")), len(sb))
            w = win_pct(sa)
            out.append((share >= band["min_pincer_pct"] and w >= lo,
                        f"{st}: pincer {share:.0f}% (min {band['min_pincer_pct']:.0f}), win {w:.0f}% vs base CI low {lo:.0f}%"))
        return out
    if kind == "prep_gap":
        out = []
        for st in band_stages(band, replaced):
            on_b, off_b, on_a, off_a = (on_stage(x, st) for x in (base, base_off, arm, arm_off))
            if not all((on_b, off_b, on_a, off_a)):
                out.append((None, f"{st}: no prep-on and prep-off battles in both arms"))
                continue
            gap_b, gap_a = win_pct(on_b) - win_pct(off_b), win_pct(on_a) - win_pct(off_a)
            out.append((gap_a >= band["min_gap_points"] and gap_a >= gap_b,
                        f"{st}: arm gap {gap_a:+.0f} points (min {band['min_gap_points']:.0f}), base gap {gap_b:+.0f}"))
        return out
    if kind == "not_longer":
        d = mean_ci(paired_diffs(base, arm, lambda x: x.get("partyTurns")))
        m = mean_ci([x["partyTurns"] for x in base if x.get("partyTurns") is not None])
        if d is None or m is None or m[0] <= 0:
            return [(None, "no pairs")]
        rise = d[0] / m[0]
        return [(rise <= band["max_rise"], f"{d[0]:+.1f} party turns on base {m[0]:.1f} = {100 * rise:+.0f}% (max +{100 * band['max_rise']:.0f}%)")]
    raise ValueError(f"band {band['id']}: unknown check {kind!r}")


def verdict(results):
    """PASS when every check passed, NO DATA when one had nothing to judge, else FAIL."""
    if any(ok is None for ok, _ in results):
        return "NO DATA"
    return "PASS" if all(ok for ok, _ in results) else "FAIL"


def load_battles(folder):
    """(mode, economy, bot, difficulty) -> tallied battles, from every turn-mode-*-d*.json in folder."""
    out = {}
    for *_, mode, economy, bot, diff, data in load(folder) if os.path.isdir(folder) else []:
        out.setdefault((mode, economy, bot, diff), []).extend(data.get("battles", []))
    return out


def fmt_ci(ci, digits=1, sign=True):
    if ci is None:
        return "-"
    f = f"{{:{'+' if sign else ''}.{digits}f}}"
    return f"{f.format(ci[0])} [{f.format(ci[1])}, {f.format(ci[2])}]"


def fmt_win(battles):
    if not battles:
        return "-"
    k = sum(1 for b in battles if b.get("win"))
    lo, hi = wilson(k, len(battles))
    return f"{100.0 * k / len(battles):.0f} [{lo:.0f}, {hi:.0f}] ({k}/{len(battles)})"


def ab_report(folder, base_name, arm_name, bands=AB_BANDS):
    """The A/B markdown for a gathered folder and whether every band passed."""
    on, off = load_battles(folder), load_battles(os.path.join(folder, PREP_OFF))
    replaced = []
    rp = os.path.join(folder, "stage-replacements.json")
    if os.path.exists(rp):
        with open(rp, encoding="utf-8") as f:
            replaced = json.load(f)
    groups = sorted({(m, bot, d) for (m, e, bot, d) in on if e in (base_name, arm_name)},
                    key=lambda g: (MODES.index(g[0]) if g[0] in MODES else 99, g[2], g[1]))
    lines = [f"# A/B: {base_name} (base) vs {arm_name} (arm)", "",
             "Win % with a Wilson 95% CI (wins/runs); paired differences are arm minus base, mean [95% CI], over battles",
             "with the same stage, seed and attempt.", "",
             f"| mode | bot | diff | stage | pairs | {base_name} win % | {arm_name} win % | "
             + " | ".join(f"diff {c}" for c, _ in AB_DIFFS) + " |",
             "|---|---|---|---|---|---|---|" + "---|" * len(AB_DIFFS)]
    verdicts = {band["id"]: [] for band in bands}
    for mode, bot, diff in groups:
        base, arm = on.get((mode, base_name, bot, diff), []), on.get((mode, arm_name, bot, diff), [])
        stages = []
        for b in base + arm:
            if b["stage"] not in stages:
                stages.append(b["stage"])
        for st in stages + ["ALL"]:
            sb, sa = (base, arm) if st == "ALL" else (on_stage(base, st), on_stage(arm, st))
            pairs = len(paired_diffs(sb, sa, lambda x: 0))
            diffs = [fmt_ci(mean_ci(paired_diffs(sb, sa, v)), 2 if c == "uses/party turn" else 1) for c, v in AB_DIFFS]
            lines.append(f"| {mode} | {bot} | {diff} | {st} | {pairs} | {fmt_win(sb)} | {fmt_win(sa)} | " + " | ".join(diffs) + " |")
        for band in bands:
            res = check_band(band, base, arm, off.get((mode, base_name, bot, diff), []),
                             off.get((mode, arm_name, bot, diff), []), replaced)
            verdicts[band["id"]].append((f"{mode} {bot} d{diff}", verdict(res), res))
    lines += ["", "## Pass bands", ""]
    all_pass = bool(groups)
    for band in bands:
        rows = verdicts[band["id"]]
        v = "NO DATA" if not rows else ("PASS" if all(r[1] == "PASS" for r in rows) else
                                        "FAIL" if any(r[1] == "FAIL" for r in rows) else "NO DATA")
        all_pass = all_pass and v == "PASS"
        lines.append(f"- **({band['id']}) {band['name']}: {v}** ({band['rule']})")
        for label, rv, res in rows:
            lines.append(f"  - {label}: {rv}: " + "; ".join(d for _, d in res))
    lines += ["", f"**All bands: {'PASS' if all_pass else 'FAIL'}**"]
    return "\n".join(lines), all_pass


def has_ab(folder, base_name, arm_name):
    """True when folder holds per-battle records of both arms (an --ab run)."""
    economies = {e for (_, e, _, _), b in load_battles(folder).items() if b}
    return base_name in economies and arm_name in economies


def gate_stages(stages, replaced):
    """The boss stages of the run (after replacements) the prep-off arm plays."""
    now = {r["was"]: r["now"] for r in replaced}
    return [s for s in (now.get(b, b) for b in BOSS_STAGES) if s in stages]


def main(argv=None):
    args = parse_args(sys.argv[1:] if argv is None else argv)
    if args.table:
        print(table(load(args.table), args.per_stage))
        base_name, arm_name = args.ab or ECONOMIES
        if has_ab(args.table, base_name, arm_name):
            print()
            print(ab_report(args.table, base_name, arm_name)[0])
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
    paired = {"CONVERGENCE_SOAK_PAIRED": "on"} if args.ab else None
    gates = gate_stages(args.stages, replaced) if args.ab else []
    if args.ab:
        print(f"A/B: {args.ab[0]} (base) vs {args.ab[1]} (arm), paired; prep-off on "
              + (", ".join(gates) if gates else "no boss stage in --stages, so band (c) has no data"))
    failed, gathered = [], []
    for mode in args.modes:
        for economy in args.economies:
            for diff in args.difficulties:
                gathered += run_one(args, mode, economy, diff, out, scratch, failed, extra=paired)
                if gates:
                    run_one(args, mode, economy, diff, os.path.join(out, PREP_OFF), scratch, failed, stages=gates,
                            extra={**paired, "CONVERGENCE_SOAK_PREP": "off"}, tag=PREP_OFF)
    if args.dry_run:
        return 0
    md = table(load(out, gathered), args.per_stage)
    with open(os.path.join(out, "table.md"), "w", encoding="utf-8") as f:
        f.write(md + "\n")
    print()
    print(md)
    if args.ab:
        report, _ = ab_report(out, *args.ab)
        with open(os.path.join(out, f"ab-{datetime.date.today().isoformat()}.md"), "w", encoding="utf-8") as f:
            f.write(report + "\n")
        print()
        print(report)
    if failed:
        print("FAILED: " + ", ".join(failed), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
