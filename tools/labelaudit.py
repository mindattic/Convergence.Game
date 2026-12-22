"""
GG-T2094: the label and icon audit. Lists every visible label and icon per screen per shape and checks them against
docs/COPY_STYLE.md and docs/ICONS.md.

    python tools/labelaudit.py [--device shapes|all|<device>|<shape>] [--screens hub,battle,...] [--capture] [--dry-run]

It reads the layout dump tools/uiaudit.py already takes from AutomationServer (PolishAudit: every text's string, size,
rect and classes, every small picture and every control) out of docs/design/ui-audit/captures/<device>/facts.json, so
it runs offline with no player. --capture takes the dump again first (tools/uiaudit.py, one dev player at a time).
"shapes" (the default) audits, for each device shape of tools/devices.json, its most recently captured device.

Checks (rule ids on the page):
  LBL-E1  a literal ellipsis in a string                         COPY_STYLE 1.1
  LBL-T1  text cut off, overflowing or clipped by its box        COPY_STYLE 1.1, 1.2 (the dump's POL-C5)
  LBL-T2  a marquee label: longer than its box                   COPY_STYLE 7
  LBL-F1  text under the TypeFloor (30 px shrink floor, or 12 screen px / 9 dp where that is larger)
  LBL-N1  a concept under a name the guide retired               COPY_STYLE 5
  LBL-V1  a button that says OK, Yes, No, Go or Confirm          COPY_STYLE 4
  LBL-C1  casing against the label's role                        COPY_STYLE 3 (needs the classes in the dump)
  LBL-C2  a word in capitals that is not a stat, GUARD or ON/OFF  COPY_STYLE 3 (battle screens exempt: display face)
  LBL-X1  an exclamation mark outside battle                     COPY_STYLE 2
  ICO-G1  a Unicode glyph standing in for an icon                ICONS.md, the style
  ICO-M1  a control with no icon where its siblings have one     ICONS.md (needs the icons in the dump)
  ICO-D1  one icon under two meanings                            ICONS.md, one concept one icon
  ICO-X1  one label under two icons                              ICONS.md, one concept one icon

A facts.json captured before the dump carried classes, whole strings and icons (GG-T2094) still gets every check that
needs only the text; the page says which shapes lack the rest. Writes docs/design/label-audit/data.js (the page's
index.html, style.css and app.js sit beside it and open from disk). --dry-run lists what would be read and written.
"""
import argparse, collections, json, os, re, sys, time, unicodedata

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import devices

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CAPTURES = os.path.join(ROOT, "docs", "design", "ui-audit", "captures")
OUT = os.path.join(ROOT, "docs", "design", "label-audit")
PAGE_FILES = ["index.html", "style.css", "app.js", "data.js"]

SHRINK_MIN, MIN_PX, MIN_DP = 30.0, 12.0, 9.0  # TypeFloor in Assets/Convergence/App/UI/Tokens.cs
DUMP_TRIM = 40  # AutomationServer.Trim cuts a subject at 40 characters and adds its own ellipsis

RULES = [
    ("LBL-E1", "Ellipsis in a string", "high", "COPY_STYLE 1.1", "text"),
    ("LBL-T1", "Text cut off, overflowing or clipped", "high", "COPY_STYLE 1.1, 1.2", "text"),
    ("LBL-T2", "Marquee label, longer than its box", "low", "COPY_STYLE 7", "classes"),
    ("LBL-F1", "Text under the TypeFloor", "high", "Tokens.cs TypeFloor", "text"),
    ("LBL-N1", "Retired name for a concept", "medium", "COPY_STYLE 5", "text"),
    ("LBL-V1", "Button says OK, Yes, No, Go or Confirm", "medium", "COPY_STYLE 4", "text"),
    ("LBL-C1", "Casing against the label's role", "medium", "COPY_STYLE 3", "classes"),
    ("LBL-C2", "Capitals outside stats and GUARD", "low", "COPY_STYLE 3", "text"),
    ("LBL-X1", "Exclamation mark outside battle", "low", "COPY_STYLE 2", "text"),
    ("ICO-G1", "Unicode glyph used as an icon", "low", "ICONS.md, the style", "text"),
    ("ICO-M1", "Control with no icon beside siblings that have one", "medium", "ICONS.md", "icons"),
    ("ICO-D1", "One icon under two meanings", "medium", "ICONS.md, one concept one icon", "icons"),
    ("ICO-X1", "One label under two icons", "medium", "ICONS.md, one concept one icon", "icons"),
]

# COPY_STYLE section 5 (and GG-T2198 for the game's own name): pattern, the name to use, the concept.
NAMES = [
    # GG-T3241 renamed the currency Aura Shards; a Somnolith shard in battle (Shard Combo, Shard crush) is not it.
    (r"\bDiamonds?\b|\bAetherite\b|\bMana Shards?\b|(?<!Aura )(?<!Mana )\bShards?\b(?! (?:Combo|crush))", "Aura Shards",
     "premium currency"),
    (r"(?<!Summon )\bTickets?\b", "Summon Tickets", "summon currency"),
    (r"(?i)\bcoins?\b|\bmoney\b", "gold, printed \"1,250 G\"", "soft currency"),
    (r"\b[Oo]rbs?\b|\bMP\b", "mana, in points", "battle resource"),
    (r"\bEnergy\b", "Rested", "road energy pool"),
    (r"(?i)\bskill[ -](board|hex|tree)\b", "Talents", "hero progression board"),
    (r"\bCampaign\b|\bAdventure\b", "Journey", "map and stages tab"),
    (r"\bSummon Circle\b", "Recruit", "gacha and mercenaries tab"),
    (r"(?i)\b(player|user)s?\b", "the Commander, \"you\"", "the player"),
    (r"(?i)\bmake camp\b", "Set up camp", "stopping on the road"),
    (r"(?i)\bgrid ?game\b", "Convergence", "the game's name (GG-T2198)"),
]
BAD_VERBS = {"ok", "okay", "yes", "no", "go", "confirm"}
SMALL = {"a", "an", "and", "at", "by", "for", "in", "of", "on", "or", "the", "to"}
CAPS_OK = {"HP", "ATK", "DEF", "EVA", "STR", "VIT", "AGI", "SPD", "INT", "WIS", "LCK", "CD", "XP", "GUARD", "CONVERGENCE",
           "LLC", "OK", "MP", "ON", "OFF", "DEV"}  # ON/OFF: a toggle's value (COPY_STYLE 3); DEV: the dev build's badge
# GG-T3603: the dev build's own controls and screens (FeedbackNotes' corner Note button, the component gallery), never in a
# player's build; a hidden codex or recipe row reads "???" and has no icon until it is found.
DEV_CONTROLS = {"Note"}
DEV_SCREENS = {"components"}
HIDDEN = re.compile(r"^(?:\?+|Unexplored)$")
# GG-T3611: a kind icon (RowIcon.KindIcon) is one ICONS.md concept whatever verb its button names: the X closes, cancels or
# removes, the arrow goes on, the anvil makes something at any station. Labels that match fold into the concept; any other
# label under the icon is still a second meaning. A screen prefix in the third place folds every label there (a dialogue
# reply under the talk icon, a profile's own name under the person icon).
KIND_CONCEPTS = {
    "chrome-close-00": ("close", r"cancel|close|clear slot|remove|skip tutorial", ()),
    "chrome-enter-00": ("go on", r"continue|next|next entry|go to|move right|enter the crucible|walk on|skip", ()),
    "chrome-back-00": ("back", r"back|back a space|exit|move left", ()),
    "chrome-save-00": ("save file", r"save|save as new|load|import save|transfer save|slot\W+empty", ()),
    "chrome-hero-00": ("a person", r"change look|change team|characters|profile", ("profiles",)),
    "chrome-ability-00": ("abilities", r"abilities|learn|talents", ()),
    "chrome-menu-00": ("a list", r"arrange sheet|history|rates", ()),
    "chrome-stage-00": ("drill", r"drill of|play a drill", ()),
    "chrome-document-00": ("a document", r"privacy policy|terms of service|thirdparty notices", ()),
    "hub-craft-00": ("craft", r"craft|brew|enchant|forge|repair|upgrade", ()),
    "hub-talk-00": ("talk", r"talk|new talk|support", ("overlay-dialogue",)),
    "hub-new-game-plus-00": ("again", r"replay|replay tutorials|retry|reset", ()),
    "hub-shop-00": ("trade", r"buy|sell", ()),
    "hub-codex-00": ("reference", r"about|credits and notices|keywords|codex", ()),
    "set-drag-timer-00": ("drag timer", r"drag timer.*|untimed turns", ()),
    # The Settings developer rows (cheats, give gold ...) are settings rows of the dev build.
    "hub-settings-00": ("settings", r"settings|cheats|component gallery|give \w+|party level|performance overlay"
                                    r"|skip story beats|unlock all \w+", ()),
}
# GG-T3603: names kept "as named" besides items and classes (COPY_STYLE 3, 5).
EXTRA_NAMES = ["Crucible", "Summon Tickets", "Aura Shards"]
ROMAN = re.compile(r"^[IVXLC]+$")
CALLOUT_SCREENS = ("battle", "results", "levelup")
# Pictures that are a control's frame or a wash behind it, not an icon.
CHROME = re.compile(r"(?i)frame|panel|window|plate|gradient|backdrop|shadow|glow")
# GG-T3606: the settings icons set-frame-rate-cap and set-window-mode carry those words but are row icons, not frames.
SET_ICON = re.compile(r"(?i)^set-[a-z0-9-]+-\d+$")
# GG-T3545: icons that mark a state or an affordance, not what the row is (ICONS.md: badges Locked, New, Cleared; the
# Confirm check is "confirm / accept / buy", one concept whatever verb its button names; cursor-00 is the selection
# pointer). They sit beside a thing's own icon, so they never count toward one-icon-two-meanings or one-label-two-icons.
STATE_ICONS = re.compile(r"(?i)^(?:chrome-(?:locked|new|cleared|confirm)|cursor)-\d+$")
TAG = re.compile(r"<[^>]+>")


def shape_of(device):
    return next((s for s in devices.SHAPES if device in s["devices"]), None)


def facts_path(device):
    return os.path.join(CAPTURES, device, "facts.json")


def pick_devices(name):
    """(device, shape) pairs for a --device value. "shapes": per shape, its device with the newest capture, or its
    representative when none is captured."""
    if name != "shapes":
        return [(d, shape_of(d)) for d in devices.resolve(name)]
    out = []
    for s in devices.SHAPES:
        have = [d for d in s["devices"] if os.path.exists(facts_path(d))]
        if have:
            out.append((max(have, key=lambda d: os.path.getmtime(facts_path(d))), s))
        elif s.get("inTarget", True) and s["representative"] in devices.TARGET:
            out.append((s["representative"], s))
    return out


def clean(text):
    return TAG.sub("", text or "").strip()


def role_of(item):
    """nav, tab, heading, row, button or body from the classes in the dump; None when the capture has none."""
    cls, host = item.get("cls"), item.get("host")
    if cls is None and host is None:
        return None
    cls, host = cls or "", host or ""
    if "navtab" in host or "navtab" in cls:
        return "nav"
    if re.search(r"\btab\b|[-_]tab\b|\btab[-_]", host):
        return "tab"
    if re.search(r"heading|kit-section|title", cls):
        return "heading"
    # GG-T3545: a menu row's label names a thing (an item, a recipe, a station: COPY_STYLE 3 "as named") and its value
    # is a row caption (sentence case); neither is an action button's verb.
    if re.search(r"\bmenu-row\b", host):
        return "row" if re.search(r"\bmenu-label\b", cls) else "body"
    # GG-T3603: a card or tile (a hero card, a merc row, a theme tile) is pressable but not a button: its labels are a
    # thing's name ("as named") or the card's body (role tags, "11 to meet"), not an action verb.
    if host and not re.search(r"\bbtn\b|unity-button", host):
        return "row"
    if host:
        return "button"
    return "body"


def words(text):
    return [w for w in re.findall(r"[A-Za-z][A-Za-z'’]*", text)]


_PROPER = None
_ITEM_ICONS = None
_ITEM_NAMES = None
_REGION_TILES = None


def is_chrome(src):
    """A frame or wash picture (CHROME), never an item's own icon: mat-essence-shadow-00 names a Shadow Aura, not a drop
    shadow (GG-T3556, the Alchemist row's ICO-M1 false positive)."""
    if not src or not CHROME.search(src) or SET_ICON.match(src):
        return False
    return src.lower() not in item_icons()


def item_icons():
    global _ITEM_ICONS
    if _ITEM_ICONS is None:
        path = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "items.json")
        try:
            _ITEM_ICONS = {i["Id"].replace("_", "-").lower() + "-00" for i in json.load(open(path, encoding="utf-8")) if i.get("Id")}
        except (OSError, ValueError):
            _ITEM_ICONS = set()
    return _ITEM_ICONS


def proper_names():
    """Item names from Content/items.json, longest first: a material in a button (Buy 10 Aura Dust) is a proper name,
    kept "as named" (COPY_STYLE 3), so its capitals are not the button's casing (GG-T3556)."""
    global _PROPER
    if _PROPER is None:
        path = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "items.json")
        try:
            names = {i.get("Name") for i in json.load(open(path, encoding="utf-8")) if i.get("Name")}
        except (OSError, ValueError):
            names = set()
        names.add("Mana Dust")  # the dust's name before GG-T3241, still in older captures
        path = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "classes.json")
        try:
            names |= {c.get("Name") for c in json.load(open(path, encoding="utf-8")) if c.get("Name")}
        except (OSError, ValueError):
            pass
        names.update(EXTRA_NAMES)
        _PROPER = [re.compile(r"\b" + re.escape(n) + r"\b") for n in sorted(names, key=len, reverse=True)]
    return _PROPER


def casing(text, role):
    if role == "heading":
        # GG-T3603: a heading that asks or says a whole sentence is a confirm or a prompt (sentence case); what follows
        # " · " and a closing tally ("40/71 met") are the header's caption, not its title.
        if "?" in text or text.rstrip().endswith("."):
            return None
        text = re.sub(r"\s*\d[\d,]*\s*/\s*\d[\d,]*(?:\s+[a-z]+)*\s*$", "", text.split(" · ")[0])
    if role == "button":
        for name in proper_names():
            text = name.sub("", text)
    ws = words(text)
    if not ws:
        return None
    if role in ("nav", "tab", "heading"):
        low = [w for i, w in enumerate(ws) if w[0].islower() and not (i > 0 and w.lower() in SMALL)]
        if low:
            return f"{role} label is Title Case: \"{low[0]}\" starts lower case"
    if role == "button":
        if ws[0][0].islower():
            return "button label starts lower case"
        rest = [w for w in ws[1:] if w.lower() not in SMALL and len(w) > 1]
        if len(rest) >= 1 and all(w[0].isupper() and not w.isupper() for w in rest) and ws[0] != "To":
            return "action button is sentence case, verb first (Title Case only for \"To\" + place, or a proper name)"
    return None


def is_glyph(text):
    if not text or len(text) > 3:
        return False
    for ch in text:
        o = ord(ch)
        if unicodedata.category(ch) == "So" or 0x2190 <= o <= 0x21FF or 0x25A0 <= o <= 0x25FF or 0x2600 <= o <= 0x27BF \
                or 0x2B00 <= o <= 0x2BFF:
            return True
    return False


def type_floor(screen):
    """The floor in design px on this capture's device: TypeFloor.ShrinkFloor."""
    d = screen.get("device") or {}
    k, ppi = d.get("devicePxPerDesignPx") or 0, d.get("ppi") or 160
    need = max(MIN_PX, MIN_DP * ppi / 160.0) / k if k > 0 else 0
    return max(SHRINK_MIN, need)


def norm_label(s, ordinal=False):
    # GG-T3545: a recipe row reads "<result> — <ingredients>"; the icon is the result's, so two recipes for one result
    # are one meaning.
    # GG-T3603: a hero card's "Lv 20" and a stage or slot ordinal (The Tithe Moors II, Ring I) do not change what it is.
    # GG-T3611: but for one-label-two-icons the ordinal stays: The Tithe Moors I is a stage, The Tithe Moors the region.
    s = re.sub(r"[\d,.+×%/:\-−]+", "", clean(s).split(" — ")[0])
    s = re.sub(r"\bLv\b" if ordinal else r"\bLv\b|\s+[IVX]+$", "", s)
    return " ".join(s.split()).lower()


def meaning_of(src, label, base):
    """What an icon stands for under this label (GG-T3611): a kind icon's concept, or the label itself."""
    k = KIND_CONCEPTS.get(src)
    if k and (re.fullmatch(k[1], label) or base.startswith(k[2])):
        return k[0]
    return label


def item_names():
    """Normalised item names from Content/items.json (GG-T3611)."""
    global _ITEM_NAMES
    if _ITEM_NAMES is None:
        path = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "items.json")
        try:
            _ITEM_NAMES = {norm_label(i["Name"]) for i in json.load(open(path, encoding="utf-8")) if i.get("Name")}
        except (OSError, ValueError):
            _ITEM_NAMES = set()
    return _ITEM_NAMES


def largest_icons(screens):
    """Per screen, the largest icon under each (host, label), over all its frames. GG-T3603: a card's label covers every
    icon in it (portrait, stat markers, its abilities); only the largest is what the label names, so the rest never count
    toward one-icon-two-meanings or one-label-two-icons. GG-T3611: over every frame, since a card scrolled half out of one
    frame keeps its ability icons there but not its portrait."""
    own = collections.defaultdict(dict)
    for name, s in screens.items():
        base = s.get("of") or re.sub(r"-p\d+$", "", name)
        for ic in s.get("icons") or []:
            if ic.get("host") and not is_chrome(ic.get("src")) and not STATE_ICONS.match(ic["src"]):
                k, area = (ic["host"], clean(ic.get("label"))), (ic.get("w") or 0) * (ic.get("h") or 0)
                if k not in own[base] or area > own[base][k][0]:
                    own[base][k] = (area, ic["src"])
    return own


def region_tiles():
    """The region tiles (<stage Theme>-00) from Content/stages.json (GG-T3611)."""
    global _REGION_TILES
    if _REGION_TILES is None:
        path = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "stages.json")
        try:
            _REGION_TILES = {t["Theme"].lower() + "-00" for t in json.load(open(path, encoding="utf-8")) if t.get("Theme")}
        except (OSError, ValueError):
            _REGION_TILES = set()
    return _REGION_TILES


def audit_screen(name, s, device_icons, own):
    """(labels, icons, findings) for one captured frame. Findings are (rule, subject, detail). own: this screen's
    largest_icons entry."""
    base = s.get("of") or re.sub(r"-p\d+$", "", name)
    floor = type_floor(s)
    pol = (s.get("polish") or {}).get("findings") or []
    cut = collections.defaultdict(list)
    for f in pol:
        d = f.get("detail") or ""
        if f.get("rule") == "POL-C5" and re.search(r"overflows|cut off|clipped by a parent|off-stage", d):
            cut[f.get("subject")].append(d)
    labels, findings = [], []
    callouts = base.startswith(CALLOUT_SCREENS)
    for it in (s.get("text") or {}).get("items") or []:
        if (it.get("clip") or 0) >= 0.5:
            continue  # scrolled out of this frame; another page shows it
        shown = it.get("text") or ""
        text = clean(it.get("raw") if it.get("raw") is not None else shown)
        if not text:
            continue
        trimmed = it.get("raw") is None and len(shown) == DUMP_TRIM + 1 and shown.endswith("…")
        role = role_of(it)
        size = (it.get("size") or {}).get("px")
        hits = []

        def add(rule, detail):
            hits.append(rule)
            findings.append((rule, text, detail))

        body = text[:-1] if trimmed else text
        if "…" in body or "..." in body:
            add("LBL-E1", "the string holds an ellipsis")
        for d in cut.get(shown, []):
            add("LBL-T1", d)
        if it.get("marquee"):
            add("LBL-T2", "scrolls as a marquee: over its box at this size")
        if size is not None and size < floor - 0.5:
            add("LBL-F1", f"{size} px, floor {floor:.0f} px on this shape")
        for pat, use, concept in NAMES:
            m = re.search(pat, text)
            if m:
                add("LBL-N1", f"\"{m.group(0)}\": {concept} is \"{use}\"")
        if text.lower() in BAD_VERBS and role in (None, "button"):
            add("LBL-V1", "name the action (Perform, Cast, Use, Buy ...) or use Cancel, Back, Close")
        c = casing(text, role) if role and base not in DEV_SCREENS else None
        if c:
            add("LBL-C1", c)
        # Battle, results and level-up speak in the display face: HUD markers (YOUR TURN, YOU, NOW, BOSS), the unit
        # card's stat labels and combat callouts (RULE BREAKER) are capitals by design (COPY_STYLE 3, BIBLE 9.0, 9.1).
        caps = [] if callouts else [w for w in re.findall(r"\b[A-Z]{3,}\b", text) if w not in CAPS_OK and not ROMAN.match(w)]
        if caps:
            add("LBL-C2", "in capitals: " + ", ".join(sorted(set(caps))))
        if "!" in text and len(text) > 1 and not callouts:
            add("LBL-X1", "no exclamation marks in interface text")
        if is_glyph(text):
            add("ICO-G1", "a font glyph, not an icon from the set")
        labels.append({"t": text, "role": role, "size": size, "rules": hits})

    icons = []
    if s.get("icons") is not None:
        for ic in s["icons"]:
            if is_chrome(ic.get("src")):
                continue
            label = clean(ic.get("label"))
            hits = []
            # GG-T3611: an item's icon under a label that is no item's name (an Equip slot, a results reward caption)
            # stands for the item named beside it, not for the label.
            if ic.get("host") and norm_label(label) and not STATE_ICONS.match(ic["src"]) and base not in DEV_SCREENS \
                    and not HIDDEN.match(label) and own.get((ic["host"], label), (0, None))[1] == ic["src"] \
                    and (ic["src"].lower() not in item_icons() or norm_label(label) in item_names()):
                device_icons["by_src"][ic["src"]][meaning_of(ic["src"], norm_label(label), base)].add(base)
                # ICONS.md "real art wins": a stage's list row shows its region's tile, its road space the place
                # icon (GG-T2973); the tile is the region's picture, not a second icon for the stage.
                if ic["src"].lower() not in region_tiles():
                    device_icons["by_label"][norm_label(label, True)][ic["src"]].add(base)
            icons.append({"src": ic["src"], "label": label, "size": [ic.get("w"), ic.get("h")], "rules": hits})
        groups = collections.defaultdict(list)
        for c in s.get("controls") or []:
            has = c.get("icon") or (c.get("own") and not c.get("label") and not is_chrome(c["own"]))
            if has and c.get("icon") and is_chrome(c["icon"]):
                has = False
            groups[c.get("cls") or ""].append((c, bool(has)))
        for cls, members in groups.items():
            n = sum(1 for _, h in members if h)
            nav = "navtab" in cls
            if not (nav or (len(members) >= 3 and n * 2 >= len(members))):
                continue
            for c, h in members:
                if not h and c.get("label") not in DEV_CONTROLS and not HIDDEN.match(clean(c.get("label"))):
                    findings.append(("ICO-M1", clean(c.get("label")) or "(no label)",
                                     f"no icon; {n} of {len(members)} controls like it have one ({cls or 'no class'})"))
    return base, labels, icons, findings


def audit_device(device, screens_filter):
    data = json.load(open(facts_path(device), encoding="utf-8"))
    per = collections.OrderedDict()
    dev_icons = {"by_src": collections.defaultdict(lambda: collections.defaultdict(set)),
                 "by_label": collections.defaultdict(lambda: collections.defaultdict(set))}
    has_roles = has_icons = False
    # GG-T3624: a screen whose png is gone is one the latest capture no longer takes.
    screens = {n: s for n, s in data.get("screens", {}).items()
               if not s.get("png") or os.path.exists(os.path.join(ROOT, s["png"]))}
    own = largest_icons(screens)
    for name, s in screens.items():
        if s.get("error") or "text" not in s:
            continue
        base = s.get("of") or re.sub(r"-p\d+$", "", name)
        if screens_filter and base not in screens_filter:
            continue
        has_icons = has_icons or s.get("icons") is not None
        has_roles = has_roles or any(i.get("cls") is not None for i in s["text"].get("items") or [])
        base, labels, icons, findings = audit_screen(name, s, dev_icons, own[base])
        e = per.setdefault(base, {"labels": [], "icons": [], "findings": [], "pages": 0, "png": None})
        e["pages"] += 1
        e["png"] = e["png"] or s.get("png")
        e["labels"] += labels
        e["icons"] += icons
        e["findings"] += findings
    # One concept, one icon: across every screen of this shape.
    for src, by in dev_icons["by_src"].items():
        # GG-T3611: a label that starts with another of the icon's labels says more about the same thing: a battle feed
        # row "Alchemist hit Knight" under the Alchemist's portrait, "Save as new" under Save.
        for lab in sorted(by, key=len, reverse=True):
            short = next((o for o in by if o != lab and lab.startswith(o + " ")), None)
            if short:
                by[short] |= by.pop(lab)
        if len(by) >= 2:
            names = sorted(by)
            for lab, where in by.items():
                for base in where:
                    per[base]["findings"].append(("ICO-D1", src, "stands for " + ", ".join(f"\"{n}\"" for n in names[:6])))
    for lab, by in dev_icons["by_label"].items():
        if len(by) >= 2:
            for src, where in by.items():
                for base in where:
                    per[base]["findings"].append(("ICO-X1", lab, "drawn with " + ", ".join(sorted(by)[:6])))
    return {"captured": data.get("captured"), "screens": per, "roles": has_roles, "icons": has_icons}


def merge(results):
    """Per screen, one row per label, icon and finding, with the shapes (indexes into the shapes list) that show it."""
    order, screens = [], {}
    for i, (device, shape, res) in enumerate(results):
        if not res:
            continue
        for base, e in res["screens"].items():
            if base not in screens:
                order.append(base)
                screens[base] = {"id": base, "shots": {}, "pages": 0, "labels": collections.OrderedDict(),
                                 "icons": collections.OrderedDict(), "findings": collections.OrderedDict()}
            sc = screens[base]
            sc["pages"] = max(sc["pages"], e["pages"])
            if e["png"]:
                sc["shots"][str(i)] = os.path.relpath(os.path.join(ROOT, e["png"]), OUT).replace("\\", "/")
            for lab in e["labels"]:
                row = sc["labels"].setdefault(lab["t"], {"t": lab["t"], "role": lab["role"], "min": lab["size"], "max": lab["size"],
                                                         "on": [], "rules": []})
                row["role"] = row["role"] or lab["role"]
                if lab["size"] is not None:
                    row["min"] = lab["size"] if row["min"] is None else min(row["min"], lab["size"])
                    row["max"] = lab["size"] if row["max"] is None else max(row["max"], lab["size"])
                if i not in row["on"]:
                    row["on"].append(i)
                row["rules"] = sorted(set(row["rules"]) | set(lab["rules"]))
            for ic in e["icons"]:
                row = sc["icons"].setdefault((ic["src"], ic["label"]), {"src": ic["src"], "label": ic["label"], "size": ic["size"], "on": []})
                if i not in row["on"]:
                    row["on"].append(i)
            for rule, subject, detail in e["findings"]:
                row = sc["findings"].setdefault((rule, subject), {"rule": rule, "subject": subject, "detail": detail, "on": []})
                if i not in row["on"]:
                    row["on"].append(i)
    out = []
    rank = {r[0]: n for n, r in enumerate(RULES)}
    for base in order:
        sc = screens[base]
        sc["labels"] = list(sc["labels"].values())
        sc["icons"] = list(sc["icons"].values())
        sc["findings"] = sorted(sc["findings"].values(), key=lambda f: (rank[f["rule"]], f["subject"]))
        out.append(sc)
    return out


def build(picked, screens_filter):
    results, shapes = [], []
    for device, shape in picked:
        res = audit_device(device, screens_filter) if os.path.exists(facts_path(device)) else None
        results.append((device, shape, res))
        shapes.append({"device": device, "shape": shape["id"] if shape else None, "label": shape["label"] if shape else device,
                       "captured": res["captured"] if res else None, "screens": len(res["screens"]) if res else 0,
                       "roles": bool(res and res["roles"]), "icons": bool(res and res["icons"])})
    screens = merge(results)
    by_rule = collections.Counter(f["rule"] for s in screens for f in s["findings"])
    for i, sh in enumerate(shapes):
        sh["labels"] = sum(1 for s in screens for lab in s["labels"] if i in lab["on"])
        sh["findings"] = sum(1 for s in screens for f in s["findings"] if i in f["on"])
    return {
        "generated": time.strftime("%Y-%m-%d"),
        "tool": "python tools/labelaudit.py",
        "source": "docs/design/ui-audit/captures/<device>/facts.json (tools/uiaudit.py, AutomationServer layout dump)",
        "rules": [{"id": r[0], "title": r[1], "severity": r[2], "ref": r[3], "needs": r[4], "count": by_rule.get(r[0], 0)} for r in RULES],
        "shapes": shapes,
        "screens": screens,
        "totals": {"screens": len(screens), "labels": sum(len(s["labels"]) for s in screens),
                   "icons": sum(len(s["icons"]) for s in screens), "findings": sum(len(s["findings"]) for s in screens)},
    }


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--device", default="shapes", help="shapes (default), all, a device id or a shape id (tools/devices.json)")
    ap.add_argument("--screens", help="comma-separated screen ids (default: every captured screen)")
    ap.add_argument("--capture", action="store_true", help="take the layout dump again first (tools/uiaudit.py, needs the dev player)")
    ap.add_argument("--dry-run", action="store_true", help="list what would be read and written; launch and write nothing")
    a = ap.parse_args()
    try:
        picked = pick_devices(a.device)
    except ValueError as e:
        ap.error(str(e))
    screens_filter = {s.strip() for s in a.screens.split(",") if s.strip()} if a.screens else None

    if a.dry_run:
        for device, shape in picked:
            p = facts_path(device)
            sid = shape["id"] if shape else "-"
            if a.capture:
                print(f"{sid:18} {device:18} capture: python tools/uiaudit.py --device {device}" + (f" --screens {a.screens}" if a.screens else ""))
            if not os.path.exists(p):
                print(f"{sid:18} {device:18} no capture" + ("" if a.capture else " (run with --capture, or tools/uiaudit.py)"))
                continue
            res = audit_device(device, screens_filter)
            n_lab = sum(len({lab['t'] for lab in e['labels']}) for e in res["screens"].values())
            n_find = sum(len({(f[0], f[1]) for f in e['findings']}) for e in res["screens"].values())
            print(f"{sid:18} {device:18} {os.path.relpath(p, ROOT)} captured {res['captured']}: {len(res['screens'])} screens, "
                  f"{n_lab} labels, {n_find} findings, classes {'yes' if res['roles'] else 'no'}, icons {'yes' if res['icons'] else 'no'}")
        for f in PAGE_FILES:
            verb = "write" if f == "data.js" else ("keep" if os.path.exists(os.path.join(OUT, f)) else "MISSING")
            print(f"{verb:8} {os.path.relpath(os.path.join(OUT, f), ROOT)}")
        return

    if a.capture:
        import uiaudit, harness, scenario
        others = harness._other_players()
        if others:
            sys.exit("a Convergence player is already running (" + ", ".join(f"PID {p}" for p, _ in others) + "); try again once it is closed.")
        scenario.ensure_build(False)
        items = uiaudit.plan(sorted(screens_filter) if screens_filter else None)
        for device, _ in picked:
            uiaudit.audit_device(device, items, 1.5, 8, full=not screens_filter)

    data = build(picked, screens_filter)
    os.makedirs(OUT, exist_ok=True)
    target = os.path.join(OUT, "data.js")
    with open(target, "w", encoding="utf-8", newline="\n") as f:
        f.write("// Generated by tools/labelaudit.py (GG-T2094). Do not edit by hand.\n")
        f.write("window.LABEL_AUDIT = " + json.dumps(data, ensure_ascii=False, separators=(",", ":")) + ";\n")
    t = data["totals"]
    print(f"wrote {os.path.relpath(target, ROOT)}: {len(data['shapes'])} shapes, {t['screens']} screens, {t['labels']} labels, "
          f"{t['icons']} icons, {t['findings']} findings")
    for r in data["rules"]:
        print(f"  {r['id']}  {r['count']:5}  {r['title']}")
    missing = [f for f in PAGE_FILES if not os.path.exists(os.path.join(OUT, f))]
    if missing:
        print("missing page files: " + ", ".join(missing))
    lacking = [s["device"] for s in data["shapes"] if s["captured"] and not (s["roles"] and s["icons"])]
    if lacking:
        print("captured before the dump carried classes and icons (LBL-C1, LBL-T2, ICO-M1, ICO-D1, ICO-X1 not run): " + ", ".join(lacking)
              + "\n  recapture with: python tools/labelaudit.py --capture")


if __name__ == "__main__":
    main()
