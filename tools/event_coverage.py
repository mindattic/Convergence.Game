"""Which battle events have a sound and which have something to see (GG-T3140).

    python tools/event_coverage.py            # the events missing either half
    python tools/event_coverage.py --write    # regenerate docs/EVENT_COVERAGE.md
    python tools/event_coverage.py --check    # exit 1 when the document is stale, as it is once an event gains or loses a half

MA:ARCH
  Purpose:   every battle event the player should notice is heard and seen, and a new event cannot slip in with neither.
  Flow:      Core/Battle *.cs 'class X : BattleEvent' -> events(); App/Battle/BattleScreen*.cs Animate()'s case for it, and
             the methods that case calls -> reach() -> its cues, effects and words -> the table.
  Contracts: read from the code, never run. A visual is an effect, a mark or a moving token; words alone are listed as
             such, because a banner is not an effect.
  Files:     tools/event_coverage.py (this), docs/EVENT_COVERAGE.md (generated).
"""
import argparse
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CORE = os.path.join(ROOT, "Assets", "Convergence", "Core", "Battle")
APP = os.path.join(ROOT, "Assets", "Convergence", "App", "Battle")
DOC = os.path.join(ROOT, "docs", "EVENT_COVERAGE.md")
DEPTH = 4  # how many calls below Animate's case are read

# What counts as seen: something drawn on the board, or a token that moves, flashes, swells or fades.
VISUAL = re.compile(
    r"\bboard\.(?:Lines\.(?:Dot|Add|Ring|Outline|PathArrow|Arrow|Bar)|Mark|Place|PlaceAmp|Splat|FxLayer|CueLayer|MarkLayer|"
    r"CrateDrop|AddPickup|AddUnit|SyncTraps|SyncRegion|SyncAmplifier|SyncBlocks|SetCue|SetAmpCharge|Trail)\b"
    r"|\b(?:Tween\.(?:Pop|Run|Punch|Shake|Move|Fade)|SetGlow|StepAnim|Sparks|PlayPrefab\w*|HitFx\w*|hitFx\.\w+|Shake\w*|Flash\w*)\s*\(")
WORDS = re.compile(r"\b(?:FloatText|ShowBanner|Text\.\w+|board\.Float|Callout\w*)\s*\(")
KEY = re.compile(r"\"((?:ui|battle|element|status|story|camp|combo|cast|slime|alchemist|item|road)\.[a-z_.]+)\"")
CALL = re.compile(r"\b([A-Z]\w+)\s*\(")
METHOD = re.compile(r"^        (?:(?:private|public|internal|protected|static|override|async)\s+)+[\w<>\[\],.()? ]+?\s(\w+)\s*\(", re.M)

# Events that need no sound or no visual of their own, and why.
BY_DESIGN = {
    "ActionBeganEvent": "names the action; what the action does is seen and heard in the events after it",
    "AnnounceEvent": "a line of words over an event with its own cue",
    "BuffTickedEvent": "the damage or healing of the tick is its own event",
    "PlayerControlEvent": "gives the board back to the player",
    "TileConflictEvent": "an engine fault, for developers",
    "WeaponWornEvent": "wear is not shown until the weapon breaks",
    "FacingChangedEvent": "part of a turn; only a walled foe's walls are seen to swing",
    "StepBlockedEvent": "the drag simply stops; a wall and a heavy unit each show themselves",
    "PincerPhaseEvent": "divides the chain; each pincer is its own event",
    "AbilityRefusedEvent": "the refusal is told in words and by the error sound",
    "TurnTimeUpEvent": "the drag's own timer already showed and sounded it (BattleScreen.Input)",
    "TimelineAdvancedEvent": "time passes after every action; a sound each time would drown the actions",
    "ItemUsedEvent": "names the item; the item's own effect and sound follow",
    "HazardMovedEvent": "the hazard rides its carrier, whose step is heard",
    "SpellAbilityCurrencySpentEvent": "the bar drains in the battle screen's frame",
    "ComboChangedEvent": "the combo meter counts up in the battle screen's frame",
}


def events():
    """[(name, file)] of every concrete BattleEvent, in declaration order."""
    out = []
    for path in sorted(glob.glob(os.path.join(CORE, "*.cs")), key=lambda p: (os.path.basename(p) != "BattleEvents.cs", p)):
        with open(path, encoding="utf-8-sig") as f:
            for m in re.finditer(r"^\s*public (?:sealed )?(?:partial )?class (\w+) : BattleEvent\b", f.read(), re.M):
                out.append((m.group(1), os.path.basename(path)))
    return out


def body_at(text, start):
    """The method body from its signature: a braced block, or the expression up to its semicolon."""
    brace, semi = text.find("{", start), text.find(";", start)
    arrow = text.find("=>", start)
    if arrow != -1 and arrow < (brace if brace != -1 else len(text)):
        end = re.compile(r";[^\n]*\n", re.M).search(text, arrow)
        return text[start:end.end() if end else semi]
    depth = 0
    for i in range(brace, len(text)):
        depth += {"{": 1, "}": -1}.get(text[i], 0)
        if depth == 0:
            return text[start:i + 1]
    return text[start:]


def methods():
    """{name: [body]} over the battle screen's partials (overloads together)."""
    out = {}
    for path in glob.glob(os.path.join(APP, "BattleScreen*.cs")):
        with open(path, encoding="utf-8-sig") as f:
            text = re.sub(r"(?<!:)//[^\n]*", "", f.read())
        for m in METHOD.finditer(text):
            out.setdefault(m.group(1), []).append(body_at(text, m.start()))
    return out


def cases(animate):
    """{event: code of its cases} in Animate's switch."""
    out, marks = {}, list(re.finditer(r"^                case (\w+Event)\b", animate, re.M))
    for i, m in enumerate(marks):
        end = marks[i + 1].start() if i + 1 < len(marks) else len(animate)
        out[m.group(1)] = out.get(m.group(1), "") + animate[m.start():end]
    return out


def reach(code, table):
    """The code plus every battle-screen method it calls, DEPTH calls deep."""
    seen, frontier, text = set(), [code], code
    for _ in range(DEPTH):
        names = {n for c in frontier for n in CALL.findall(c) if n in table and n not in seen}
        seen |= names
        frontier = [b for n in sorted(names) for b in table[n]]
        text += "\n".join(frontier)
    return text


def report():
    """[{event, file, cues, seen, words, handled}]"""
    table = methods()
    animate = next(b for b in table["Animate"] if "switch (e)" in b)
    handled, rows = cases(animate), []
    # Shared bookkeeping every beat touches would lend its cues and marks to all of them.
    table = {n: b for n, b in table.items() if n not in ("Animate", "SyncAll", "SyncPanel", "RefreshUnit", "SyncTimeline", "FlushTallies")}
    for name, file in events():
        code = handled.get(name)
        full = reach(code, table) if code else ""
        direct = reach_one(code, table) if code else ""
        rows.append({"event": name, "file": file, "handled": code is not None,
                     "cues": sorted(set(KEY.findall(direct))) or (["(through its effect)"] if "Audio.Sfx(" in full else []),
                     "seen": bool(VISUAL.search(full)), "words": bool(WORDS.search(full))})
    return rows


def reach_one(code, table):
    return code + "\n".join(b for n in sorted(set(CALL.findall(code))) for b in table.get(n, []))


def visual(r):
    return "effect" if r["seen"] else "words only" if r["words"] else "none"


def gaps(rows):
    return ([r for r in rows if not r["cues"] and r["event"] not in BY_DESIGN],
            [r for r in rows if not r["seen"] and r["event"] not in BY_DESIGN])


def doc_text(rows):
    silent, unseen = gaps(rows)
    out = ["# Battle event coverage: sound and visual", "",
           "Generated by `python tools/event_coverage.py --write` (GG-T3140) from the battle screen's playback code; do not",
           "hand-edit. **Visual** is *effect* when the event draws or moves something on the board, *words only* when it shows",
           "just a banner or a floating word, and *none* when nothing appears. The cue of each sound and what a better one",
           "would be: [SFX.md](SFX.md).", "",
           f"{len(rows)} events. No sound: {len(silent)}. No visual effect: {len(unseen)}. The events below that need neither are listed last.", "",
           "## To fill: no sound", ""]
    out += [f"- `{r['event']}`{'' if r['handled'] else ' (playback ignores it)'}" for r in silent] or ["None."]
    out += ["", "## To fill: no visual effect", ""]
    out += [f"- `{r['event']}`: {'words only' if r['words'] else 'nothing shown'}{'' if r['handled'] else ' (playback ignores it)'}" for r in unseen] or ["None."]
    out += ["", "## Every event", "", "| Event | Sound | Visual |", "|---|---|---|"]
    out += [f"| `{r['event']}` | {', '.join('`%s`' % c if '(' not in c else c for c in r['cues']) or 'none'} | {visual(r)} |" for r in rows]
    out += ["", "## By design", "", "| Event | Why it has no sound or no effect of its own |", "|---|---|"]
    names = {r["event"] for r in rows}
    out += [f"| `{e}` | {why} |" for e, why in sorted(BY_DESIGN.items()) if e in names]
    return "\n".join(out) + "\n"


def main():
    ap = argparse.ArgumentParser(description="Sound and visual per battle event (GG-T3140).")
    ap.add_argument("--write", action="store_true", help="regenerate docs/EVENT_COVERAGE.md")
    ap.add_argument("--check", action="store_true", help="exit 1 when docs/EVENT_COVERAGE.md is stale")
    a = ap.parse_args()
    rows = report()
    silent, unseen = gaps(rows)
    text = doc_text(rows)
    if a.write:
        with open(DOC, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print("wrote", os.path.relpath(DOC, ROOT))
    for r in silent:
        print("no sound: ", r["event"])
    for r in unseen:
        print("no visual:", r["event"], "(words only)" if r["words"] else "")
    stale = a.check and (not os.path.exists(DOC) or open(DOC, encoding="utf-8").read() != text)
    if stale:
        print("stale: docs/EVENT_COVERAGE.md (run python tools/event_coverage.py --write)")
    print(f"{len(rows)} battle events: {len(silent)} without a sound, {len(unseen)} without a visual effect")
    return 1 if stale else 0


if __name__ == "__main__":
    sys.exit(main())
