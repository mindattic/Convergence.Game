"""GG-T3092: the balance report. Reads BalanceSim runs and player Telemetry sessions, computes every
docs/BALANCE_TARGETS.md metric per profile and per region (and per Prologue chapter), and writes
artifacts/balance/<run>/report.md and report.json, marking each row in, out (low or high), too few or no data.

    python tools/balance_report.py [--run NAME] [--sessions PATH ...] [--difficulty 10] [--include-ng]

    --run NAME        output folder under artifacts/balance/ (default: the UTC date and time)
    --sessions PATH   a session .ndjson file or a folder searched for them, repeatable. Default: the MindAttic.Telemetry
                      roots the game writes to (R:\\Telemetry\\Convergence and Documents\\MindAttic\\Telemetry\\Convergence).
                      Point it at BalanceSim's output folder for sim runs.
    --difficulty N    only sessions whose `difficulty` tag is N (default 10, the level every target is set at; 5 is
                      BALANCE_TARGETS.md's spot check)
    --include-ng      keep New Game+ events (`ng` > 0); first-run targets leave them out by default

Stdlib only. The events and tags it reads are docs/BALANCE_DATA.md (balanceSchema 1); the bands are
docs/BALANCE_TARGETS.md, copied into TARGETS below with the section each comes from. A band change is a design change:
amend BALANCE_TARGETS.md first, then the number here. The stage list per region is read from docs/REGIONS.md's table,
the armor ladder from armorsets.json and prices from items.json and recipes.json, so content moves without an edit here.

How rows are grouped: one group per (product, storyline, source, profile, overrides). Sim runs (`source=sim`) decide
every verdict but minutes; player sessions decide minutes; bot sessions are reported and never decide (their rows are
marked `decides: false`). A sim group needs at least 20 runs (seeds) and a win-rate row at least 100 battles, or the row
is "too few". A metric whose inputs the event schema does not carry yet is "no data", with what is missing.

Not part of any automated suite: a manual tool for the balance loop (GG-T3086..GG-T3093). tools/balance_fit.py
(GG-T3093) reads report.json.
"""
import argparse
import datetime
import glob
import json
import os
import re
import statistics
import sys
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONTENT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content")
REGIONS_MD = os.path.join(ROOT, "docs", "REGIONS.md")
SCHEMA = 1

# ---------------------------------------------------------------------------------------------------------------------
# Targets (docs/BALANCE_TARGETS.md). Bands are (low, high), inclusive; None is open on that side.

MIN_SIM_RUNS = 20        # section 1: at least 20 seeds per profile
MIN_WINRATE_BATTLES = 100  # section 1: a win rate needs at least 100 battles

# Section 3: first-try win rate per stage band, percent (steady). Casual may sit 10 under, greedy 10 over.
WINRATE_BANDS = {
    "opening": (85, 95),
    "middle": (75, 90),
    "boss": (60, 80),
    "guardian": (50, 70),
    "final": (45, 65),
}
WINRATE_SLACK = 10
RETRY_MIN = 0.90          # section 3 retry check
RETRY_TRIES = 2           # "won within two more tries"

# Mid-region bosses REGIONS.md names (region by region, "mid-region").
MID_BOSSES = {"bloom-03", "lanternroad-03", "swamp-03", "desert-03", "cave-03", "still-03",
              "cityruins-03", "cityruins-05"}
FINAL_STAGE = "cathedral-03"
TUTORIAL_NO_WIPE = 2      # region 1 stages 1 and 2: no wipe for any profile

# Section 4: minutes (player sessions).
BATTLE_MIN = (2, 5)
REGION_MIN = (60, 90)
REGION1_MIN = (60, 100)
CAMPAIGN_HOURS = (8, 12)
REGION_SPREAD_MAX = 1.5

# Section 4, Prologue chapters: (minutes band, first-try win rate band in percent).
PROLOGUE = {
    "ch1-moors": ((3, 5), (90, 100)),
    "ch2-reddenwood": ((3, 5), (90, 100)),
    "ch3-lanternroad": ((4, 6), (70, 85)),
    "ch4-arkgrave": ((3, 5), (75, 90)),
    "ch5-emberreach": ((4, 6), (55, 75)),
    "ch6-halcyon": ((3, 5), (90, 100)),
}
PROLOGUE_TOTAL = (22, 28)

# Section 5: replays (for level).
REPLAYS_REGION = {"steady": (0, 1), "casual": (0, 1), "greedy": (0, 0)}
REPLAYS_BEFORE_GUARDIAN = (0, 1)
REPLAYS_CAMPAIGN = (0, 8)

# Section 6: gear tier.
TIER_FIRST_PIECE = 3
TIER_FULL_SET = 8
TIER_GOLD_STAGES = 2
GEAR_CASUAL_SLACK = 2

# Section 7: gold.
GOLD_SKIP_SHARE_MAX = 10      # percent of skips that are gold-blocked
GUARDIAN_BANK = (0.5, 3.0)    # x the region's newest set piece
REPLAY_GOLD_MAX = 15          # percent of a region's gold earned
POTION_ID = "healing_potion_basic"

WIDER = ("casual", "greedy")


# ---------------------------------------------------------------------------------------------------------------------
# Content

def load_json(name):
    with open(os.path.join(CONTENT, name), encoding="utf-8-sig") as f:
        return json.load(f)


def load_regions():
    """REGIONS.md's table: [{index, theme, start, stages[10], areas{theme ids}}], in campaign order."""
    regions = []
    with open(REGIONS_MD, encoding="utf-8") as f:
        for line in f:
            m = re.match(r"^\|\s*(\d+)\s*\|", line)
            if not m:
                continue
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if len(cells) < 6:
                continue
            theme = re.search(r"`([a-z0-9]+)`", cells[2])
            if not theme:
                continue
            stages, prefix = [], None
            for tok in cells[5].replace("*", "").split(","):
                tok = tok.strip()
                if "-" in tok:
                    prefix, num = tok.rsplit("-", 1)
                else:
                    num = tok
                if prefix and num.isdigit():
                    stages.append("%s-%s" % (prefix, num))
            idx = int(m.group(1))
            areas = {theme.group(1)} | set(re.findall(r"`([a-z0-9]+)`", cells[4]))
            areas |= {s.rsplit("-", 1)[0] for s in stages}
            regions.append({"index": idx, "theme": theme.group(1), "start": 5 * (idx - 1) + 1,
                            "stages": stages, "areas": areas})
    if len(regions) != 8 or any(len(r["stages"]) != 10 for r in regions):
        sys.exit("balance_report: could not read 8 regions of 10 stages from docs/REGIONS.md's table")
    return regions


class Content:
    def __init__(self):
        self.regions = load_regions()
        self.stage_region, self.stage_pos, self.area_region = {}, {}, {}
        for r in self.regions:
            for i, s in enumerate(r["stages"]):
                self.stage_region[s] = r["index"]
                self.stage_pos[s] = i + 1
            for a in r["areas"]:
                self.area_region[a] = r["index"]
        items = load_json("items.json")
        self.cost = {it["Id"]: it.get("BaseCost") or 0 for it in items}
        recipe_gold = {}
        for rc in load_json("recipes.json"):
            res = rc.get("Result")
            if res:
                g = rc.get("Gold") or 0
                recipe_gold[res] = min(g, recipe_gold.get(res, g))
        self.sets = sorted(load_json("armorsets.json"), key=lambda s: s["Level"])
        self.piece_set = {p: s["Id"] for s in self.sets for p in s["Pieces"]}
        # Gold price of a piece: the cheaper of the Merchant price and the forge's gold part (BALANCE_TARGETS.md 6).
        self.piece_gold = {}
        for s in self.sets:
            for p in s["Pieces"]:
                opts = [c for c in (self.cost.get(p), recipe_gold.get(p)) if c is not None]
                self.piece_gold[p] = min(opts) if opts else 0
        self.potion = self.cost.get(POTION_ID, 25)

    def region_of(self, ev):
        st = ev.get("stage")
        if st in self.stage_region:
            return self.stage_region[st]
        return self.area_region.get(ev.get("region"))

    def band(self, stage):
        if stage == FINAL_STAGE:
            return "final"
        pos = self.stage_pos.get(stage)
        if pos is None:
            return None
        if pos == 10:
            return "guardian"
        if stage in MID_BOSSES:
            return "boss"
        return "opening" if pos <= 4 else "middle"

    def newest_set(self, level):
        best = None
        for s in self.sets:
            if s["Level"] <= level:
                best = s
        return best

    def set_first_gold(self, s):
        return min(self.piece_gold[p] for p in s["Pieces"])

    def set_mean_gold(self, s):
        return statistics.mean(self.piece_gold[p] for p in s["Pieces"])


# ---------------------------------------------------------------------------------------------------------------------
# Sessions

def default_roots():
    roots = [r"R:\Telemetry\Convergence"]
    home = os.path.expanduser("~")
    roots.append(os.path.join(home, "Documents", "MindAttic", "Telemetry", "Convergence"))
    return [r for r in roots if os.path.isdir(r)]


def find_files(paths):
    out = []
    for p in paths:
        if os.path.isfile(p):
            out.append(p)
        elif os.path.isdir(p):
            out.extend(glob.glob(os.path.join(p, "**", "*.ndjson"), recursive=True))
    return sorted(set(out))


def read_session(path):
    """(tags, session id, [events]) where each event is the flattened row: _name, _seq, _atUtc plus its payload."""
    tags, sid, events = {}, os.path.splitext(os.path.basename(path))[0], []
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                env = json.loads(line)
            except ValueError:
                continue  # a session cut off mid-line
            kind = env.get("kind")
            if kind == "SessionStart":
                p = env.get("payload") or {}
                tags = p.get("tags") or {}
                sid = p.get("sessionId") or sid
            elif kind == "Event":
                row = dict(env.get("payload") or {})
                row["_name"], row["_seq"], row["_atUtc"] = env.get("name"), env.get("seq"), env.get("atUtc")
                events.append(row)
    return tags, sid, events


def load_runs(files, difficulty, include_ng):
    """Joins sessions into runs by the `run` tag and orders each run's events by `n` (BALANCE_DATA.md 1).
    Returns ({group key: [run]}, skipped counts)."""
    runs = {}
    skipped = defaultdict(int)
    for path in files:
        tags, sid, events = read_session(path)
        if not tags.get("source"):
            skipped["no source tag"] += 1
            continue
        schema = tags.get("balanceSchema")
        if schema is None:
            skipped["not a balance session (no balanceSchema tag)"] += 1
            continue
        if int(schema) != SCHEMA:
            skipped["balanceSchema %s (reads %d)" % (schema, SCHEMA)] += 1
            continue
        if tags.get("monetized") in (True, "true", "True"):
            skipped["monetized"] += 1
            continue
        if difficulty is not None and str(tags.get("difficulty")) != str(difficulty):
            skipped["difficulty %s" % tags.get("difficulty")] += 1
            continue
        key = tags.get("run") or sid
        run = runs.setdefault(key, {"id": key, "tags": dict(tags), "events": [], "sessions": 0})
        run["sessions"] += 1
        for t in ("profile", "overrides", "storyline", "product"):
            if tags.get(t) and not run["tags"].get(t):
                run["tags"][t] = tags[t]
        run["events"].extend(events)
    groups = defaultdict(list)
    for run in runs.values():
        evs = [e for e in run["events"] if isinstance(e.get("n"), (int, float))]
        if not include_ng:
            evs = [e for e in evs if not e.get("ng")]
        evs.sort(key=lambda e: e["n"])
        run["events"] = evs
        if not evs:
            skipped["run with no balance events"] += 1
            continue
        t = run["tags"]
        groups[(t.get("product") or "?", t.get("storyline") or "?", t.get("source"),
                t.get("profile") or ("player" if t.get("source") == "player" else "bot" if t.get("source") == "bot" else "?"),
                t.get("overrides") or "")].append(run)
    return groups, dict(skipped)


# ---------------------------------------------------------------------------------------------------------------------
# Verdicts

def judge(value, band, enough=True, applies=True):
    if not applies:
        return "no data"
    if value is None:
        return "no data"
    if not enough:
        return "too few"
    lo, hi = band
    if lo is not None and value < lo:
        return "out low"
    if hi is not None and value > hi:
        return "out high"
    return "in"


def party_level(levels):
    levels = [l for l in (levels or []) if isinstance(l, (int, float))]
    return int(round(statistics.mean(levels))) if levels else None


def med(values):
    values = [v for v in values if v is not None]
    return statistics.median(values) if values else None


def r1(v):
    return None if v is None else round(v, 1)


class Report:
    def __init__(self, content, key, runs):
        self.c = content
        self.product, self.storyline, self.source, self.profile, self.overrides = key
        self.runs = runs
        self.rows = []
        self.wide = self.profile in WIDER
        self.decides = self.source in ("sim", "player")
        self.enough_runs = self.source != "sim" or len(runs) >= MIN_SIM_RUNS

    def add(self, section, metric, region, value, band, verdict, n, note=""):
        self.rows.append({"section": section, "metric": metric, "region": region,
                          "value": value, "band": list(band) if band else None, "verdict": verdict,
                          "n": n, "decides": self.decides and (section != "4" or self.source == "player")
                          and (section == "4" or self.source == "sim"),
                          "note": note})

    def reg_name(self, idx):
        return "all" if idx is None else "%d %s" % (idx, self.c.regions[idx - 1]["theme"])

    # -- per-run walks ------------------------------------------------------------------------------------------------

    def results(self, run, kind="campaign"):
        return [e for e in run["events"] if e["_name"] == "stage.result" and (kind is None or e.get("kind") == kind)]

    def replays(self, run):
        """stage.result rows that are replays: a battle on a stage already won, or a road space fought again after its
        first clear (BALANCE_TARGETS.md 1). `forLevel` False on a replay the profile chose for loot (GG-T3090's tag; a
        missing tag counts as for level)."""
        won, out = set(), []
        for e in self.results(run, None):
            if e.get("kind") not in ("campaign", "road"):
                continue
            st = e.get("stage")
            replay = st in won if e.get("kind") == "campaign" else (st in won and not e.get("firstClear"))
            if replay:
                out.append(e)
            if e.get("outcome") == "win":
                won.add(st)
        return out

    # -- section 2 ----------------------------------------------------------------------------------------------------

    def arrival(self):
        for r in self.c.regions:
            idx, start = r["index"], r["start"]
            if idx > 1:
                band = (start - 2, start + 1) if self.profile == "casual" else \
                    (start - 1, start + 2) if self.profile == "greedy" else (start - 1, start + 1)
                vals = []
                for run in self.runs:
                    first = next((e for e in self.results(run) if e.get("stage") == r["stages"][0]), None)
                    if first:
                        vals.append(party_level(first.get("partyLevels")))
                v = med(vals)
                self.add("2", "arrival party level (stage 1 first result)", self.reg_name(idx), v, band,
                         judge(v, band, self.enough_runs), len(vals))
            end = start + 4
            band = (end - 2, end + 1) if self.profile == "casual" else \
                (end - 1, end + 2) if self.profile == "greedy" else (end - 1, end + 1)
            vals = []
            for run in self.runs:
                win = next((e for e in self.results(run)
                            if e.get("stage") == r["stages"][9] and e.get("outcome") == "win"), None)
                if win:
                    vals.append(party_level(win.get("partyLevels")))
            v = med(vals)
            self.add("2", "party level at the Guardian win", self.reg_name(idx), v, band,
                     judge(v, band, self.enough_runs), len(vals), "levels at the start of the winning battle")
        band = (36, None) if self.profile == "casual" else (None, 43) if self.profile == "greedy" else (38, 42)
        vals = []
        for run in self.runs:
            win = next((e for e in self.results(run) if e.get("stage") == FINAL_STAGE and e.get("outcome") == "win"), None)
            if not win:
                continue
            after = [e.get("partyLevel") for e in run["events"] if e["_name"] == "level.up" and e["n"] > win["n"]]
            vals.append(r1(after[-1]) if after else party_level(win.get("partyLevels")))
        v = med(vals)
        self.add("2", "final party level (after %s)" % FINAL_STAGE, "all", v, band, judge(v, band, self.enough_runs),
                 len(vals))

    # -- section 3 ----------------------------------------------------------------------------------------------------

    def winrate_band(self, band):
        lo, hi = WINRATE_BANDS[band]
        if self.profile == "casual":
            return (lo - WINRATE_SLACK, hi)
        if self.profile == "greedy":
            return (lo, min(100, hi + WINRATE_SLACK))
        return (lo, hi)

    def winrates(self):
        firsts = []  # (region, band, won)
        for run in self.runs:
            for e in self.results(run):
                if e.get("attempt") == 1 and self.c.band(e.get("stage")):
                    firsts.append((self.c.stage_region.get(e["stage"]), self.c.band(e["stage"]),
                                   e.get("outcome") == "win"))
        for band in WINRATE_BANDS:
            target = self.winrate_band(band)
            for idx in [None] + [r["index"] for r in self.c.regions]:
                rows = [w for (ri, b, w) in firsts if b == band and (idx is None or ri == idx)]
                if band == "final" and idx not in (None, 8):
                    continue
                if not rows and idx is not None:
                    continue
                v = r1(100.0 * sum(rows) / len(rows)) if rows else None
                self.add("3", "first-try win rate, %s" % band, self.reg_name(idx), v, target,
                         judge(v, target, self.enough_runs and len(rows) >= MIN_WINRATE_BATTLES), len(rows))
        # Region 1's stages 1 and 2: no wipe, every profile.
        tut = self.c.regions[0]["stages"][:TUTORIAL_NO_WIPE]
        wipes, total = 0, 0
        for run in self.runs:
            for e in self.results(run):
                if e.get("stage") in tut:
                    total += 1
                    wipes += e.get("outcome") == "wipe"
        self.add("3", "wipes on %s" % ", ".join(tut), self.reg_name(1), wipes if total else None, (0, 0),
                 judge(wipes if total else None, (0, 0), self.enough_runs), total)
        # Retry check: first-try losses on Guardians and bosses won within two more tries, no other replay between.
        for idx in [None] + [r["index"] for r in self.c.regions]:
            losses, recovered = 0, 0
            for run in self.runs:
                res = self.results(run)
                replays = {id(e) for e in self.replays(run)}
                for i, e in enumerate(res):
                    st = e.get("stage")
                    if self.c.band(st) not in ("guardian", "boss", "final") or e.get("attempt") != 1 \
                            or e.get("outcome") == "win":
                        continue
                    if idx is not None and self.c.stage_region.get(st) != idx:
                        continue
                    losses += 1
                    for f in res[i + 1:]:
                        if f.get("stage") == st:
                            if f.get("attempt", 99) > 1 + RETRY_TRIES:
                                break
                            if f.get("outcome") == "win":
                                recovered += 1
                                break
                        elif id(f) in replays:
                            break
            if losses or idx is None:
                v = r1(100.0 * recovered / losses) if losses else None
                self.add("3", "boss/Guardian losses won within %d more tries" % RETRY_TRIES, self.reg_name(idx), v,
                         (RETRY_MIN * 100, None), judge(v, (RETRY_MIN * 100, None), self.enough_runs), losses)

    # -- section 4 ----------------------------------------------------------------------------------------------------

    def minutes(self):
        if self.storyline == "cdos-demo":
            return self.prologue()
        player = self.source == "player"
        note = "" if player else "minutes are decided by player sessions only"
        secs = [e.get("seconds") for run in self.runs for e in self.results(run) if e.get("seconds") is not None]
        v = r1(med(secs) / 60.0) if secs else None
        self.add("4", "one stage battle, median minutes", "all", v, BATTLE_MIN, judge(v, BATTLE_MIN, player), len(secs),
                 note)
        per_region = {}
        for r in self.c.regions:
            vals = []
            for run in self.runs:
                evs = run["events"]
                first = next((e for e in evs if self.c.region_of(e) == r["index"]), None)
                win = next((e for e in self.results(run)
                            if e.get("stage") == r["stages"][9] and e.get("outcome") == "win"), None)
                if first and win and first.get("playSeconds") is not None and win.get("playSeconds") is not None:
                    vals.append((win["playSeconds"] - first["playSeconds"]) / 60.0)
            v = r1(med(vals))
            per_region[r["index"]] = v
            band = REGION1_MIN if r["index"] == 1 else REGION_MIN
            self.add("4", "region minutes, stage 1 to the Guardian win (median)", self.reg_name(r["index"]), v, band,
                     judge(v, band, player), len(vals), note)
        vals = []
        for run in self.runs:
            evs = run["events"]
            win = next((e for e in self.results(run) if e.get("stage") == FINAL_STAGE and e.get("outcome") == "win"),
                       None)
            if win and self.c.region_of(evs[0]) == 1 and win.get("playSeconds") is not None:
                vals.append((win["playSeconds"] - (evs[0].get("playSeconds") or 0)) / 3600.0)
        v = r1(med(vals))
        self.add("4", "whole campaign hours (median)", "all", v, CAMPAIGN_HOURS, judge(v, CAMPAIGN_HOURS, player),
                 len(vals), note)
        known = [v for v in per_region.values() if v is not None]
        mid = med(known)
        for idx, v in per_region.items():
            if v is None or not mid:
                continue
            ratio = round(v / mid, 2)
            self.add("4", "region minutes / median region", self.reg_name(idx), ratio, (None, REGION_SPREAD_MAX),
                     judge(ratio, (None, REGION_SPREAD_MAX), player), 1, note)

    def prologue(self):
        player = self.source == "player"
        note = "" if player else "minutes are decided by player sessions only"
        totals = []
        for ch, (mins, rate) in PROLOGUE.items():
            vals, firsts = [], []
            for run in self.runs:
                evs = [e for e in run["events"] if e.get("chapter") == ch]
                if not evs:
                    continue
                for e in evs:
                    if e["_name"] == "stage.result" and e.get("attempt") == 1:
                        firsts.append(e.get("outcome") == "win")
                win = next((e for e in evs if e["_name"] == "stage.result" and e.get("outcome") == "win"), None)
                if win and win.get("playSeconds") is not None and evs[0].get("playSeconds") is not None:
                    vals.append((win["playSeconds"] - evs[0]["playSeconds"]) / 60.0)
            v = r1(med(vals))
            self.add("4", "Prologue chapter minutes (median)", ch, v, mins, judge(v, mins, player), len(vals), note)
            if self.wide:
                rate = (rate[0] - WINRATE_SLACK, rate[1]) if self.profile == "casual" \
                    else (rate[0], min(100, rate[1] + WINRATE_SLACK))
            w = r1(100.0 * sum(firsts) / len(firsts)) if firsts else None
            self.add("3", "Prologue first-try win rate", ch, w, rate,
                     judge(w, rate, self.enough_runs and len(firsts) >= MIN_WINRATE_BATTLES), len(firsts))
        for run in self.runs:
            ps = [e.get("playSeconds") for e in run["events"] if e.get("playSeconds") is not None]
            done = any(e.get("chapter") == "ch6-halcyon" and e["_name"] == "stage.result" and e.get("outcome") == "win"
                       for e in run["events"])
            if ps and done:
                totals.append((max(ps) - min(ps)) / 60.0)
        v = r1(med(totals))
        self.add("4", "Prologue total minutes (median)", "all", v, PROLOGUE_TOTAL, judge(v, PROLOGUE_TOTAL, player),
                 len(totals), note + ("; " if note else "") + "first to last event: card time after the last event "
                                                             "is not in the data")

    # -- section 5 ----------------------------------------------------------------------------------------------------

    def replay_counts(self):
        band = REPLAYS_REGION.get(self.profile, REPLAYS_REGION["steady"])
        tagged = False
        per_region = defaultdict(list)
        before_guardian = defaultdict(list)
        campaign = []
        for run in self.runs:
            reps = self.replays(run)
            tagged = tagged or any("forLevel" in e for e in reps)
            level_reps = [e for e in reps if e.get("forLevel", True)]
            for r in self.c.regions:
                mine = [e for e in level_reps if self.c.region_of(e) == r["index"]]
                per_region[r["index"]].append(len(mine))
                gwin = next((e for e in self.results(run)
                             if e.get("stage") == r["stages"][9] and e.get("outcome") == "win"), None)
                if gwin:
                    before_guardian[r["index"]].append(len([e for e in mine if e["n"] < gwin["n"]]))
            campaign.append(len(level_reps))
        note = "" if tagged else "no forLevel tag in the data: every replay counted as for level"
        for r in self.c.regions:
            v = r1(med(per_region[r["index"]]))
            self.add("5", "replays for level per region (median)", self.reg_name(r["index"]), v, band,
                     judge(v, band, self.enough_runs), len(per_region[r["index"]]), note)
            v = r1(med(before_guardian[r["index"]]))
            self.add("5", "replays before the Guardian win (median)", self.reg_name(r["index"]), v,
                     REPLAYS_BEFORE_GUARDIAN, judge(v, REPLAYS_BEFORE_GUARDIAN, self.enough_runs),
                     len(before_guardian[r["index"]]), note)
        v = r1(med(campaign))
        self.add("5", "replays for level, whole campaign (median)", "all", v, REPLAYS_CAMPAIGN,
                 judge(v, REPLAYS_CAMPAIGN, self.enough_runs and self.profile in ("steady", "player")), len(campaign),
                 note + ("; " if note else "") + "target is set for steady only")

    # -- section 6 ----------------------------------------------------------------------------------------------------

    def gear(self):
        slack = GEAR_CASUAL_SLACK if self.profile == "casual" else 0
        per_set = defaultdict(lambda: {"first": [], "full": [], "gold": []})
        for run in self.runs:
            level, stages_won = None, 0
            opened = {}            # set id -> stages_won when it opened
            have = defaultdict(set)
            first_at, full_at, gold_ok = {}, {}, {}
            for e in run["events"]:
                if e["_name"] == "level.up" and e.get("partyLevel") is not None:
                    level = e["partyLevel"]
                elif e["_name"] == "stage.result" and e.get("kind") == "campaign":
                    if e.get("partyLevels"):
                        level = statistics.mean(e["partyLevels"])
                    if e.get("outcome") == "win" and e.get("firstClear", True):
                        stages_won += 1
                if level is not None:
                    for s in self.c.sets:
                        if s["Level"] <= round(level) and s["Id"] not in opened:
                            opened[s["Id"]] = stages_won
                got = []
                if e["_name"] == "shop.purchase":
                    got = [ln.get("item") for ln in e.get("lines") or []]
                elif e["_name"] == "craft":
                    got = [e.get("result")]
                for item in got:
                    sid = self.c.piece_set.get(item)
                    if sid:
                        have[sid].add(item)
                        first_at.setdefault(sid, stages_won)
                        if len(have[sid]) >= 5:
                            full_at.setdefault(sid, stages_won)
                for sid, at in opened.items():
                    if sid in gold_ok or stages_won - at > TIER_GOLD_STAGES or e.get("gold") is None:
                        continue
                    s = next(x for x in self.c.sets if x["Id"] == sid)
                    if e["gold"] >= self.c.set_first_gold(s):
                        gold_ok[sid] = True
            for sid, at in opened.items():
                if at == 0 and sid in ("wayfarer",):
                    continue  # the starting set is worn, not bought
                per_set[sid]["first"].append(first_at[sid] - at if sid in first_at else None)
                per_set[sid]["full"].append(full_at[sid] - at if sid in full_at else None)
                per_set[sid]["gold"].append(1 if gold_ok.get(sid) else 0)
        for s in self.c.sets:
            d = per_set.get(s["Id"])
            if not d:
                continue
            tier = "%s (L%d)" % (s["Id"], s["Level"])
            for key, metric, limit in (("first", "stages from tier opening to the first piece (median)",
                                        TIER_FIRST_PIECE),
                                       ("full", "stages from tier opening to a full set (median)", TIER_FULL_SET)):
                got = [v for v in d[key] if v is not None]
                v = r1(med(got)) if len(got) * 2 >= len(d[key]) else None
                note = "" if v is not None else "most runs never got it"
                band = (None, limit + slack)
                verdict = judge(v, band, self.enough_runs) if v is not None else \
                    ("too few" if not self.enough_runs else "out high")
                self.add("6", metric, tier, v, band, verdict, len(d[key]),
                         note + ("; " if note else "") + "armor ladder only; tier opens on party level (recipe gate "
                                                         "not in the data)")
            v = r1(100.0 * sum(d["gold"]) / len(d["gold"]))
            self.add("6", "runs whose bank held the first piece's gold within %d stages, %%" % TIER_GOLD_STAGES, tier,
                     v, (100, None), judge(v, (100, None), self.enough_runs), len(d["gold"]))
        self.add("6", "weapon no more than one tier behind armor at every Guardian", "all", None, None, "no data", 0,
                 "equipped gear is not in the balance events (BALANCE_DATA.md has no loadout field)")

    # -- section 7 ----------------------------------------------------------------------------------------------------

    def gold(self):
        skips = [e for run in self.runs for e in run["events"] if e["_name"] == "skip"]
        if skips:
            blocked = sum(1 for e in skips if e.get("reason") == "gold")
            v = r1(100.0 * blocked / len(skips))
            self.add("7", "gold-blocked share of skipped buys, %", "all", v, (None, GOLD_SKIP_SHARE_MAX),
                     judge(v, (None, GOLD_SKIP_SHARE_MAX), self.enough_runs), len(skips))
        else:
            self.add("7", "gold-blocked share of skipped buys, %", "all", None, (None, GOLD_SKIP_SHARE_MAX), "no data",
                     0, "no `skip` event in BALANCE_DATA.md: the sim's wanted-but-skipped buys are not recorded yet")
        # Stage start and after a wipe: the bank covers one potion per hero. Repair cost is not in the events, so this
        # is a floor: failing it is a real fail, passing it does not prove repairs were covered.
        short, total, wshort, wtotal = 0, 0, 0, 0
        for run in self.runs:
            prev_gold = None
            after_wipe = False
            for e in run["events"]:
                if e["_name"] == "stage.result" and e.get("kind") == "campaign" and prev_gold is not None:
                    need = self.c.potion * max(1, len(e.get("partyLevels") or []))
                    total += 1
                    short += prev_gold < need
                    if after_wipe:
                        wtotal += 1
                        wshort += prev_gold < need
                    after_wipe = False
                if e["_name"] == "wipe":
                    after_wipe = True
                if e.get("gold") is not None:
                    prev_gold = e["gold"]
        note = "floor only: one %s per hero; repair cost is not in the events" % POTION_ID
        for metric, s, t in (("stage starts with gold under one potion per hero", short, total),
                             ("tries after a wipe with gold under one potion per hero", wshort, wtotal)):
            v = s if t else None
            self.add("7", metric, "all", v, (0, 0), judge(v, (0, 0), self.enough_runs), t, note)
        # Bank at each Guardian (before the first try), x the region's newest set piece.
        for r in self.c.regions:
            ratios = []
            s = self.c.newest_set(r["start"] + 4)
            price = self.c.set_mean_gold(s) if s else 0
            for run in self.runs:
                prev = None
                for e in run["events"]:
                    if e["_name"] == "stage.result" and e.get("stage") == r["stages"][9]:
                        if prev is not None and price:
                            ratios.append(prev / price)
                        break
                    if e.get("gold") is not None:
                        prev = e["gold"]
            v = round(med(ratios), 2) if ratios else None
            self.add("7", "gold bank at the Guardian / newest set piece (median)", self.reg_name(r["index"]), v,
                     GUARDIAN_BANK, judge(v, GUARDIAN_BANK, self.enough_runs), len(ratios),
                     "piece = mean gold price of %s" % (s["Id"] if s else "?"))
        # Share of gold from replays, per region.
        for r in self.c.regions:
            earned, from_replays = 0, 0
            for run in self.runs:
                reps = {e["n"] for e in self.replays(run)}
                for e in run["events"]:
                    if self.c.region_of(e) != r["index"]:
                        continue
                    if e["_name"] == "gold.earned":
                        earned += e.get("amount") or 0
                    elif e["_name"] == "stage.result" and e["n"] in reps:
                        from_replays += e.get("goldPaid") or 0
            v = r1(100.0 * from_replays / earned) if earned else None
            self.add("7", "share of gold from replays, %", self.reg_name(r["index"]), v, (None, REPLAY_GOLD_MAX),
                     judge(v, (None, REPLAY_GOLD_MAX), self.enough_runs), len(self.runs))
        # Summon Circle: one gold hire affordable by the region's last stage on top of its newest set piece.
        hires = [e.get("gold") for run in self.runs for e in run["events"]
                 if e["_name"] == "summon" and e.get("method") == "gold" and e.get("gold")]
        hire = med(hires)
        for r in self.c.regions:
            if not hire:
                self.add("7", "gold hire affordable by the last stage, % of runs", self.reg_name(r["index"]), None,
                         (100, None), "no data", 0, "no gold hire in the data to price one")
                continue
            s = self.c.newest_set(r["start"] + 4)
            need = hire + (self.c.set_first_gold(s) if s else 0)
            ok, n = 0, 0
            for run in self.runs:
                win = next((e for e in self.results(run)
                            if e.get("stage") == r["stages"][9] and e.get("outcome") == "win"), None)
                if win and win.get("gold") is not None:
                    n += 1
                    ok += win["gold"] >= need
            v = r1(100.0 * ok / n) if n else None
            self.add("7", "gold hire affordable by the last stage, % of runs", self.reg_name(r["index"]), v,
                     (100, None), judge(v, (100, None), self.enough_runs), n,
                     "hire = median gold hire seen (%d g) + the newest set's cheapest piece" % hire)

    def build(self):
        if self.storyline == "cdos-demo":
            self.prologue()
        else:
            self.arrival()
            self.winrates()
            self.minutes()
            self.replay_counts()
            self.gear()
            self.gold()
        return self

    def passed(self):
        """BALANCE_TARGETS.md 8: every steady row in band and no casual or greedy row out of its wider band."""
        deciding = [r for r in self.rows if r["decides"]]
        outs = [r for r in deciding if r["verdict"].startswith("out")]
        if self.profile in ("steady", "player"):
            return not outs and all(r["verdict"] in ("in", "no data") for r in deciding)
        return not outs


# ---------------------------------------------------------------------------------------------------------------------
# Output

def fmt(v):
    if v is None:
        return "-"
    if isinstance(v, float):
        return ("%.2f" % v).rstrip("0").rstrip(".")
    return str(v)


def fmt_band(b):
    if not b:
        return "-"
    lo, hi = b
    if lo is None:
        return "<= %s" % fmt(hi)
    if hi is None:
        return ">= %s" % fmt(lo)
    return fmt(lo) if lo == hi else "%s to %s" % (fmt(lo), fmt(hi))


def write(out_dir, reports, skipped, files, args):
    os.makedirs(out_dir, exist_ok=True)
    data = {
        "generated": datetime.datetime.utcnow().isoformat() + "Z",
        "balanceSchema": SCHEMA,
        "difficulty": args.difficulty,
        "includeNg": args.include_ng,
        "sessionFiles": len(files),
        "skipped": skipped,
        "groups": [],
    }
    md = ["# Balance report", "",
          "Generated %s by tools/balance_report.py (GG-T3092) against docs/BALANCE_TARGETS.md, difficulty %s, "
          "%d session files." % (data["generated"], args.difficulty, len(files)), ""]
    if skipped:
        md.append("Skipped: " + "; ".join("%s x%d" % (k, v) for k, v in sorted(skipped.items())) + ".")
        md.append("")
    if not reports:
        md.append("No balance sessions found. Balance events come from GG-T3087/GG-T3088 (player) and BalanceSim "
                  "(GG-T3089); pass --sessions to point at them.")
    for rep in reports:
        g = {"product": rep.product, "storyline": rep.storyline, "source": rep.source, "profile": rep.profile,
             "overrides": rep.overrides, "runs": len(rep.runs), "decides": rep.decides, "passed": rep.passed(),
             "rows": rep.rows}
        data["groups"].append(g)
        counts = defaultdict(int)
        for r in rep.rows:
            counts[r["verdict"]] += 1
        title = "%s / %s / %s / %s" % (rep.product, rep.storyline, rep.source, rep.profile)
        if rep.overrides:
            title += " / overrides %s" % rep.overrides
        md += ["## " + title, "",
               "%d runs. %s. %s" % (len(rep.runs), "PASS" if g["passed"] else "FAIL",
                                    ", ".join("%s %d" % (k, v) for k, v in sorted(counts.items()))), ""]
        if not rep.decides:
            md += ["Bot runs: reported, never a verdict (BALANCE_TARGETS.md 1).", ""]
        md += ["| Sec | Metric | Region | Value | Band | Verdict | n | Note |", "|---|---|---|---|---|---|---|---|"]
        for r in rep.rows:
            verdict = r["verdict"] if r["decides"] or r["verdict"] in ("no data", "too few") else "(%s)" % r["verdict"]
            if r["verdict"].startswith("out") and r["decides"]:
                verdict = "**%s**" % verdict
            md.append("| %s | %s | %s | %s | %s | %s | %d | %s |" % (
                r["section"], r["metric"], r["region"], fmt(r["value"]), fmt_band(r["band"]), verdict, r["n"],
                r["note"].replace("|", "/")))
        md.append("")
    with open(os.path.join(out_dir, "report.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1)
    with open(os.path.join(out_dir, "report.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md) + "\n")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--run", default=datetime.datetime.utcnow().strftime("%Y%m%d-%H%M%S"))
    ap.add_argument("--sessions", action="append", default=[])
    ap.add_argument("--difficulty", type=int, default=10)
    ap.add_argument("--include-ng", action="store_true")
    args = ap.parse_args(argv)

    content = Content()
    files = find_files(args.sessions or default_roots())
    groups, skipped = load_runs(files, args.difficulty, args.include_ng)
    order = {"sim": 0, "player": 1, "bot": 2}
    reports = [Report(content, key, runs).build()
               for key, runs in sorted(groups.items(), key=lambda kv: (kv[0][0], kv[0][1], order.get(kv[0][2], 3),
                                                                       kv[0][3], kv[0][4]))]
    out_dir = os.path.join(ROOT, "artifacts", "balance", args.run)
    write(out_dir, reports, skipped, files, args)
    print("balance_report: %d groups from %d session files -> %s" % (len(reports), len(files), out_dir))
    return 0 if all(r.passed() for r in reports) else 1


if __name__ == "__main__":
    sys.exit(main())
