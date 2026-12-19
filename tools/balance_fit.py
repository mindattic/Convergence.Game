"""GG-T3093: the balance optimizer. A coordinate search over BalanceSim's override knobs (GG-T3090): each candidate is a
set of multipliers, run through BalanceSim for every storyline and profile asked for, scored with balance_report
(GG-T3092) against docs/BALANCE_TARGETS.md, and the best one found is written as a proposal:

    artifacts/balance/<run>/proposal.json   the chosen multipliers, the content values they give, the score history
    artifacts/balance/<run>/proposal.md     why: what each accepted step fixed, and what is still out of band

    python tools/balance_fit.py [--storyline cdos] [--storyline cdos-demo] [--profile steady ...] [--runs 20]
                                [--seed 1] [--difficulty 10] [--max-cycles 2000] [--passes 3] [--step 0.15]
                                [--min-step 0.03] [--max-evals 60] [--jobs 3] [--knob EnemyHp ...] [--start FILE]
                                [--run NAME] [--no-build] [--sim PATH]

    --storyline S   cdos (Fall of Somnolith) and/or cdos-demo (Prologue), repeatable (default both)
    --profile P     casual, steady, greedy, repeatable (default all three)
    --runs N        seeds per profile per candidate (default 20, the report's minimum; fewer reads as "too few")
    --passes N      coordinate passes; the step shrinks by half after a pass that finds nothing (default 3)
    --step F        the first relative step: each knob is tried at x(1+F) and x(1-F) (default 0.15)
    --min-step F    stop once the step falls below this (default 0.03)
    --max-evals N   candidates simulated at most, the baseline included (default 60)
    --jobs N        BalanceSim processes at once (default 3)
    --knob K        only search these knobs, repeatable (default every knob: EnemyHp, EnemyStrike, GoldRewards,
                    XpRewards, XpToNext, ShopPrices, ShopTier1..ShopTier8)
    --start FILE    an overrides .json to start from instead of all 1.0 (e.g. an earlier proposal's overrides.json)
    --no-build      skip `dotnet build` of Tests/BalanceSim (use the last Release build)
    --sim PATH      a BalanceSim.dll or .exe to run instead of the Release build

How it scores: every deciding sim row (balance_report's `decides`) that is "out low" or "out high" adds how far it sits
outside its band, divided by the band's width (a win rate 10 points under an 85..95 band adds 1.0), so a metric far out
weighs more than one just over the edge. A sim group with too few runs adds 1 per row so a broken candidate never wins.
A tiny pull towards 1.0 (0.02 x the sum of |ln m|) breaks ties for the smaller change. Lower is better; 0 is every
row in band.

How it searches: each pass orders the knobs by the score of the out rows they can move (win rates: enemy HP and strike;
arrival level and replays: XP rewards and XpToNext; gear and gold: gold rewards and shop prices; a shop tier only when
a gear or gold row is out), skips knobs with nothing to move, and tries each one a step up and a step down from the
current best. A step is kept when it lowers the score; a pass with no step kept halves the step. Multipliers stay
within 0.5..2.0. Every candidate is cached by its multipliers, so a point is never simulated twice.

Content is never written: BalanceSim applies the overrides in memory, and this tool only reads content to show what the
chosen multipliers would make each value. Applying a proposal is a design change the owner makes (GG-T3108 runs it;
BALANCE_TARGETS.md 8: the knobs move, never the targets).

Not part of any automated suite and never run by an agent unasked: a full search is hundreds of full-campaign sims.
Stdlib only.
"""
import argparse
import concurrent.futures
import datetime
import json
import math
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import balance_report  # noqa: E402  (tools/balance_report.py, GG-T3092)

CONTENT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content")
SIM_PROJECT = os.path.join(ROOT, "Tests", "BalanceSim", "BalanceSim.csproj")
SIM_DLL = os.path.join(ROOT, "Tests", "BalanceSim", "bin", "Release", "net10.0", "BalanceSim.dll")
DIFFICULTY_CS = os.path.join(ROOT, "Assets", "Convergence", "Core", "Battle", "DifficultyTable.cs")

STORYLINES = ("cdos", "cdos-demo")
PROFILES = ("casual", "steady", "greedy")
TIER_COUNT = 8                      # VendorTiers.Count (Meta/VendorTiers.cs OpensAfter.Length)
SCALAR_KNOBS = ("EnemyHp", "EnemyStrike", "GoldRewards", "XpRewards", "XpToNext", "ShopPrices")
TIER_KNOBS = tuple("ShopTier%d" % t for t in range(1, TIER_COUNT + 1))
KNOBS = SCALAR_KNOBS + TIER_KNOBS
BOUNDS = (0.5, 2.0)
TIE_PULL = 0.02
TOO_FEW_PENALTY = 1.0
XP_LEVELS = 45                      # the campaign ends near 40 (REGIONS.md rule 7); a few past it for greedy

# Which report sections each knob can move (BALANCE_TARGETS.md: 2 arrival level, 3 first-try win rate, 4 Prologue
# chapter win rates, 5 replays to keep level, 6 gear tier affordable, 7 gold is never the wall).
KNOB_SECTIONS = {
    "EnemyHp": {"3", "4", "5"},
    "EnemyStrike": {"3", "4", "5"},
    "XpRewards": {"2", "5"},
    "XpToNext": {"2", "5"},
    "GoldRewards": {"6", "7"},
    "ShopPrices": {"6", "7"},
}
for _t in TIER_KNOBS:
    KNOB_SECTIONS[_t] = {"6", "7"}


# ---------------------------------------------------------------------------------------------------------------------
# Candidates

def unit():
    return {k: 1.0 for k in KNOBS}


def clamp(v):
    return max(BOUNDS[0], min(BOUNDS[1], v))


def key_of(m):
    return tuple(round(m[k], 4) for k in KNOBS)


def to_overrides(m):
    """The BalanceSim --overrides shape (SimOverrides.cs): scalars plus ShopPriceTiers {"tier": m}, 1.0s left out."""
    o = {k: round(m[k], 4) for k in SCALAR_KNOBS if round(m[k], 4) != 1.0}
    tiers = {str(t): round(m["ShopTier%d" % t], 4) for t in range(1, TIER_COUNT + 1)
             if round(m["ShopTier%d" % t], 4) != 1.0}
    if tiers:
        o["ShopPriceTiers"] = tiers
    return o


def from_overrides(o):
    m = unit()
    for k in SCALAR_KNOBS:
        if k in o:
            m[k] = float(o[k])
    for t, v in (o.get("ShopPriceTiers") or {}).items():
        name = "ShopTier%d" % int(t)
        if name in m:
            m[name] = float(v)
    for k in KNOBS:
        if not (m[k] > 0):
            raise ValueError("%s: every multiplier must be positive" % k)
    return m


def describe(m):
    changed = ["%s x%s" % (k, fmt_m(m[k])) for k in KNOBS if round(m[k], 4) != 1.0]
    return ", ".join(changed) if changed else "all 1.0"


def fmt_m(v):
    return ("%.3f" % v).rstrip("0").rstrip(".")


# ---------------------------------------------------------------------------------------------------------------------
# Running BalanceSim and the report

def build_sim():
    r = subprocess.run(["dotnet", "build", SIM_PROJECT, "-c", "Release", "-nologo", "-v", "q"], cwd=ROOT)
    if r.returncode != 0:
        raise SystemExit("balance_fit: dotnet build of Tests/BalanceSim failed (%d)" % r.returncode)


def sim_command(sim):
    return ["dotnet", sim] if sim.lower().endswith(".dll") else [sim]


def run_sim(sim, overrides_path, sessions_dir, log_path, storyline, profile, args):
    cmd = sim_command(sim) + ["--seed", str(args.seed), "--runs", str(args.runs), "--max-cycles", str(args.max_cycles),
                              "--out", sessions_dir, "--profile", profile, "--difficulty", str(args.difficulty),
                              "--storyline", storyline, "--overrides", overrides_path]
    with open(log_path, "w", encoding="utf-8") as log:
        r = subprocess.run(cmd, cwd=ROOT, stdout=log, stderr=subprocess.STDOUT)
    return r.returncode


class Evaluator:
    def __init__(self, args, out_dir):
        self.args = args
        self.out_dir = out_dir
        self.cache = {}
        self.order = []

    def evaluate(self, m, why):
        k = key_of(m)
        if k in self.cache:
            return self.cache[k]
        idx = len(self.order)
        name = "cand-%03d" % idx
        cdir = os.path.join(self.out_dir, "candidates", name)
        sessions = os.path.join(cdir, "sessions")
        os.makedirs(sessions, exist_ok=True)
        overrides_path = os.path.join(cdir, "overrides.json")
        with open(overrides_path, "w", encoding="utf-8") as f:
            json.dump(to_overrides(m), f, indent=1)
        print("balance_fit: %s (%s): %s" % (name, why, describe(m)), flush=True)

        jobs = [(s, p) for s in self.args.storyline for p in self.args.profile]
        failed = []
        with concurrent.futures.ThreadPoolExecutor(max_workers=max(1, self.args.jobs)) as pool:
            futs = {pool.submit(run_sim, self.args.sim, overrides_path, sessions,
                                os.path.join(cdir, "sim-%s-%s.log" % (s, p)), s, p, self.args): (s, p) for s, p in jobs}
            for fut in concurrent.futures.as_completed(futs):
                code = fut.result()
                if code != 0:
                    failed.append("%s/%s exit %d" % (futs[fut] + (code,)))

        report_run = os.path.relpath(os.path.join(cdir, "report"), os.path.join(ROOT, "artifacts", "balance"))
        balance_report.main(["--run", report_run, "--sessions", sessions, "--difficulty", str(self.args.difficulty)])
        with open(os.path.join(ROOT, "artifacts", "balance", report_run, "report.json"), encoding="utf-8") as f:
            report = json.load(f)
        result = score(report, m)
        result.update({"name": name, "why": why, "multipliers": dict(m), "simFailures": failed,
                       "report": os.path.relpath(os.path.join(cdir, "report", "report.md"), ROOT).replace("\\", "/")})
        if failed:
            result["score"] = math.inf
        print("balance_fit: %s score %s (%d out, %d too few)%s" % (
            name, fmt_score(result["score"]), len(result["out"]), result["tooFew"],
            "; sim failed: " + ", ".join(failed) if failed else ""), flush=True)
        self.cache[k] = result
        self.order.append(result)
        return result


# ---------------------------------------------------------------------------------------------------------------------
# Scoring

def distance(row):
    """How far a row sits outside its band, in band widths (at least 0.05 of a unit for a band of one value)."""
    v, band = row.get("value"), row.get("band")
    if not isinstance(v, (int, float)) or not band:
        return 1.0
    lo, hi = band
    if lo is not None and hi is not None:
        width = max(hi - lo, 0.05 * max(abs(lo), abs(hi), 1))
    else:
        ref = lo if lo is not None else hi
        width = max(abs(ref) * 0.25, 1)
    if lo is not None and v < lo:
        return (lo - v) / width
    if hi is not None and v > hi:
        return (v - hi) / width
    return 0.0


def score(report, m):
    out, too_few, total, groups = [], 0, 0.0, []
    for g in report.get("groups", []):
        if g.get("source") != "sim":
            continue
        groups.append({"storyline": g["storyline"], "profile": g["profile"], "runs": g["runs"], "passed": g["passed"]})
        for r in g.get("rows", []):
            if not r.get("decides"):
                continue
            if r["verdict"].startswith("out"):
                d = distance(r)
                total += d
                out.append({"storyline": g["storyline"], "profile": g["profile"], "section": r["section"],
                            "metric": r["metric"], "region": r["region"], "value": r["value"], "band": r["band"],
                            "verdict": r["verdict"], "distance": round(d, 3)})
            elif r["verdict"] == "too few":
                too_few += 1
    total += TOO_FEW_PENALTY * too_few
    if not groups:
        total = math.inf
    pull = TIE_PULL * sum(abs(math.log(m[k])) for k in KNOBS)
    return {"score": total + pull, "outScore": total, "out": out, "tooFew": too_few, "groups": groups}


def fmt_score(s):
    return "inf" if s == math.inf else "%.3f" % s


def pressure(result):
    """Each knob's share of the out rows it can move: the sum of their distances."""
    p = {k: 0.0 for k in KNOBS}
    for r in result["out"]:
        for k in KNOBS:
            if r["section"] in KNOB_SECTIONS[k]:
                p[k] += r["distance"]
    return p


# ---------------------------------------------------------------------------------------------------------------------
# The search

def search(ev, start, args):
    best = ev.evaluate(start, "baseline")
    history = [{"step": "baseline", "candidate": best["name"], "score": best["score"]}]
    step = args.step
    knobs = args.knob or list(KNOBS)
    for p in range(1, args.passes + 1):
        if step < args.min_step or len(ev.order) >= args.max_evals or best["outScore"] == 0:
            break
        press = pressure(best)
        order = sorted((k for k in knobs if press[k] > 0), key=lambda k: -press[k])
        improved = False
        for k in order:
            if len(ev.order) >= args.max_evals:
                break
            cur = best["multipliers"]
            trials = []
            for direction in (1, -1):
                nm = dict(cur)
                nm[k] = clamp(cur[k] * (1 + direction * step))
                if key_of(nm) == key_of(cur) or len(ev.order) >= args.max_evals:
                    continue
                why = "pass %d: %s x%s (step %s)" % (p, k, fmt_m(nm[k]), "+" if direction > 0 else "-")
                trials.append(ev.evaluate(nm, why))
            if not trials:
                continue
            cand = min(trials, key=lambda r: r["score"])
            if cand["score"] < best["score"]:
                history.append({"step": "pass %d: %s %s -> %s" % (p, k, fmt_m(cur[k]), fmt_m(cand["multipliers"][k])),
                                "candidate": cand["name"], "score": cand["score"], "from": best["score"],
                                "fixed": moved(best, cand)})
                best = cand
                improved = True
        if not improved:
            step /= 2
            history.append({"step": "pass %d: no step kept, step halved to %s" % (p, fmt_m(step)),
                            "candidate": best["name"], "score": best["score"]})
    return best, history


def row_key(r):
    return (r["storyline"], r["profile"], r["section"], r["metric"], r["region"])


def moved(before, after):
    """Rows that left the out list (fixed) and rows that joined it (broke) between two candidates."""
    b = {row_key(r): r for r in before["out"]}
    a = {row_key(r): r for r in after["out"]}
    return {"fixed": ["%s/%s %s %s" % (k[0], k[1], k[3], k[4]) for k in b if k not in a],
            "broke": ["%s/%s %s %s" % (k[0], k[1], k[3], k[4]) for k in a if k not in b]}


# ---------------------------------------------------------------------------------------------------------------------
# Content values the multipliers give (read only)

def cs_scale(amount, m, floor=0):
    """DifficultyTable.Scale: round half away from zero, never below floor, unchanged at 1.0."""
    if m == 1.0:
        return amount
    x = amount * m
    return max(floor, int(math.floor(abs(x) + 0.5)) * (1 if x >= 0 else -1))


def difficulty_row(level):
    """The DifficultyTable row for level from DifficultyTable.cs's Row(...) table (EnemyHp, EnemyDamage, reward)."""
    pat = re.compile(r'Row\(\s*(\d+)\s*,\s*"[^"]*"\s*,\s*([\d.]+)f\s*,\s*([\d.]+)f\s*,\s*-?\d+\s*,\s*([\d.]+)f')
    try:
        with open(DIFFICULTY_CS, encoding="utf-8") as f:
            for mt in pat.finditer(f.read()):
                if int(mt.group(1)) == level:
                    hp, dmg, rew = float(mt.group(2)), float(mt.group(3)), float(mt.group(4))
                    return {"EnemyHp": hp, "EnemyDamage": dmg, "RewardGold": rew, "RewardXp": rew}
    except OSError:
        pass
    return None


def xp_to_next(level, scale):
    """Formulas.XpToNext: 50 + level^2 x 10, times the scale, rounded, at least 1."""
    base = 50 + level * level * 10
    return base if scale == 1.0 else max(1, cs_scale(base, scale))


def content_values(m, difficulty):
    out = {}
    row = difficulty_row(difficulty)
    if row:
        out["difficultyRow"] = {
            "level": difficulty,
            "EnemyHp": {"before": row["EnemyHp"], "after": round(row["EnemyHp"] * m["EnemyHp"], 4)},
            "EnemyDamage": {"before": row["EnemyDamage"], "after": round(row["EnemyDamage"] * m["EnemyStrike"], 4)},
            "RewardGold": {"before": row["RewardGold"], "after": round(row["RewardGold"] * m["GoldRewards"], 4)},
            "RewardXp": {"before": row["RewardXp"], "after": round(row["RewardXp"] * m["XpRewards"], 4)},
        }
    out["xpToNext"] = [{"level": lv, "before": xp_to_next(lv, 1.0), "after": xp_to_next(lv, m["XpToNext"])}
                       for lv in range(1, XP_LEVELS + 1)]
    quests = []
    if m["GoldRewards"] != 1.0:
        for q in balance_report.load_json("quests.json"):
            g = q.get("RewardGold") or 0
            if g > 0:
                quests.append({"id": q.get("Id"), "before": g, "after": cs_scale(g, m["GoldRewards"], 1)})
    out["questGold"] = quests
    items = []
    for i in balance_report.load_json("items.json"):
        cost = i.get("BaseCost") or 0
        if cost <= 0:
            continue
        tier = max(1, min(TIER_COUNT, int(i.get("ShopTier") or 0)))
        mult = m["ShopPrices"] * m["ShopTier%d" % tier]
        if round(mult, 4) == 1.0:
            continue
        items.append({"id": i.get("Id"), "tier": tier, "before": cost, "after": cs_scale(cost, mult, 1)})
    out["itemBaseCost"] = items
    return out


# ---------------------------------------------------------------------------------------------------------------------
# Output

def jsonable(o):
    if isinstance(o, float) and math.isinf(o):
        return None
    if isinstance(o, dict):
        return {k: jsonable(v) for k, v in o.items()}
    if isinstance(o, list):
        return [jsonable(v) for v in o]
    return o


def write(out_dir, args, baseline, best, history, evals):
    content = content_values(best["multipliers"], args.difficulty)
    data = {
        "generated": datetime.datetime.utcnow().isoformat() + "Z",
        "tool": "tools/balance_fit.py (GG-T3093)",
        "settings": {"storylines": args.storyline, "profiles": args.profile, "runs": args.runs, "seed": args.seed,
                     "difficulty": args.difficulty, "maxCycles": args.max_cycles, "passes": args.passes,
                     "step": args.step, "minStep": args.min_step, "maxEvals": args.max_evals,
                     "knobs": args.knob or list(KNOBS), "bounds": list(BOUNDS)},
        "baseline": {"candidate": baseline["name"], "multipliers": baseline["multipliers"],
                     "score": baseline["score"], "out": baseline["out"], "tooFew": baseline["tooFew"]},
        "chosen": {"candidate": best["name"], "multipliers": best["multipliers"], "overrides": to_overrides(best["multipliers"]),
                   "score": best["score"], "outScore": best["outScore"], "out": best["out"], "tooFew": best["tooFew"],
                   "groups": best["groups"], "report": best["report"]},
        "content": content,
        "history": history,
        "evaluations": [{"candidate": e["name"], "why": e["why"], "score": e["score"], "out": len(e["out"]),
                         "tooFew": e["tooFew"], "simFailures": e["simFailures"],
                         "overrides": to_overrides(e["multipliers"])} for e in evals],
    }
    with open(os.path.join(out_dir, "proposal.json"), "w", encoding="utf-8") as f:
        json.dump(jsonable(data), f, indent=1)
    with open(os.path.join(out_dir, "overrides.json"), "w", encoding="utf-8") as f:
        json.dump(to_overrides(best["multipliers"]), f, indent=1)

    md = ["# Balance proposal", "",
          "Generated %s by tools/balance_fit.py (GG-T3093): a coordinate search over BalanceSim's override knobs, "
          "scored with tools/balance_report.py against docs/BALANCE_TARGETS.md. Storylines %s, profiles %s, %d seeds "
          "each, difficulty %d, %d candidates simulated. Nothing in content was changed: these are the values the "
          "chosen multipliers would give." % (data["generated"], ", ".join(args.storyline), ", ".join(args.profile),
                                               args.runs, args.difficulty, len(evals)), "",
          "Score: the sum, over every deciding sim row out of band, of how far it is out in band widths (plus 1 per "
          "too-few row and a small pull towards 1.0). 0 is every row in band.", "",
          "## Result", "",
          "| | Score | Rows out | Too few |", "|---|---|---|---|",
          "| Baseline (%s) | %s | %d | %d |" % (describe(baseline["multipliers"]), fmt_score(baseline["score"]),
                                              len(baseline["out"]), baseline["tooFew"]),
          "| Chosen | %s | %d | %d |" % (fmt_score(best["score"]), len(best["out"]), best["tooFew"]), "",
          "## Chosen multipliers", "",
          "| Knob | Multiplier | What it scales |", "|---|---|---|"]
    what = {"EnemyHp": "enemy MaxHP and plates at spawn (difficulty row EnemyHp)",
            "EnemyStrike": "an enemy's blow on a hero (difficulty row EnemyDamage)",
            "GoldRewards": "kill coins (difficulty row RewardGold) and every quest's RewardGold",
            "XpRewards": "kill XP (difficulty row RewardXp)",
            "XpToNext": "Formulas.XpToNext, the XP from each level to the next",
            "ShopPrices": "every item's BaseCost (buy, sell and Bargain prices follow it)"}
    for t in range(1, TIER_COUNT + 1):
        what["ShopTier%d" % t] = "BaseCost of vendor tier %d items, on top of ShopPrices" % t
    for k in KNOBS:
        md.append("| %s | %s | %s |" % (k, fmt_m(best["multipliers"][k]), what[k]))
    md += ["", "BalanceSim overrides file for this point: `overrides.json` beside this file.", "", "## Why: the steps kept", ""]
    kept = [h for h in history if "fixed" in h]
    if not kept:
        md.append("No step lowered the score: the baseline is the proposal.")
    for h in kept:
        fx = h["fixed"]
        md.append("- **%s** (%s): score %s -> %s.%s%s" % (
            h["step"], h["candidate"], fmt_score(h["from"]), fmt_score(h["score"]),
            " Brought in: " + "; ".join(fx["fixed"]) + "." if fx["fixed"] else "",
            " Pushed out: " + "; ".join(fx["broke"]) + "." if fx["broke"] else ""))
    for h in history:
        if "fixed" not in h and h["step"] != "baseline":
            md.append("- %s." % h["step"])
    md += ["", "## Content values", ""]
    row = content.get("difficultyRow")
    if row:
        md += ["Difficulty %d row:" % row["level"], "", "| Column | Now | Proposed |", "|---|---|---|"]
        for col in ("EnemyHp", "EnemyDamage", "RewardGold", "RewardXp"):
            md.append("| %s | %s | %s |" % (col, fmt_m(row[col]["before"]), fmt_m(row[col]["after"])))
        md.append("")
    if best["multipliers"]["XpToNext"] != 1.0:
        md += ["XpToNext (selected levels):", "", "| Level | Now | Proposed |", "|---|---|---|"]
        for e in content["xpToNext"]:
            if e["level"] in (1, 5, 10, 15, 20, 25, 30, 35, 40):
                md.append("| %d | %d | %d |" % (e["level"], e["before"], e["after"]))
        md.append("")
    if content["questGold"]:
        md.append("Quest gold: %d quests change (every value in proposal.json, `content.questGold`)." % len(content["questGold"]))
        md.append("")
    if content["itemBaseCost"]:
        by_tier = {}
        for e in content["itemBaseCost"]:
            by_tier.setdefault(e["tier"], []).append(e)
        md += ["Item BaseCost: %d items change (every value in proposal.json, `content.itemBaseCost`):" %
               len(content["itemBaseCost"]), "", "| Tier | Items | Example |", "|---|---|---|"]
        for t in sorted(by_tier):
            ex = by_tier[t][0]
            md.append("| %d | %d | %s %d -> %d |" % (t, len(by_tier[t]), ex["id"], ex["before"], ex["after"]))
        md.append("")
    md += ["## Still out of band", ""]
    if not best["out"]:
        md.append("Nothing: every deciding sim row is in band.")
    else:
        md += ["These rows no knob could bring in within the search; they need a content or design look (BALANCE_TARGETS.md: "
               "when a target and the feel of a fight disagree, the fight wins).", "",
               "| Storyline | Profile | Sec | Metric | Region | Value | Band | Verdict |", "|---|---|---|---|---|---|---|---|"]
        for r in sorted(best["out"], key=lambda r: -r["distance"]):
            md.append("| %s | %s | %s | %s | %s | %s | %s | %s |" % (
                r["storyline"], r["profile"], r["section"], r["metric"], r["region"],
                balance_report.fmt(r["value"]), balance_report.fmt_band(r["band"]), r["verdict"]))
    md += ["", "Full report for the chosen point: `%s`." % best["report"], ""]
    with open(os.path.join(out_dir, "proposal.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md) + "\n")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--storyline", action="append", choices=STORYLINES)
    ap.add_argument("--profile", action="append", choices=PROFILES)
    ap.add_argument("--runs", type=int, default=balance_report.MIN_SIM_RUNS)
    ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--difficulty", type=int, default=10)
    ap.add_argument("--max-cycles", type=int, default=2000)
    ap.add_argument("--passes", type=int, default=3)
    ap.add_argument("--step", type=float, default=0.15)
    ap.add_argument("--min-step", type=float, default=0.03)
    ap.add_argument("--max-evals", type=int, default=60)
    ap.add_argument("--jobs", type=int, default=3)
    ap.add_argument("--knob", action="append", choices=KNOBS)
    ap.add_argument("--start")
    ap.add_argument("--run", default="fit-" + datetime.datetime.utcnow().strftime("%Y%m%d-%H%M%S"))
    ap.add_argument("--no-build", action="store_true")
    ap.add_argument("--sim")
    args = ap.parse_args(argv)
    args.storyline = args.storyline or list(STORYLINES)
    args.profile = args.profile or list(PROFILES)
    if not (0 < args.step < 1):
        ap.error("--step must be between 0 and 1")

    start = unit()
    if args.start:
        with open(args.start, encoding="utf-8-sig") as f:
            start = from_overrides(json.load(f))
    if not args.sim:
        if not args.no_build:
            build_sim()
        args.sim = SIM_DLL
    if not os.path.exists(args.sim):
        ap.error("no BalanceSim at %s (build Tests/BalanceSim or pass --sim)" % args.sim)

    out_dir = os.path.join(ROOT, "artifacts", "balance", args.run)
    os.makedirs(out_dir, exist_ok=True)
    ev = Evaluator(args, out_dir)
    best, history = search(ev, start, args)
    baseline = ev.order[0]
    write(out_dir, args, baseline, best, history, ev.order)
    print("balance_fit: %d candidates, score %s -> %s; proposal in %s" % (
        len(ev.order), fmt_score(baseline["score"]), fmt_score(best["score"]), out_dir))
    return 0 if best["outScore"] == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
