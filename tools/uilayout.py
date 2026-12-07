"""
GG-T2414: layout-quality checks for the UI audit (tools/uiaudit.py), read from one capture's measured facts, so they run
both at capture time and offline over an existing facts.json (python tools/uiaudit.py --remeasure).

    dead space  a pane (window or scroll view) whose readable content fills under FILL_FLOOR of it
    misaligned  texts stacked in one column whose left edges, or set in one row whose baselines, differ by a few px
    overlap     two readable texts, or two panes neither of which holds the other, drawn over each other
    duplicate   the same sentence-length string on screen twice at once

All numbers are design px (the stage's 1170-wide space), the same space as the text rects in facts.json.
"""
import re

KINDS = ("deadSpace", "misaligned", "overlaps", "duplicates")
FILL_FLOOR = 0.60      # (a) the content's box must cover this share of its pane
MIN_PANE = 240         # panes smaller than this on either side are chips and rows, not panes
NEAR, FAR = 2.05, 12   # (b) edges this far apart (exclusive..inclusive) read as "almost lined up"; GapTolerance below
STACK_GAP = 1.5        # (b) column neighbours are at most this many font sizes apart vertically
OVERLAP_MIN = 8        # (c) both overlap sides past this, as POL-C5's sibling check
DUP_MIN_CHARS = 16     # (d) strings shorter than this ("x2", "Buy", a class name) repeat by design


def _rect(r):
    x, y, w, h = r
    return x, y, x + w, y + h


HIDDEN_PART = 0.1       # a text this much under a scroll viewport's edge or a later-drawn plate is partly hidden
NO_ALIGN = ("components",)  # the component gallery shows pressed (scaled) and selected states side by side on purpose


def _readable(texts):
    """Texts drawn in full: not covered or clipped (GG-T2155), not a rich-text spacer copy (<alpha=#01>), not a badge or
    a lone glyph. Captures before GG-T2414 carry no clip/cover fractions, so their partly hidden texts still count."""
    return [t for t in texts if not t.get("covered") and (t.get("clip") or 0) + (t.get("cover") or 0) < HIDDEN_PART
            and (t.get("alpha") is None or t["alpha"] > 0.05) and not t.get("text", "").startswith("<alpha=#0")
            and len(re.sub(r"\W", "", t.get("text", ""))) >= 2 and t["rect"][2] >= 1 and t["rect"][3] >= 1]


def _label(t):
    """A label starts with a capital: lower-case words are fragments of one inline glossary sentence, which wraps."""
    return t["text"][:1].isupper()


def _inter(a, b):
    ax0, ay0, ax1, ay1 = _rect(a)
    bx0, by0, bx1, by1 = _rect(b)
    return min(ax1, bx1) - max(ax0, bx0), min(ay1, by1) - max(ay0, by0)


def _contains(a, b, slack=2):
    ax0, ay0, ax1, ay1 = _rect(a)
    bx0, by0, bx1, by1 = _rect(b)
    return ax0 - slack <= bx0 and ay0 - slack <= by0 and bx1 <= ax1 + slack and by1 <= ay1 + slack


def _px(t):
    return t["size"]["px"] if isinstance(t.get("size"), dict) else t.get("size", 0)


def dead_space(panes, texts):
    """(a) Each pane's fill: the box around the readable texts inside it over the pane's area. A scroll view whose
    content runs past its viewport is full by definition."""
    out = []
    readable = _readable(texts)
    for p in panes or []:
        r = p["rect"]
        if r[2] < MIN_PANE or r[3] < MIN_PANE:
            continue
        if p.get("kind") == "scroll" and (p.get("contentH") or 0) > r[3] + 2:
            continue
        inside = [t["rect"] for t in readable if _contains(r, t["rect"], slack=4)]
        if not inside:
            fill = 0.0
        else:
            x0 = min(q[0] for q in inside); y0 = min(q[1] for q in inside)
            x1 = max(q[0] + q[2] for q in inside); y1 = max(q[1] + q[3] for q in inside)
            fill = (x1 - x0) * (y1 - y0) / float(r[2] * r[3])
        if fill < FILL_FLOOR:
            out.append({"pane": p.get("name"), "kind": p.get("kind"), "rect": r, "fill": round(fill, 2),
                        "detail": f"{p.get('kind')} '{p.get('name')}' is {round(fill * 100)}% filled (< {round(FILL_FLOOR * 100)}%)"})
    return out


def misaligned(texts):
    """(b) Near-misses: a column of stacked texts whose left edges differ by NEAR..FAR px, or a row of same-size texts
    whose baselines (vertical centres, for single-line labels of one size) differ by as much. Edges that match within
    the pixel-snap tolerance, and edges far apart (a deliberate indent), both pass."""
    out, seen = [], set()
    ts = sorted(_readable(texts), key=lambda t: (t["rect"][1], t["rect"][0]))
    for i, a in enumerate(ts):
        ax0, ay0, ax1, ay1 = _rect(a["rect"])
        for b in ts[i + 1:]:
            bx0, by0, bx1, by1 = _rect(b["rect"])
            size = max(_px(a), _px(b), 1)
            if by0 - ay1 > STACK_GAP * size:
                break
            ox, oy = _inter(a["rect"], b["rect"])
            if ox > OVERLAP_MIN and oy > OVERLAP_MIN:
                continue  # overlap is (c)'s finding, not a misalignment
            # one column: b sits below a, their horizontal spans overlap, and neither is a full-width centred line
            dx = abs(ax0 - bx0)
            if oy <= 0 and ox > 0 and NEAR < dx <= FAR and _label(a) and _label(b):
                key = ("left", a["text"], b["text"])
                if key not in seen:
                    seen.add(key)
                    out.append({"edge": "left", "a": a["text"], "b": b["text"], "delta": round(dx),
                                "detail": f"left edges of '{a['text']}' and '{b['text']}' differ by {dx:.0f}px"})
            # one row: side by side, same font size, vertical spans overlap by at least half the shorter one
            if ox <= 0 and _px(a) == _px(b) and oy >= 0.5 * min(a["rect"][3], b["rect"][3]):
                dy = abs((ay0 + ay1) / 2 - (by0 + by1) / 2)
                if NEAR < dy <= FAR:
                    key = ("baseline", a["text"], b["text"])
                    if key not in seen:
                        seen.add(key)
                        out.append({"edge": "baseline", "a": a["text"], "b": b["text"], "delta": round(dy),
                                    "detail": f"baselines of '{a['text']}' and '{b['text']}' differ by {dy:.0f}px"})
    return out


def overlaps(texts, panes):
    """(c) Two readable texts whose rects cross (neither inside the other, the nested label of a button is not a clash),
    and two panes that cross without one holding the other."""
    out = []
    ts = _readable(texts)
    for i, a in enumerate(ts):
        for b in ts[i + 1:]:
            ox, oy = _inter(a["rect"], b["rect"])
            if ox > OVERLAP_MIN and oy > OVERLAP_MIN and not _contains(a["rect"], b["rect"]) and not _contains(b["rect"], a["rect"]):
                out.append({"kind": "text", "a": a["text"], "b": b["text"], "by": [round(ox), round(oy)],
                            "detail": f"'{a['text']}' overlaps '{b['text']}' by {ox:.0f}x{oy:.0f}px"})
    ps = [p for p in panes or [] if p["rect"][2] >= MIN_PANE and p["rect"][3] >= MIN_PANE]
    for i, a in enumerate(ps):
        for b in ps[i + 1:]:
            ox, oy = _inter(a["rect"], b["rect"])
            if ox > OVERLAP_MIN and oy > OVERLAP_MIN and not _contains(a["rect"], b["rect"]) and not _contains(b["rect"], a["rect"]):
                out.append({"kind": "pane", "a": a.get("name"), "b": b.get("name"), "by": [round(ox), round(oy)],
                            "detail": f"pane '{a.get('name')}' overlaps pane '{b.get('name')}' by {ox:.0f}x{oy:.0f}px"})
    return out


def _norm(s):
    return re.sub(r"\s+", " ", s).strip().casefold()


def _spread(vs):
    return max(vs) - min(vs)


def duplicates(texts):
    """(d) The same sentence-length string shown twice at once (a tutorial line echoed in a coach card and its host,
    a title repeated as a header). Short labels (counts, prices, class names) repeat by design and are skipped."""
    seen, out = {}, []
    for t in _readable(texts):
        n = _norm(t["text"])
        if len(n) < DUP_MIN_CHARS or not re.search(r"[a-z]{3}", n):
            continue
        seen.setdefault(n, []).append(t)
    for n, ts in seen.items():
        rects = []
        for t in ts:  # one element measured twice (an identical rect) is not a duplicate on screen
            if t["rect"] not in rects:
                rects.append(t["rect"])
        # a list's rows (one column) or a row of cards (one line) repeat a subtitle by design
        if len(rects) > 1 and _spread([r[0] for r in rects]) > FAR and _spread([r[1] for r in rects]) > FAR:
            out.append({"text": ts[0]["text"], "count": len(rects), "rects": rects,
                        "detail": f"'{ts[0]['text']}' is shown {len(rects)} times"})
    return out


def check(screen):
    """The four checks over one screen's facts (texts from text.items, panes from polish.panes). Only what lies on the
    stage is on screen: a scroll list's rows below the viewport are not shown "at once" with the ones above."""
    W, H = ((screen.get("stage") or {}).get("design") or [1e9, 1e9])[:2]
    texts = [t for t in (screen.get("text") or {}).get("items") or []
             if t["rect"][1] < H and t["rect"][1] + t["rect"][3] > 0 and t["rect"][0] < W and t["rect"][0] + t["rect"][2] > 0]
    panes = (screen.get("polish") or {}).get("panes")
    name = screen.get("of") or screen.get("screen") or ""
    res = {
        "deadSpace": dead_space(panes, texts),
        "misaligned": [] if name.startswith(NO_ALIGN) else misaligned(texts),
        "overlaps": overlaps(texts, panes),
        "duplicates": duplicates(texts),
        "exact": panes is not None,  # captures before GG-T2414 carry no panes and no clip/cover fractions
    }
    res["count"] = sum(len(res[k]) for k in KINDS)
    return res
