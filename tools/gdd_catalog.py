#!/usr/bin/env python3
"""The game design document's catalogues: every record the game ships, written as readable Markdown (docs/GDD.md).

    python tools/gdd_catalog.py            write docs/gdd/catalog/*.md and the Catalogues table of docs/GDD.md
    python tools/gdd_catalog.py --check    write nothing; exit 1 when any of those files is stale

MA:ARCH(GG-T3703 < GG-T3698) Catalogue generator
  Purpose:   a designer can rebuild any content record from its catalogue row, and a chapter can link here instead of
             copying numbers.
  Shape:     Content (the JSON files, Prose texts and code constants, joined) -> one render_* function per catalogue
             -> {path: text}, which main writes or compares.
  Flow:      content JSON + Content/Text + the constants in Core -> render -> docs/gdd/catalog/<name>.md
             -> the fenced table in docs/GDD.md -> data problems on stdout.
  Contracts: deterministic (no dates, no environment), UTF-8 with LF endings, standard library only.
             A number that lives in code is read out of the C# source, never copied here; a missing one stops the run.
             Recharge and Life cost are LifeRules.RechargeSeconds and LifeRules.LifeCostShare.
             A field with no column of its own is still printed under "Other rules", so new fields can't go missing.
             Data problems are reported and never change the exit code (ContentLoader.Validate is the gate).
  Files:     reads Assets/Convergence/Resources/Content, Core/Battle/BattleConfig.cs, Meta/Progression.cs;
             writes docs/gdd/catalog/*.md and docs/GDD.md between its two fences.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import struct
import sys
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CODE = os.path.join(ROOT, "Assets", "Convergence")
CONTENT = os.path.join(CODE, "Resources", "Content")
GDD = os.path.join(ROOT, "docs", "GDD.md")
CATALOG = "docs/gdd/catalog"
FENCE_START = "<!-- gdd_catalog:start (written by tools/gdd_catalog.py; do not edit by hand) -->"
FENCE_END = "<!-- gdd_catalog:end -->"

ELEMENTS = ["Physical", "Fire", "Ice", "Lightning", "Poison", "Holy", "Dark", "Arcane"]
STATS = [("STR", "Strength"), ("VIT", "Vitality"), ("AGI", "Agility"), ("SPD", "Speed"), ("INT", "Intelligence"), ("WIS", "Wisdom")]
SHOWN_LEVELS = (1, 10, 20, 40)
# Fields that only say how a record looks or sounds: art and effects have their own documents.
LOOKS = {"Icon", "CastVfx", "ProjectileVfx", "ImpactVfx", "LingerVfx", "Sfx", "Motion", "Intensity", "Projectile", "Portrait",
         "MalePortrait", "PortraitVariant", "ArtSource", "Crop", "Thumbnail", "Figure", "MaleThumbnail", "MaleFigure", "Color", "Glyph",
         "Letter", "Background", "Music"}


# ------------------------------------------------------------------------------------------------ content

def read_text(path):
    with open(path, encoding="utf-8-sig") as f:
        return f.read()


class Content:
    """Every content file the catalogues read, with the Prose words and the lore names filled in."""

    def __init__(self):
        words = {}
        for name in ("descriptions", "quests", "barks", "glossary"):
            words.update(json.loads(read_text(os.path.join(CONTENT, "Text", name + ".json")))["texts"])
        self.lore = self._lore_names(words)
        self.words = {key: entry.get("payload") or {} for key, entry in self._fill(words).items()}
        self.missing_words = []

        self.classes = self.load("classes")
        self.heroes = sorted((c for c in self.classes if c["Team"] == "Hero"), key=lambda c: (c["Name"], c["Id"]))
        self.foes = [c for c in self.classes if c["Team"] != "Hero"]
        self.abilities = self.load("abilities")
        self.items = self.load("items")
        self.stages = self.load("stages")
        self.buffs = self.load("buffs")
        self.quests = self.load("quests")
        self.traps = self.load("traps")
        self.pickups = self.load("pickups")
        self.rules = self.load("regionrules")
        self.campaign = self.load("campaign")
        self.encounters = self.load("encounters")
        self.recipes = self.load("recipes")
        self.drop_tables = self.load("droptables")
        self.settlements = self.load("settlements")
        self.dialogues = self.load("dialogues")
        self.passives = self.load("passives")["Passives"]
        self.duos = self.load("duos")
        self.elements = self.load("elements")
        self.families = self.load("families")
        self.factions = self.load("factions")
        self.mercenaries = self.load("mercenaries")
        self.bounties = self.load("bounties")
        self.requests = self.load("requests")
        self.banners = self.load("banners")
        self.armor_sets = self.load("armorsets")
        self.armor_enchants = self.load("armorenchants")
        self.enchants = self.load("enchants")
        self.meals = self.load("meals")
        self.attack_types = self.load("attacktypes")
        self.library = [b for name in self.load("battles/index") for b in self.load("battles/" + name)]

        self.by_id = {
            "class": index(self.classes), "ability": index(self.abilities), "item": index(self.items), "stage": index(self.stages),
            "buff": index(self.buffs), "quest": index(self.quests), "trap": index(self.traps), "pickup": index(self.pickups),
            "rule": index(self.rules), "encounter": index(self.encounters), "recipe": index(self.recipes),
            "table": index(self.drop_tables), "settlement": index(self.settlements), "dialogue": index(self.dialogues),
            "passive": index(self.passives), "theme": index(self.campaign["Themes"]),
        }

        config = read_text(os.path.join(CODE, "Core", "Battle", "BattleConfig.cs"))
        self.config = {name: constant(config, name) for name in (
            "SupportAbilityCurrencyFactor", "PassiveChargeLifeDivisor", "SkillRechargeBase", "SkillRechargePerTier", "SpellRechargeBase", "SpellRechargePerTier", "SpellLifeBase",
            "SpellLifePerTier", "SkillStartCharge", "HeroCastsPerBattle")}
        progression = read_text(os.path.join(CODE, "Meta", "Progression.cs"))
        self.unlock_levels = [int(n) for n in one_match(r"ActiveUnlockLevels = \{([^}]*)\}", progression).split(",")]
        self.starters = re.findall(r'"([^"]+)"', one_match(r"StartingRoster = \{([^}]*)\}", progression))
        formulas = read_text(os.path.join(CODE, "Core", "Rules", "Formulas.cs"))
        hp = re.search(r"MaxHp\(Stats s, int level\) => \(int\)Math\.Floor\((\d+)f \+ s\.Vitality \* (\d+)f \+ level \* (\d+)f\)", formulas)
        if not hp:
            sys.exit("gdd_catalog: Formulas.MaxHp no longer has the shape this tool reads")
        self.hp = tuple(int(n) for n in hp.groups())
        gear = read_text(os.path.join(CODE, "Core", "Content", "Models", "ItemDefs.cs"))
        self.gear_slots = re.findall(r"EquipmentSlot\.(\w+)", one_match(r"EquipmentSlot\[\] Active = \{([^}]*)\}", gear))
        self.default_uses = int(one_match(r"public int Uses = (\d+)", gear))

        self.owners = defaultdict(list)
        for c in self.classes:
            for a in dict.fromkeys(c["Abilities"] + ([c["ChargeAbility"]] if c.get("ChargeAbility") else [])):
                self.owners[a].append(c)

    def _lore_names(self, words):
        """Core's Lore.Terms: {Token} -> the friendly name in the ui:lore/<id> text."""
        source = read_text(os.path.join(CODE, "Core", "Content", "Lore.cs"))
        terms = re.findall(r'\("(\w+)", "(lore/[a-z0-9-]+)"\)', source)
        return {"{" + token + "}": words["ui:" + key]["payload"]["short"] for token, key in terms}

    def _fill(self, value):
        """Core's Lore.Fill over a parsed document."""
        if isinstance(value, str):
            for token, name in self.lore.items():
                value = value.replace(token, name)
            return value
        if isinstance(value, list):
            return [self._fill(v) for v in value]
        if isinstance(value, dict):
            return {k: self._fill(v) for k, v in value.items()}
        return value

    def load(self, name):
        return self._fill(json.loads(read_text(os.path.join(CONTENT, *name.split("/")) + ".json")))

    def word(self, key, field="short"):
        """A Prose text as ProseText.Join reads it; a gap shows the game's own placeholder and is reported."""
        text = self.words.get(key, {}).get(field)
        if not text:
            self.missing_words.append(f"{key} has no '{field}'")
            return f"(missing text: {key})"
        return text

    def ref(self, kind, key):
        """Name and id of another record, so a reader sees the name and a rebuild has the id."""
        if key is None:
            return "none"
        row = self.by_id[kind].get(key)
        if row is None:
            return f"`{key}` (missing)"
        name = self.word("rule:" + key, "name") if kind == "rule" else row.get("Name") or row.get("Title")
        return f"{name} `{key}`" if name else f"`{key}`"

    def refs(self, kind, keys):
        return ", ".join(self.ref(kind, k) for k in keys) or "none"


def index(rows):
    return {r["Id"]: r for r in rows}


def one_match(pattern, text):
    found = re.search(pattern, text)
    if not found:
        sys.exit(f"gdd_catalog: the source no longer matches {pattern}")
    return found.group(1)


def constant(source, name):
    return float(one_match(r"public (?:static|const) (?:float|int) " + name + r" = ([\d.]+)f?;", source))


# ------------------------------------------------------------------------------------------------ Core's rules

def tier(ability):
    """LifeRules.Tier: AbilityCurrencyCost, 0 reading as 1, clamped 1 to 3."""
    return max(1, min(3, ability.get("AbilityCurrencyCost") or 0))


def recharge_seconds(content, ability):
    """LifeRules.RechargeSeconds: the row's own seconds, else base + per-tier x P rounded to 5 s."""
    if (ability.get("RechargeSeconds") or 0) > 0:
        return ability["RechargeSeconds"]
    kind = "Spell" if ability["Kind"] == "Spell" else "Skill"
    seconds = content.config[kind + "RechargeBase"] + content.config[kind + "RechargePerTier"] * tier(ability)
    return max(5.0, round(seconds / 5) * 5.0)


def life_cost_share(content, ability):
    """LifeRules.LifeCostShare: the row's own share of max Life, else base + per-tier x P."""
    if (ability.get("LifeCost") or 0) > 0:
        return ability["LifeCost"]
    return content.config["SpellLifeBase"] + content.config["SpellLifePerTier"] * tier(ability)


def is_active(ability):
    return ability is not None and ability["Kind"] in ("Skill", "Spell")


def actives(content, hero):
    """Progression.RosterActives: the class's Skill and Spell entries, in order."""
    found = (content.by_id["ability"].get(a) for a in dict.fromkeys(hero["Abilities"]))
    return [a for a in found if is_active(a)]


def unlock_level(content, position):
    return content.unlock_levels[min(position, len(content.unlock_levels) - 1)]


def float32(value):
    return struct.unpack("f", struct.pack("f", value))[0]


def stats_at(unit, level):
    """Formulas' stats at a level: base, plus growth each level past 1, plus the milestone at its own level, then floored."""
    milestones = {m["Level"]: m["Growth"] for m in unit.get("Milestones") or []}
    totals = {}
    for _, name in STATS:
        value = float32(unit["BaseStats"].get(name, 0))
        for reached in range(2, level + 1):
            value = float32(value + float32(unit["Growth"].get(name, 0)))
            if reached in milestones:
                value = float32(value + float32(milestones[reached].get(name, 0)))
        totals[name] = int(value // 1)
    return totals


def max_life(content, unit, level):
    base, per_vitality, per_level = content.hp
    return base + stats_at(unit, level)["Vitality"] * per_vitality + level * per_level


def enemy_family(class_id):
    """AttackTypeSheet.Family: the class id without its variant number."""
    return class_id.rstrip("0123456789")


# ------------------------------------------------------------------------------------------------ words and Markdown

def number(value):
    return f"{value:.4f}".rstrip("0").rstrip(".") if isinstance(value, float) else str(value)


def percent(share):
    return number(round(share * 100.0, 2)) + "%"


def signed(value):
    return ("+" if value > 0 else "") + number(value)


def words(name):
    """PascalCase field or enum name -> lower-case words; anything else is an id and stays as it is."""
    if not re.fullmatch(r"(?:[A-Z]+[a-z0-9]*)+", name):
        return name
    return re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", name).lower()


def is_default(key, value):
    return value in (None, "", [], {}) or value is False or (value == 0 and value is not True) or (key.endswith("Multiplier") and value == 1)


def describe(value):
    """Any leftover value in readable form: a rule effect reads "mark tiles (area self, state slime)"."""
    if isinstance(value, bool):
        return "yes" if value else "no"
    if isinstance(value, (int, float)):
        return number(value)
    if isinstance(value, str):
        text = words(value)
        return text if text != value or " " in value else f"`{value}`"
    if isinstance(value, list):
        return "; ".join(describe(v) for v in value)
    lead = next((k for k in ("Kind", "On") if k in value), None)
    rest = fields(value, skip={lead} if lead else ())
    if not lead:
        return rest
    head = words(value[lead])
    return f"{head} ({rest})" if rest else head


def fields(row, skip=()):
    """Every set field of a row that isn't in skip and isn't about looks, so nothing a record says is left out."""
    parts = []
    for key, value in row.items():
        if key in skip or key in LOOKS or is_default(key, value):
            continue
        if value is True:
            parts.append(words(key))
        elif isinstance(value, (list, dict)):
            parts.append(f"{words(key)} [{describe(value)}]")
        else:
            parts.append(f"{words(key)} {describe(value)}")
    return ", ".join(parts)


def plain(text):
    """Player text without the [keyword] marks, on one line."""
    return " ".join(re.sub(r"\[([^\]|]+)(?:\|[^\]]*)?\]", r"\1", text or "").split())


def table(headers, rows):
    def line(cells):
        return "| " + " | ".join(str(c).replace("|", "\\|").replace("\n", " ") for c in cells) + " |"
    return [line(headers), "|" + "---|" * len(headers), *(line(r) for r in rows), ""]


def bullets(pairs):
    """(label, text) lines; one with no text is dropped."""
    return [f"- **{label}:** {text}" for label, text in pairs if text] + [""]


def heading(level, name, key):
    return ["#" * level + f" {name} `{key}`", ""]


def page(title, intro, lines):
    head = [
        f"# {title}", "",
        "<!-- Generated by tools/gdd_catalog.py from Assets/Convergence/Resources/Content. Do not edit by hand:",
        "     change the content, then run `python tools/gdd_catalog.py`. -->", "",
        "> Part of the [game design document](../../GDD.md). Names are what the player reads; `ids` are the content keys.", "",
        intro, "",
    ]
    return "\n".join(head + lines).rstrip() + "\n"


def stat_cells(stats, form=number):
    return [form(stats.get(name, 0)) for _, name in STATS]


def stat_bonus(stats):
    short = dict((name, abbrev) for abbrev, name in STATS)
    return ", ".join(f"{signed(v)} {short.get(k, 'LCK' if k == 'Luck' else k)}" for k, v in (stats or {}).items() if v)


def resistances(unit):
    """The multiplier each element's damage takes: 0 immune, under 1 resists, over 1 weak."""
    parts = []
    for element, value in (unit.get("Resistances") or {}).items():
        kind = "immune" if value == 0 else "absorbs" if value < 0 else "resists" if value < 1 else "weak" if value > 1 else "normal"
        parts.append(f"{element} x{number(value)} ({kind})")
    return ", ".join(parts)


def support_text(support):
    if not support:
        return "Strike at 50% (the default)"
    label = support.get("Label")
    text = f"{words(support.get('Effect', 'Strike'))}, " + fields(support, skip={"Effect", "Label"})
    return f"{label}: {text}" if label else text


def plates(unit):
    return ", ".join(f"{p['Side'].lower()} {p.get('Pips', 0)} pips{' (unyielding)' if p.get('Unyielding') else ''}" for p in unit.get("Plates") or [])


# ------------------------------------------------------------------------------------------------ heroes

def trigger_text(trigger):
    if not trigger:
        return ""
    return words(trigger["Kind"]) + (f" `{trigger['Id']}`" if trigger.get("Id") else "")


def joining(content):
    """hero id -> every route the content or code gives it into the party."""
    routes = defaultdict(list)
    for hero in content.starters:
        routes[hero].append("in the starting party")
    for d in content.dialogues:
        for node in d.get("Nodes") or []:
            effects = list(node.get("Effects") or [])
            for choice in node.get("Choices") or []:
                effects += choice.get("Effects") or []
            for e in effects:
                if e["Type"] in ("JoinHero", "RecruitHero") and e.get("Id"):
                    how = "joins" if e["Type"] == "JoinHero" else "is recruited"
                    routes[e["Id"]].append(f"{how} in the dialogue \"{d.get('Title')}\" `{d['Id']}` ({trigger_text(d.get('Trigger'))})")
    for s in content.stages:
        for n, wave in enumerate(s["Waves"], 1):
            for g in wave.get("Guests") or []:
                routes[g["Class"]].append(f"guest in {s['Name']} `{s['Id']}` wave {n}; joins when standing at the victory")
            for r in wave.get("Recruitables") or []:
                routes[r["Class"]].append(f"recruitable in {s['Name']} `{s['Id']}` wave {n} ({fields(r, skip={'Class', 'Level', 'X', 'Y'})})")
    for q in content.quests:
        if q.get("RewardHero"):
            routes[q["RewardHero"]].append(f"reward of the quest {q['Name']} `{q['Id']}`")
    for r in content.requests:
        routes[r["Hero"]].append(f"request `{r['Id']}` on the road at `{r['Entry']}`: bring {content.ref('item', r['Item'])} from `{r['Source']}`")
    for m in content.mercenaries:
        routes[m["Class"]].append(f"mercenary, {m['Rate']} gold a battle for {', '.join(map(str, m['Terms']))} battles, temperament {m['Temperament'].lower()}")
    for h in content.heroes:
        if h["Acquire"] == "Wanderer":
            routes[h["Id"]].append("wanderer met on the road")
        elif h["Acquire"] == "Summon":
            routes[h["Id"]].append("Summon Circle pool")
        elif h["Acquire"] == "CampNpc":
            routes[h["Id"]].append("a Camp keeper wears this face, so no recruit pool offers it")
    return routes


def render_heroes(content):
    routes = joining(content)
    factions = defaultdict(list)
    for f in content.factions:
        for h in f["Heroes"]:
            factions[h].append(f["Name"])
    base, per_vitality, per_level = content.hp
    lines = ["## Roster", ""]
    lines += table(["Hero", "Id", "Role", "Family", "Joins as", "Life Lv 1", *[s for s, _ in STATS], "Move", "Reach"], [
        [h["Name"], f"`{h['Id']}`", h.get("Role"), h.get("Family"), h["Acquire"], max_life(content, h, 1), *stat_cells(h["BaseStats"]),
         h["MoveRange"], h.get("AttackRange", 1)] for h in content.heroes])
    lines += ["## Families", "", "The family ring decides which stat a family leans from and to.", ""]
    lines += table(["Ring", "Family", "Stats", "Theme"], [[f["Ring"], f"{f['Name']} `{f['Id']}`", f"{f['From']} to {f['To']}", f["Theme"]]
                                                      for f in sorted(content.families, key=lambda f: f["Ring"])])
    for h in content.heroes:
        lines += heading(2, h["Name"], h["Id"])
        lines += [f"> {plain(h.get('Card'))}", "", plain(content.word("class:" + h["Id"])), ""]
        rows = [["Growth per level", "", *stat_cells(h["Growth"])]]
        for m in h.get("Milestones") or []:
            rows.append([f"Extra at Lv {m['Level']}", "", *stat_cells(m["Growth"])])
        for level in SHOWN_LEVELS:
            rows.append([f"Total at Lv {level}", max_life(content, h, level), *stat_cells(stats_at(h, level))])
        lines += table(["", "Life", *[s for s, _ in STATS]], rows)
        rows = []
        for n, a in enumerate(actives(content, h)):
            rows.append([unlock_level(content, n), f"{a['Name']} `{a['Id']}`", a["Kind"], tier(a), f"{number(recharge_seconds(content, a))} s",
                         percent(life_cost_share(content, a)) if a["Kind"] == "Spell" else "-", plain(a["Description"])])
        lines += table(["Lv", "Active", "Kind", "Tier", "Recharge", "Life", "What it does"], rows)
        kit = [a for a in h["Abilities"] if not is_active(content.by_id["ability"].get(a))]
        loadout = [content.ref("item", s[5:]) if s and s.startswith("item:") else content.ref("ability", s) for s in h["DefaultLoadout"]]
        lines += bullets([
            ("Support", support_text(h.get("Support"))),
            ("Supporter passives", ", ".join(f"{content.word('ui:passive/' + p + '/name')} `{p}`" for p in h.get("Passives") or [])),
            ("Kit passives", ", ".join(content.ref("ability", a) for a in kit)),
            ("Starting bar", ", ".join(loadout)),
            ("Resistances", resistances(h)),
            ("Element", h.get("Element")),
            ("Weapons and armor", ", ".join(h.get("WeaponProficiencies") or ["Simple"]) + f" weapons; armor up to {h.get('ArmorProficiency', 'Medium')}"),
            ("Tags", ", ".join(h["Tags"])),
            ("Factions", ", ".join(factions[h["Id"]])),
            ("Stat recipe", ", ".join(f"{k} {v}" for k, v in (h.get("Recipe") or {}).items())),
            ("Joins", f"{h['Acquire']}: " + ("; ".join(routes[h["Id"]]) or "no route found in content")),
            ("Other rules", fields(h, skip={
                "Id", "Name", "Team", "Acquire", "Tags", "Card", "BaseStats", "Growth", "Recipe", "Milestones", "Resistances", "Abilities",
                "DefaultLoadout", "MoveRange", "Role", "Support", "Passives", "Family", "WeaponProficiencies", "ArmorProficiency", "AttackRange",
                "Element", "Footprint", "XpReward", "ChargeShape"})),
        ])
    levels = ", ".join(map(str, content.unlock_levels))
    intro = (f"Every playable hero. A hero learns its four actives at levels {levels} (`Progression.ActiveUnlockLevels`). Life is "
             f"{base} + {per_vitality} x VIT + {per_level} x level (`Formulas.MaxHp`); totals are before gear, meals and bonds. Milestone "
             "growth is added once, at its level. Reach is how many tiles away a hero can strike.")
    return page("Heroes", intro, lines), f"{len(content.heroes)} heroes"


# ------------------------------------------------------------------------------------------------ abilities and passives

ABILITY_SHOWN = {
    "Id", "PowerStat", "Name", "Description", "Kind", "Requires", "AbilityCurrencyCost", "RechargeSeconds", "LifeCost", "Shape", "Radius", "Mode",
    "Filter", "DamageType", "BaseDamage", "BaseHeal", "ApplyBuff", "ApplyBuffChance", "Hits", "CastTime", "CooldownTurns", "MaxRange", "Trigger",
    "ElementVariants", "Cost"}


def owner_text(content, ability):
    parts = []
    foes = Counter()
    for c in content.owners[ability["Id"]]:
        if c["Team"] == "Hero":
            roster = [a["Id"] for a in actives(content, c)]
            level = f" (Lv {unlock_level(content, roster.index(ability['Id']))})" if ability["Id"] in roster else ""
            parts.append(f"{c['Name']}{level}")
        else:
            foes[c["Name"]] += 1
    parts += [name if n == 1 else f"{name} x{n}" for name, n in foes.items()]
    return ", ".join(parts)


def ability_entry(content, a, level=3):
    lines = heading(level, a["Name"], a["Id"]) + [f"> {plain(a['Description'])}", ""]
    active = is_active(a)
    price = []
    if active:
        price.append(f"tier {tier(a)}")
        price.append(f"recharge {number(recharge_seconds(content, a))} s" + ("" if a.get("RechargeSeconds") else " (from tier)"))
        if a["Kind"] == "Spell":
            price.append(f"{percent(life_cost_share(content, a))} of max Life" + ("" if a.get("LifeCost") else " (from tier)"))
        elif a.get("LifeCost"):
            price.append(f"gives {percent(a['LifeCost'])} of the caster's max Life")
    if a.get("CastTime"):
        price.append(f"cast time {number(a['CastTime'])}")
    target = f"{words(a.get('Shape', 'SingleActor'))}, {words(a.get('Filter', 'EnemyOnly'))}, {words(a.get('Mode', 'PickActor'))}"
    if a.get("Radius"):
        target += f", radius {a['Radius']}"
    if a.get("MaxRange"):
        target += f", range {a['MaxRange']}"
    amount = []
    if a.get("BaseDamage"):
        hits = f" x {a['Hits']} hits" if (a.get("Hits") or 1) > 1 else ""
        amount.append(f"{a['BaseDamage']} {a.get('DamageType', 'Arcane')} damage{hits}")
    if a.get("BaseHeal"):
        amount.append(f"heals {a['BaseHeal']}")
    if amount:
        amount.append("scales with " + (a.get("PowerStat") or ("STR" if a.get("DamageType") == "Physical" else "INT")))
    chance = a.get("ApplyBuffChance", 1)
    status = f"`{a['ApplyBuff']}`" + ("" if chance == 1 else f", {percent(chance)} chance") if a.get("ApplyBuff") else ""
    variants = "; ".join(f"{element}: {fields(v, skip={'Description'})}" for element, v in (a.get("ElementVariants") or {}).items())
    return lines + bullets([
        ("Owner", owner_text(content, a)),
        ("Kind", a["Kind"]),
        ("Cost", ", ".join(price)),
        ("Trigger", describe(a["Trigger"]) if a.get("Trigger") else ""),
        ("Target", target if active or a["Kind"] == "Item" else ""),
        ("Effect", ", ".join(amount)),
        ("Status", status),
        ("Requires", ", ".join(f"{k} {number(v)}" for k, v in (a.get("Requires") or {}).items() if v)),
        ("By element", variants),
        ("Other rules", fields(a, skip=ABILITY_SHOWN)),
    ])


def render_abilities(content):
    shown = [a for a in content.abilities if a["Kind"] not in ("Passive", "Reactive")]
    by_name = sorted(shown, key=lambda a: (a["Name"], a["Id"]))
    lines, placed = ["## Hero actives", "", "Grouped by the hero who owns them, in the order the hero learns them.", ""], set()
    for h in content.heroes:
        lines += heading(3, h["Name"], h["Id"])
        for a in actives(content, h):
            lines += ability_entry(content, a, 4)
            placed.add(a["Id"])
    foe = [a for a in by_name if a["Id"] not in placed and content.owners[a["Id"]]]
    items = [a for a in by_name if a["Kind"] == "Item"]
    spare = [a for a in by_name if a["Id"] not in placed and not content.owners[a["Id"]] and a["Kind"] != "Item"]
    for title, note, group in (
            ("Foe abilities", "Used by foes and by no hero.", foe),
            ("Item casts", "What a used item does when it needs an ability to do it.", items),
            ("On no class's list", "No class lists these. A tome, an item, a bond or code may still use one.", spare)):
        lines += [f"## {title}", "", note, ""]
        for a in group:
            lines += ability_entry(content, a)
    c = content.config
    intro = (
        "Every skill, spell and item cast. Passive and reactive abilities are in [passives](passives.md). A skill recharges in "
        f"{number(c['SkillRechargeBase'])} + {number(c['SkillRechargePerTier'])} x tier seconds of battle time and a spell in "
        f"{number(c['SpellRechargeBase'])} + {number(c['SpellRechargePerTier'])} x tier, rounded to 5; a spell also costs "
        f"{percent(c['SpellLifeBase'])} + {percent(c['SpellLifePerTier'])} x tier of its caster's max Life. A row's own value wins over the "
        "formula (`LifeRules`, `BattleConfig`); \"from tier\" marks a derived one. Every ability starts a battle "
        f"{percent(c['SkillStartCharge'])} charged, and a hero casts at most {number(c['HeroCastsPerBattle'])} times a battle. "
        "An ability with no damage or healing number works through its status and rules. `Cost` and `CooldownTurns` are left out: they "
        "belong to the switched-off team bar.")
    spells = Counter(a["Kind"] for a in shown)
    return page("Abilities", intro, lines), f"{spells['Skill']} skills, {spells['Spell']} spells, {spells['Item']} item casts"


def render_passives(content):
    holders = defaultdict(list)
    for h in content.heroes:
        for p in h.get("Passives") or []:
            holders[p].append(h["Name"])
    lines = ["## Supporter passives", "", "What a hero adds to a pincer it supports. A class carries one or two.", ""]
    for p in content.passives:
        key = "ui:passive/" + p["Id"]
        support = p["Support"]
        life = "-life" if support["Effect"] == "AbilityCurrency" else ""  # PassiveText: the line while the team bar is off (GG-T3722)
        rule = content.word(f"ui:passive/rule/{support['Effect'].lower()}{life}")
        amount = support.get("Magnitude", 0.5)
        c = content.config
        shown = (number(amount * 100) if support["Effect"] == "ExtraStrike"
                 else number(amount * c["SupportAbilityCurrencyFactor"] / c["PassiveChargeLifeDivisor"] * 100) + "%" if life else number(amount))
        lines += heading(3, content.word(key + "/name"), p["Id"])
        lines += bullets([
            ("Rule", plain(rule.replace("{n}", shown).replace("{buff}", f"`{support.get('Buff')}`"))),
            ("Good against", plain(content.word(key + "/tip" + life))),
            ("Counters", ", ".join(p.get("Counters") or [])),
            ("Support", support_text(support)),
            ("Heroes", ", ".join(holders[p["Id"]]) or "none"),
        ])
    lines += ["## Duo supports", "", "Replace the plain support when both heroes are in the pincer and their bond has reached the tier.", ""]
    lines += table(["Duo", "Heroes", "Bond tier", "Support", "What it says"], [
        [f"{content.word('duo:' + d['Id'], 'name')} `{d['Id']}`", content.refs("class", d["Pair"]), d["Tier"], support_text(d["Support"]),
         plain(content.word("duo:" + d["Id"]))] for d in content.duos])
    count = Counter()
    for kind, note in (("Passive", "Always on, or on a trigger the owner causes."), ("Reactive", "Answer something that happens to the owner.")):
        group = sorted((a for a in content.abilities if a["Kind"] == kind), key=lambda a: (a["Name"], a["Id"]))
        count[kind] = len(group)
        lines += [f"## {kind} abilities", "", note, ""]
        for a in group:
            lines += ability_entry(content, a)
    intro = "Everything that works without being cast: supporter passives, Duo supports, and the passive and reactive abilities of heroes and foes."
    return page("Passives", intro, lines), (f"{len(content.passives)} supporter passives, {len(content.duos)} Duos, "
                                            f"{count['Passive']} passive and {count['Reactive']} reactive abilities")


# ------------------------------------------------------------------------------------------------ enemies

FOE_SHOWN = {
    "Id", "Name", "Team", "Tags", "Card", "BaseStats", "Growth", "Milestones", "Resistances", "Abilities", "DefaultLoadout", "DropTable", "MoveRange",
    "XpReward", "BossPhases", "ChargeAbility", "ChargeShape", "Targeting", "Brain", "Support", "Footprint", "AttackRange", "Element", "Plates",
    "ImmuneBuffs", "RuleImmune", "OnHitBuff", "OnHitChance", "OnHitTurns", "Remains"}


def on_hit(foe):
    if not foe.get("OnHitBuff"):
        return ""
    turns = f" for {foe['OnHitTurns']} turns" if foe.get("OnHitTurns") else ""
    return f"`{foe['OnHitBuff']}`, {percent(foe.get('OnHitChance', 0))} chance{turns}"


def foe_entry(content, foe):
    lines = heading(3, foe["Name"], foe["Id"]) + [f"> {plain(foe.get('Card'))}", "", plain(content.word("class:" + foe["Id"])), ""]
    charge = f"{content.ref('ability', foe['ChargeAbility'])}, {words(foe.get('ChargeShape', 'Single'))}" if foe.get("ChargeAbility") else ""
    size = foe["Footprint"]
    lines += bullets([
        ("Acts", f"brain {words(foe.get('Brain', 'Hunter'))}, targets {words(foe.get('Targeting', 'Auto'))}"),
        ("Size", f"{size['W']} x {size['H']} tiles" if (size["W"], size["H"]) != (1, 1) else ""),
        ("Abilities", ", ".join(content.ref("ability", a) for a in foe["Abilities"])),
        ("Charged move", charge),
        ("On hit", on_hit(foe)),
        ("Element", foe.get("Element")),
        ("Resistances", resistances(foe)),
        ("Immune to", ", ".join(f"`{b}`" for b in (foe.get("ImmuneBuffs") or []) + (foe.get("RuleImmune") or []))),
        ("Plates", plates(foe)),
        ("Support", support_text(foe["Support"]) if foe.get("Support") else ""),
        ("Tags", ", ".join(foe["Tags"])),
        ("Drops", f"[`{foe['DropTable']}`](items.md#drop-tables)" if foe.get("DropTable") else ""),
        ("Leaves", content.ref("class", foe["Remains"]) if foe.get("Remains") else ""),
        ("Other rules", fields(foe, skip=FOE_SHOWN)),
    ])
    if foe["BossPhases"]:
        lines += table(["Phase", "From Life at or under", "On entering", "Prefers its charged move", "Says"], [
            [n + 1, percent(p["HpThreshold"]), content.ref("ability", p["OnEnterAbility"]) if p.get("OnEnterAbility") else "-",
             "yes" if p.get("PrefersCharge") else "no", " ".join(content.words.get(f"bark:bossphase/{foe['Id']}/{n}", {}).get("lines", [])[:1])]
            for n, p in enumerate(foe["BossPhases"])])
    return lines


def render_enemies(content):
    groups = defaultdict(list)
    for foe in content.foes:
        groups[enemy_family(foe["Id"])].append(foe)
    names = {family: Counter(f["Name"] for f in foes).most_common(1)[0][0] for family, foes in groups.items()}
    order = sorted(groups, key=lambda family: (names[family], family))
    bosses = [f for f in content.foes if f["BossPhases"]]
    lines = ["## Bosses", "", "Foes with phases; each is described under its family.", ""]
    lines += table(["Boss", "Life Lv 1", "Phases", "Tags"], [[f"{f['Name']} `{f['Id']}`", max_life(content, f, 1), len(f["BossPhases"]), ", ".join(f["Tags"])]
                                                           for f in sorted(bosses, key=lambda f: f["Name"])])
    for family in order:
        foes = sorted(groups[family], key=lambda f: f["Id"])
        lines += heading(2, names[family], family)
        attack = content.attack_types["Enemies"].get(family)
        lines += [f"{len(foes)} {'foe' if len(foes) == 1 else 'foes'}. Attack type: {attack or content.attack_types['Default'] + ' (the default)'}.", ""]
        lines += table(["Foe", "Life Lv 1", *[s for s, _ in STATS], "Move", "Reach", "XP"], [
            [f"{f['Name']} `{f['Id']}`", max_life(content, f, 1),
             *[f"{number(f['BaseStats'].get(n, 0))} {signed(f['Growth'].get(n, 0))}" for _, n in STATS],
             f["MoveRange"], f.get("AttackRange", 1), f.get("XpReward", 10)] for f in foes])
        for f in foes:
            lines += foe_entry(content, f)
    intro = ("Every enemy class, grouped by family (the id without its variant number). A stat reads base at level 1, then growth per level. "
             "Life at level 1 is before the difficulty dial. A resistance is the multiplier on that element's damage: 0 is immune, "
             "under 1 resists, over 1 is a weakness; an element not listed is x1.")
    return page("Enemies", intro, lines), f"{len(content.foes)} foes in {len(groups)} families, {len(bosses)} bosses"


# ------------------------------------------------------------------------------------------------ items

ITEM_SHOWN = {"Id", "Name", "Type", "Rarity", "Slot", "WeaponType", "WeaponClass", "ArmorWeight", "BaseCost", "SellValue", "MaxStack", "Stats",
              "Resistances", "PassiveName", "PassiveDescription", "SoldByVendor", "ShopTier", "Uses", "Durability"}


def recipe_text(content, r):
    parts = [f"{i.get('Count', 1)} {content.ref('item', i['Item'])}" for i in r["Inputs"]]
    if r.get("BaseItem"):
        parts.insert(0, content.ref("item", r["BaseItem"]))
    if r.get("Gold"):
        parts.append(f"{r['Gold']} gold")
    rest = fields(r, skip={"Id", "Station", "Inputs", "Gold", "BaseItem", "Result", "ResultCount", "Tier"})
    count = f" makes {r['ResultCount']}" if r.get("ResultCount", 1) > 1 else ""
    return f"{r['Station']} tier {r.get('Tier', 1)}{count}: {' + '.join(parts)}" + (f" ({rest})" if rest else "")


def item_sources(content):
    """item id -> where a player gets it, drops aside (the drop tables list those)."""
    found = defaultdict(list)
    for i in content.items:
        if i.get("SoldByVendor"):
            found[i["Id"]].append("shop" + (f" tier {i['ShopTier']}" if i.get("ShopTier") else ""))
    for r in content.recipes:
        found[r["Result"]].append(recipe_text(content, r))
    for s in content.settlements:
        for v in s["Vendors"]:
            for i in v["Inventory"]:
                found[i].append(f"{content.word(v['Name'], 'name')} in {content.word('settlement:' + s['Id'], 'name')}")
        for station, items in (s.get("Restock") or {}).items():
            for i in items:
                found[i].append(f"{content.word('settlement:' + s['Id'], 'name')} {station} restock")
    for q in content.quests:
        if q.get("RewardItem"):
            found[q["RewardItem"]].append(f"quest {q['Name']}")
    for b in content.bounties:
        if b.get("RewardItem"):
            found[b["RewardItem"]].append(f"bounty {b['Name']}")
    for t in content.campaign["Themes"]:
        if t.get("MilestoneReward"):
            found[t["MilestoneReward"]].append(f"first clear of {t['Name']}")
    tables = defaultdict(list)
    for d in content.drop_tables:
        for e in d["Entries"]:
            tables[e["Item"]].append(d["Id"])
    for item, ids in tables.items():
        found[item].append("drops from " + ", ".join(f"`{t}`" for t in dict.fromkeys(ids)))
    return found


def item_effects(i):
    parts = [stat_bonus(i.get("Stats"))]
    if i.get("Resistances"):
        parts.append(resistances(i))
    parts.append(fields(i, skip=ITEM_SHOWN))
    return ", ".join(p for p in parts if p)


def render_items(content):
    sources = item_sources(content)
    equipment = [i for i in content.items if i["Type"] == "Equipment"]
    live = [i for i in equipment if i["Slot"] in content.gear_slots]
    retired = [i for i in equipment if i["Slot"] not in content.gear_slots]
    lines = []

    def entry(i, facts):
        return heading(3, i["Name"], i["Id"]) + [f"> {plain(content.word('item:' + i['Id']))}", ""] + bullets([
            *facts,
            ("Effect", item_effects(i)),
            ("Passive", f"{i['PassiveName']}: {plain(i.get('PassiveDescription'))}" if i.get("PassiveName") else ""),
            ("Price", price(i)),
            ("From", "; ".join(sources[i["Id"]]) or "nothing hands it out"),
        ])

    def price(i):
        sell = i["SellValue"] if i.get("SellValue", -1) >= 0 else max(1, i["BaseCost"] // 2)
        return f"{i['BaseCost']} gold, sells for {sell}"

    for slot in content.gear_slots:
        group = [i for i in live if i["Slot"] == slot]
        lines += [f"## Gear: {slot} ({len(group)})", ""]
        for i in group:
            lines += entry(i, [("Kind", f"{i['Rarity']}, {i.get('ArmorWeight', 'Light').lower()} armor"),
                               ("Durability", str(i["Durability"]) if i.get("Durability") else "")])
    for kind, title in (("Consumable", "Consumables"), ("Tome", "Tomes"), ("Chest", "Chests"), ("RecipeScroll", "Recipe scrolls"),
                        ("QuestItem", "Quest items"), ("CraftingMaterial", "Crafting materials")):
        group = [i for i in content.items if i["Type"] == kind]
        if not group:
            continue
        lines += [f"## {title} ({len(group)})", ""]
        for i in group:
            stack = f"a stack holds {i.get('Uses', content.default_uses)} uses" if kind == "Consumable" else ""
            lines += entry(i, [("Kind", ", ".join(p for p in (i["Rarity"], stack) if p))])
    lines += [f"## Armor sets ({len(content.armor_sets)})", ""]
    for s in content.armor_sets:
        lines += heading(3, s["Name"], s["Id"]) + [f"> {plain(content.word('armorset:' + s['Id']))}", ""]
        rows = [("Weight and level", f"{s['Weight']}, level {s['Level']}"), ("Pieces", content.refs("item", s["Pieces"]))]
        for b in s["Bonuses"]:
            bonus = ", ".join(p for p in (stat_bonus(b.get("Stats")), resistances(b), fields(b, skip={"Pieces", "Stats", "Resistances"})) if p)
            rows.append((f"{b['Pieces']} pieces", bonus))
        lines += bullets(rows)
    lines += ["## Armor enchants", ""]
    lines += table(["Enchant", "Grants", "Inputs", "Gold", "Tier"], [
        [f"{e['Name']} `{e['Id']}`", content.ref("ability", e["Passive"]),
         ", ".join(f"{i['Count']} {content.ref('item', i['Item'])}" for i in e["Inputs"]), e["Gold"], e["Tier"]] for e in content.armor_enchants])
    lines += ["## Weapon enchants", "", "Work on weapon-slot gear, which is retired.", ""]
    lines += table(["Enchant", "Element", "Essence", "Arcane dust", "Gold", "Bonus"], [
        [f"{e['Name']} `{e['Id']}`", e["Element"], content.ref("item", e["Essence"]), e["ArcaneDust"], e["Gold"], stat_bonus(e["Bonus"])] for e in content.enchants])
    lines += ["## Camp meals", ""]
    lines += table(["Meal", "Effect"], [[f"{m['Name']} `{m['Id']}`", m["Effect"]] for m in content.meals])
    lines += ["## Drop tables", "", "Each entry rolls on its own.", ""]
    lines += table(["Table", "Coins", "Entries"], [
        [f"`{d['Id']}`", f"{d.get('CoinsMin', 0)} to {d['CoinsMax']}" if d.get("CoinsMax") else "-",
         "; ".join(f"{content.ref('item', e['Item'])} {percent(e['Chance'])}" + (f" x{e.get('Min', 1)}-{e['Max']}" if e.get("Max", 1) > 1 else "")
                   for e in d["Entries"])] for d in content.drop_tables])
    lines += [f"## Retired gear ({len(retired)})", "",
              f"A hero wears {', '.join(content.gear_slots)} (`GearSlots.Active`). Gear for any other slot can't be equipped or handed out and sells at its "
              "full base cost; the rows stay so old saves load. Their recipes aren't listed.", ""]
    lines += table(["Item", "Slot", "Type", "Rarity", "Cost", "Effect", "Passive"], [
        [f"{i['Name']} `{i['Id']}`", i["Slot"], " ".join(p for p in (i.get("WeaponClass"), i.get("WeaponType")) if p), i["Rarity"], i["BaseCost"], item_effects(i),
         plain(i.get("PassiveDescription"))] for i in retired])
    intro = "Every item: the gear a hero can wear, consumables, tomes, chests and materials, then sets, enchants, meals and drop tables."
    return page("Items", intro, lines), (f"{len(content.items)} items ({len(live)} wearable, {len(content.items) - len(equipment)} other, "
                                         f"{len(retired)} retired), {len(content.armor_sets)} sets, {len(content.drop_tables)} drop tables")


# ------------------------------------------------------------------------------------------------ stages

def spawn_text(content, spawns, floor):
    """"2 Wolf `wolf00` Lv 5 at (1,2) (3,2)": alike spawns together, each at max(authored, stage) level."""
    groups, places = Counter(), defaultdict(list)
    for s in spawns:
        extra = fields(s, skip={"Class", "Level", "X", "Y"}) if s.get("RuleBreak") != "None" else ""
        key = (s["Class"], max(s.get("Level", 1), floor), extra)
        groups[key] += 1
        if s.get("X", -1) >= 0 and s.get("Y", -1) >= 0:
            places[key].append(f"({s['X']},{s['Y']})")
    parts = []
    for (cls, level, extra), n in groups.items():
        where = " at " + " ".join(places[cls, level, extra]) if places[cls, level, extra] else ""
        parts.append((f"{n} x " if n > 1 else "") + f"{content.ref('class', cls)} Lv {level}{where}" + (f" ({extra})" if extra else ""))
    return "; ".join(parts)


def tiles(blocks):
    return " ".join(f"({b['X']},{b['Y']})" for b in blocks or [])


def stage_entry(content, s, theme, campaign_position):
    level = s.get("LevelOverride") or campaign_position or 1
    lines = heading(3, s["Name"], s["Id"])
    lines += bullets([
        ("Level", str(level)),
        ("Region", theme["Name"] if theme else ""),
        ("Region rules", content.refs("rule", (theme.get("Rules") if theme else None) or [] ) if theme and theme.get("Rules") else ""),
        ("Stage rules", content.refs("rule", s["Rules"]) if s.get("Rules") else ""),
        ("Blocked tiles", tiles(s.get("Blocks"))),
        ("Opening line", plain(s.get("Intro"))),
        ("Lessons", ", ".join(f"{x['Id']} (wave {x['Wave'] + 1}{', ' + x['FocusRole'] if x.get('FocusRole') else ''})" for x in s.get("Lessons") or [])),
        ("Lesson set-ups", ", ".join(f"{x['Id']}: " + (content.ref("class", x["Class"]) + f" Lv {x.get('Level', 1)}" if x.get("Class") else content.ref("pickup", x["Pickup"]))
                                    for x in s.get("Scenes") or [])),
        ("Ends early", fields(s["Withdraw"]) if s.get("Withdraw") else ""),
        ("Other rules", fields(s, skip={"Id", "Name", "Theme", "IsTest", "Waves", "LevelOverride", "Rules", "Blocks", "Intro", "Lessons", "Scenes", "Withdraw"})),
    ])
    rows = []
    for n, wave in enumerate(s["Waves"]):
        group = content.by_id["encounter"].get(wave.get("Group"))
        foes = [dict(e, Level=group["Level"]) for e in group["Enemies"]] if group else wave.get("Enemies") or []
        notes = []
        if wave.get("Group"):
            notes.append(f"group `{wave['Group']}`")
        if wave.get("Guests"):
            notes.append("guest: " + spawn_text(content, wave["Guests"], 1))
        if wave.get("Recruitables"):
            notes.append("recruitable: " + "; ".join(content.ref("class", r["Class"]) + f" at ({r['X']},{r['Y']}), {fields(r, skip={'Class', 'X', 'Y'})}"
                                                    for r in wave["Recruitables"]))
        if wave.get("SurpriseSpeaker"):
            line = " ".join(content.words.get(f"bark:surprise/{s['Id']}/{n}", {}).get("lines", [])[:1])
            notes.append(f"reinforcements announced by {content.ref('class', wave['SurpriseSpeaker'])}: \"{line}\"")
        rows.append([n + 1, spawn_text(content, foes, level), "; ".join(notes)])
    return lines + table(["Wave", "Foes", "Notes"], rows)


def campaign_stages(content):
    """ContentDb.CampaignStages: the stages the themes list, in road order."""
    return [e["Id"] for t in content.campaign["Themes"] for e in t["Entries"] if e["Kind"] == "Stage"]


def render_stages(content):
    themes, stages = content.by_id["theme"], content.by_id["stage"]
    road = campaign_stages(content)
    position = {s: n + 1 for n, s in enumerate(road)}
    groups = [("Prologue", content.campaign["Prologue"]), ("Tutorial drills", content.campaign["Tutorial"])]
    groups += [(t["Name"], [e["Id"] for e in t["Entries"] if e["Kind"] == "Stage"]) for t in content.campaign["Themes"]]
    listed = {s for _, ids in groups for s in ids}
    groups.append(("Off the campaign road", [s["Id"] for s in content.stages if s["Id"] not in listed and not s.get("IsTest")]))
    groups.append(("Test stages", [s["Id"] for s in content.stages if s["Id"] not in listed and s.get("IsTest")]))
    lines = []
    for title, ids in groups:
        if not ids:
            continue
        lines += [f"## {title}", ""]
        for key in ids:
            if key in stages:
                lines += stage_entry(content, stages[key], themes.get(stages[key].get("Theme")), position.get(key))
    lines += [f"## Battle library ({len(content.library)})", "", "Side battles found on a region's road, pitched at the party's level.", ""]
    rows = []
    for b in content.library:
        waves = " / ".join(spawn_text(content, [dict(e, Level=1) for e in w.get("Enemies") or []], 1).replace(" Lv 1", "") for w in b["Stage"]["Waves"])
        more = ", ".join(p for p in ("blocked " + tiles(b["Stage"]["Blocks"]) if b["Stage"].get("Blocks") else "", content.refs("rule", b["Stage"].get("Rules") or [])
                                     if b["Stage"].get("Rules") else "", fields(b, skip={"Id", "Region", "Kind", "Tier", "Stage"})) if p)
        rows.append([f"`{b['Id']}`", b["Region"], words(b["Kind"]), b.get("Tier"), waves, more])
    lines += table(["Battle", "Region", "Kind", "Tier", "Foes, wave / wave", "Board"], rows)
    lines += [f"## Encounter groups ({len(content.encounters)})", "", "Ready-made waves that stages name and the Crucible draws from.", ""]
    lines += table(["Group", "Formation", "Level", "Foes"], [
        [f"{g['Name']} `{g['Id']}`", g["Formation"], g["Level"],
         "; ".join(f"`{e['Class']}` ({e['X']},{e['Y']})" for e in g["Enemies"])] for g in content.encounters])
    intro = ("Every authored battle in road order. A foe spawns at its authored level or the stage's, whichever is higher; that is the level shown, "
             "before the difficulty dial. Tiles are (column, row) from 0 at the top left; a foe with no tile lands on a random free one.")
    return page("Stages", intro, lines), (f"{len(content.stages)} stages ({len(road)} on the campaign road), {len(content.library)} library battles, "
                                          f"{len(content.encounters)} encounter groups")


# ------------------------------------------------------------------------------------------------ quests

def objective_text(content, o):
    kinds = {"ClearStage": "stage", "Defeat": "class", "Bring": "item", "Recruit": "class", "LearnSkill": "ability"}
    key = o.get("Id")
    subject = content.ref(kinds[o["Kind"]], key) if key and o["Kind"] in kinds and key in content.by_id[kinds[o["Kind"]]] else f"`{key}`" if key else ""
    rest = fields(o, skip={"Kind", "Id", "Count"})
    count = f"{o['Count']} x " if o.get("Count", 1) > 1 else ""
    return f"{words(o['Kind'])}: {count}{subject}" + (f" ({rest})" if rest else "")


def render_quests(content):
    lines = []
    themes = content.by_id["theme"]
    order = {t["Id"]: n for n, t in enumerate(content.campaign["Themes"])}
    for theme in sorted({q["Theme"] for q in content.quests}, key=lambda t: order.get(t, len(order))):
        lines += [f"## {themes[theme]['Name'] if theme in themes else theme}", ""]
        for q in (q for q in content.quests if q["Theme"] == theme):
            reward = [f"{q['RewardGold']} gold" if q.get("RewardGold") else "",
                      f"{q.get('RewardItemCount', 1)} {content.ref('item', q['RewardItem'])}" if q.get("RewardItem") else "",
                      f"{q['RewardXpPoints']} XP points" if q.get("RewardXpPoints") else "",
                      f"{q['RewardTickets']} summon tickets" if q.get("RewardTickets") else "",
                      f"the hero {content.ref('class', q['RewardHero'])}" if q.get("RewardHero") else "",
                      f"story flag `{q['RewardFlag']}`" if q.get("RewardFlag") else ""]
            lines += heading(3, q["Name"], q["Id"]) + [f"> {plain(content.word('quest:' + q['Id'], 'brief'))}", ""]
            lines += bullets([
                ("Giver", q["Giver"]),
                ("Opens after", content.ref("stage", q.get("Unlock"))),
                ("Needs the quest", content.ref("quest", q["Requires"]) if q.get("Requires") else ""),
                ("Objective", objective_text(content, q["Objective"])),
                ("Reward", ", ".join(r for r in reward if r)),
                ("Turned in", plain(content.words.get("quest:" + q["Id"], {}).get("complete"))),
            ])
    lines += ["## Bounties", "", "A named foe in one wave of a stage already cleared.", ""]
    lines += table(["Bounty", "Foe", "Where", "Breaks a rule", "Reward"], [
        [f"{b['Name']} `{b['Id']}`", content.ref("class", b["TargetClass"]), f"{content.ref('stage', b['Stage'])}, wave {b['Wave']} (as authored)", b.get("RuleBreak") or "-",
         ", ".join(r for r in (content.ref("item", b["RewardItem"]) if b.get("RewardItem") else "", f"{b['RewardXpPoints']} XP points" if b.get("RewardXpPoints") else "") if r)
         or fields(b, skip={"Id", "Name", "TargetClass", "Stage", "Wave", "RuleBreak"})] for b in content.bounties])
    lines += ["## Requests on the road", "", "A hero waits at a stop and joins when brought what they ask for.", ""]
    lines += table(["Request", "Hero", "Waits at", "Asks for", "Found at"], [
        [f"`{r['Id']}`", content.ref("class", r["Hero"]), content.ref("stage", r["Entry"]), content.ref("item", r["Item"]), content.ref("stage", r["Source"])]
        for r in content.requests])
    return page("Quests", "Every quest by region, then bounties and road requests.", lines), (
        f"{len(content.quests)} quests, {len(content.bounties)} bounties, {len(content.requests)} requests")


# ------------------------------------------------------------------------------------------------ statuses, tiles, regions

def render_statuses(content):
    casts, strikes = defaultdict(list), defaultdict(list)
    for a in content.abilities:
        given = {a.get("ApplyBuff")} | {e.get("Buff") for e in (a.get("Trigger") or {}).get("Effects", [])} | {v.get("Buff") for v in (a.get("ElementVariants") or {}).values()}
        for buff in sorted(b for b in given if b):
            casts[buff].append(a["Name"])
    for f in content.foes:
        if f.get("OnHitBuff"):
            strikes[f["OnHitBuff"]].append(f["Name"])
    lines = []
    for kind, title in (("Buff", "Boons"), ("Debuff", "Afflictions")):
        lines += [f"## {title}", ""]
        for b in sorted((b for b in content.buffs if b["Kind"] == kind), key=lambda b: b["Name"]):
            lines += heading(3, b["Name"], b["Id"])
            meaning = content.words.get("glossary:" + b["Id"], {}).get("definition")
            if meaning:
                lines += [f"> {plain(meaning)}", ""]
            lines += bullets([
                ("Lasts", f"{b['Duration']} {b['Unit'].lower()}"),
                ("Reapplied", words(b.get("Stacking", "Refresh")) + (f", up to {b['MaxStacks']}" if b.get("MaxStacks") else "")),
                ("Rules", fields(b, skip={"Id", "Name", "Kind", "Unit", "Duration", "Stacking", "MaxStacks"})),
                ("Given by", ", ".join(dict.fromkeys(casts[b["Id"]]))),
                ("Blows that carry it", ", ".join(dict.fromkeys(strikes[b["Id"]]))),
            ])
    return page("Statuses", "Every status a unit can carry. A multiplier not listed is 1.", lines), f"{len(content.buffs)} statuses"


def hook_text(hook):
    rest = fields(hook, skip={"On", "Effects"})
    return f"{words(hook['On'])}{' (' + rest + ')' if rest else ''}: {describe(hook['Effects'])}"


def render_tiles(content):
    where = defaultdict(list)
    for t in content.campaign["Themes"]:
        for r in t.get("Rules") or []:
            where[r].append(f"all of {t['Name']}")
    for s in content.stages:
        for r in s.get("Rules") or []:
            where[r].append(f"`{s['Id']}`")
    for b in content.library:
        for r in b["Stage"].get("Rules") or []:
            where[r].append(f"`{b['Id']}`")
    lines, states = ["## Board rules", "", "A region, a stage or an ability brings a rule; the rule owns its tile states, timed events and hooks.", ""], 0
    for r in content.rules:
        lines += heading(3, content.word("rule:" + r["Id"], "name"), r["Id"]) + [f"> {plain(content.word('rule:' + r['Id']))}", ""]
        rows = [("Used by", ", ".join(where[r["Id"]]) or "no stage; abilities and foes paint its tiles")]
        for state in r.get("TileStates") or []:
            states += 1
            rows.append((f"Tile `{state['Id']}`", fields(state, skip={"Id"}) or "a mark with no rule of its own"))
        for event in r.get("Events") or []:
            rows.append((f"Event `{event['Id']}`", fields(event, skip={"Id"})))
        for hook in r.get("Hooks") or []:
            rows.append(("When", hook_text(hook)))
        rows.append(("Other rules", fields(r, skip={"Id", "TileStates", "Events", "Hooks"})))
        lines += bullets(rows)
    layers = defaultdict(list)
    for f in content.foes:
        if f.get("Trap"):
            layers[f["Trap"]].append(f["Name"])
    lines += ["## Traps", ""]
    lines += table(["Trap", "Damage", "Element", "Status", "Chance to lay", "Laid by"], [
        [f"{t['Name']} `{t['Id']}`", t["Damage"], t.get("DamageType", "Poison"), f"`{t['ApplyBuff']}`" if t.get("ApplyBuff") else "-", percent(t.get("LayChance", 0.45)),
         ", ".join(dict.fromkeys(layers[t["Id"]])) or "-"] for t in content.traps])
    lines += ["## Pickups", "", "A fallen foe sometimes leaves one; the first hero to step on it takes it.", ""]
    # BattleRunner.Drawable: while the Life rules are on, a pickup that only fills the team bar is never drawn.
    drawn = [p for p in content.pickups if p.get("HealFraction") or p.get("HastenU") or p.get("ApplyBuff") or not p.get("AbilityCurrency100s")]
    total = sum(p.get("Weight", 1) for p in drawn)
    lines += table(["Pickup", "Share", "What it says", "Rule"], [
        [f"{p['Name']} `{p['Id']}`", percent(p.get("Weight", 1) / total), plain(p["Description"]), fields(p, skip={"Id", "Name", "Description", "Weight"})]
        for p in drawn])

    def reactions(row):
        return "; ".join(f"`{t['On']}` " + (f"becomes `{t['Into']}`" if t["Kind"] == "Becomes" else words(t["Kind"])) for t in row.get("Tiles") or [])

    lines += ["## Elements", "", "What an element answers, and what it does to a marked tile it touches.", ""]
    lines += table(["Element", "Counters", "Leaves", "Breaks", "Stronger on", "Tiles"], [
        [e["Type"], ", ".join(e.get("Counters") or []) or "-", f"`{e['Status']}`" if e.get("Status") else "-", ", ".join(e.get("Breaks") or []) or "-",
         ", ".join(e.get("Exploits") or []) or "-", reactions(e) or "-"] for e in content.elements["Elements"]])
    lines += table(["Other reaction", "Tiles"], [[f"`{r['Id']}`", reactions(r)] for r in content.elements["Reactions"]])
    return page("Tiles and traps", "Everything a tile can hold that isn't a unit: rule tiles, traps, pickups, and how elements change them.", lines), (
        f"{len(content.rules)} board rules, {states} tile states, {len(content.traps)} traps, {len(drawn)} pickups")


def render_regions(content):
    kinds = {"Stage": "stage", "Dialogue": "dialogue", "Settlement": "settlement"}
    chapters = index(content.campaign["Chapters"])
    faction_of = defaultdict(list)
    for f in content.factions:
        for r in f["Regions"]:
            faction_of[r].append(f["Name"])
    lines = ["## Road order", ""]
    rows = []
    for n, t in enumerate(content.campaign["Themes"], 1):
        stages = [content.by_id["stage"][e["Id"]] for e in t["Entries"] if e["Kind"] == "Stage" and e["Id"] in content.by_id["stage"]]
        levels = [s["LevelOverride"] for s in stages if s.get("LevelOverride")]
        rows.append([n, f"{t['Name']} `{t['Id']}`", len(stages), f"{min(levels)} to {max(levels)}" if levels else "-",
                     sum(e["Kind"] == "Settlement" for e in t["Entries"])])
    lines += table(["#", "Region", "Stages", "Levels", "Settlements"], rows)
    for t in content.campaign["Themes"]:
        lines += heading(2, t["Name"], t["Id"]) + [f"> {plain(content.word('place:' + t['Id']))}", ""]
        milestone = [content.ref("item", t["MilestoneReward"]) if t.get("MilestoneReward") else "", "milestone shards" if t.get("MilestoneShards") else ""]
        lines += bullets([
            ("Factions", ", ".join(faction_of[t["Id"]])),
            ("Region rules", content.refs("rule", t["Rules"]) if t.get("Rules") else ""),
            ("First clear pays", ", ".join(m for m in milestone if m)),
            ("Music", ", ".join(f"`{m}`" for m in t.get("Music") or []) or "none of its own"),
            ("Borrowed music", ", ".join(f"`{m}`" for m in t.get("MusicBorrow") or [])),
            ("Backdrops", f"`{t['Backgrounds']}`" if t.get("Backgrounds") else ""),
            ("Other rules", fields(t, skip={"Id", "Name", "HasCrawl", "Entries", "Rules", "MilestoneReward", "MilestoneShards", "MusicBorrow", "Backgrounds"})),
        ])
        rows = []
        for n, e in enumerate(t["Entries"], 1):
            stage = content.by_id["stage"].get(e["Id"]) if e["Kind"] == "Stage" else None
            if e["Kind"] == "Settlement":
                name = f"{content.word('settlement:' + e['Id'], 'name')} `{e['Id']}`"
            elif e["Kind"] in kinds:
                name = content.ref(kinds[e["Kind"]], e["Id"])
            else:
                name = f"{chapters[e['Id']]['Title']} `{e['Id']}`" if e["Id"] in chapters else f"`{e['Id']}`"
            rows.append([n, e["Kind"], name, stage.get("LevelOverride", "") if stage else ""])
        lines += table(["Stop", "Kind", "What", "Level"], rows)
        for s in (s for s in content.settlements if s["Region"] == t["Id"]):
            lines += heading(3, content.word("settlement:" + s["Id"], "name"), s["Id"]) + [f"> {plain(content.word('settlement:' + s['Id']))}", ""]
            lines += bullets([
                ("Inn", "yes" if s.get("Inn") else "no"),
                ("People", ", ".join(content.ref("dialogue", n) for n in s.get("Npcs") or [])),
                ("Quests", content.refs("quest", s.get("QuestGivers") or [])),
                ("Restocks", "; ".join(f"{station}: {content.refs('item', items)}" for station, items in (s.get("Restock") or {}).items())),
                ("Other rules", fields(s, skip={"Id", "Name", "Region", "Npcs", "QuestGivers", "Inn", "Restock", "Vendors"})),
            ])
            lines += table(["Vendor", "Role", "Sells"], [
                [f"{content.word(v['Name'], 'name')} `{v['Id']}`", v["Role"], content.refs("item", v["Inventory"])] for v in s["Vendors"]])
    lines += ["## Factions", ""]
    lines += table(["Faction", "Regions", "Heroes", "Who they are"], [
        [f"{f['Name']} `{f['Id']}`", ", ".join(content.by_id["theme"][r]["Name"] if r in content.by_id["theme"] else f"`{r}`" for r in f["Regions"]),
         content.refs("class", f["Heroes"]), plain(content.word("faction:" + f["Id"]))] for f in content.factions])
    return page("Regions", "Every region in campaign order: its road stop by stop, its settlements and its factions. Each stage's waves are in [stages](stages.md).", lines), (
        f"{len(content.campaign['Themes'])} regions, {len(content.settlements)} settlements, {len(content.factions)} factions")


# ------------------------------------------------------------------------------------------------ data problems

def find_problems(content):
    """Data problems worth a designer's look: ids that name nothing, a hero without exactly 4 actives."""
    problems = []

    def need(kind, key, where):
        if key and key not in content.by_id[kind]:
            problems.append(f"{where}: no {kind} '{key}'")

    routes = joining(content)
    used_tables = set()
    for c in content.classes:
        at = f"class {c['Id']}"
        for a in c["Abilities"] + [c.get("ChargeAbility")]:
            need("ability", a, at)
        for p in c["BossPhases"]:
            need("ability", p.get("OnEnterAbility"), at)
        for p in c.get("Passives") or []:
            need("passive", p, at)
        for slot in c["DefaultLoadout"]:
            need("item", slot[5:], at) if slot and slot.startswith("item:") else need("ability", slot, at)
        need("table", c.get("DropTable"), at)
        used_tables.add(c.get("DropTable"))
        need("trap", c.get("Trap"), at)
        need("class", c.get("Remains"), at)
        need("class", c.get("LaysEgg"), at)
        for b in (c.get("ImmuneBuffs") or []) + [c.get("OnHitBuff"), (c.get("Support") or {}).get("Buff")]:
            need("buff", b, at)
        if c["Team"] == "Hero":
            found = len(actives(content, c))
            if found != len(content.unlock_levels):
                problems.append(f"{at}: {found} actives, not {len(content.unlock_levels)}")
            if not routes[c["Id"]]:
                problems.append(f"{at}: marked {c['Acquire']}, but no content gives it a way to join")
    for hero in routes:
        need("class", hero, "a joining route")
    for a in content.abilities:
        at = f"ability {a['Id']}"
        need("buff", a.get("ApplyBuff"), at)
        for e in (a.get("Trigger") or {}).get("Effects", []):
            need("buff", e.get("Buff"), at)
            need("ability", e.get("Ability"), at)
    for b in content.buffs:
        for other in [b.get("OnExpireApply")] + (b.get("Cancels") or []) + (b.get("Wards") or []):
            need("buff", other, f"buff {b['Id']}")
    battles = [(f"stage {s['Id']}", s) for s in content.stages] + [(f"library battle {b['Id']}", b["Stage"]) for b in content.library]
    for at, s in battles:
        need("theme", s.get("Theme"), at)
        for r in s.get("Rules") or []:
            need("rule", r, at)
        for wave in s["Waves"]:
            need("encounter", wave.get("Group"), at)
            need("class", wave.get("SurpriseSpeaker"), at)
            for spawn in (wave.get("Enemies") or []) + (wave.get("Guests") or []) + (wave.get("Recruitables") or []):
                need("class", spawn["Class"], at)
                need("dialogue", spawn.get("Dialogue"), at)
    for g in content.encounters:
        for e in g["Enemies"]:
            need("class", e["Class"], f"encounter {g['Id']}")
    for t in content.campaign["Themes"]:
        at = f"region {t['Id']}"
        need("item", t.get("MilestoneReward"), at)
        for r in t.get("Rules") or []:
            need("rule", r, at)
        for e in t["Entries"]:
            if e["Kind"] in ("Stage", "Dialogue", "Settlement"):
                need(e["Kind"].lower(), e["Id"], at)
    for q in content.quests:
        at = f"quest {q['Id']}"
        need("item", q.get("RewardItem"), at)
        need("stage", q.get("Unlock"), at)
        need("stage", q["Objective"].get("Stage"), at)
        need("quest", q.get("Requires"), at)
        need("class", q.get("RewardHero"), at)
        kind = {"ClearStage": "stage", "Defeat": "class", "Bring": "item", "Recruit": "class", "LearnSkill": "ability"}.get(q["Objective"]["Kind"])
        if kind:
            need(kind, q["Objective"].get("Id"), at)
    for b in content.bounties:
        need("class", b["TargetClass"], f"bounty {b['Id']}")
        need("stage", b["Stage"], f"bounty {b['Id']}")
        need("item", b.get("RewardItem"), f"bounty {b['Id']}")
    for d in content.drop_tables:
        for e in d["Entries"]:
            need("item", e["Item"], f"drop table {d['Id']}")
    for r in content.recipes:
        for i in [r.get("BaseItem"), r.get("Result"), r.get("PotencyResult")] + [x["Item"] for x in r["Inputs"] + (r.get("PotencyInputs") or [])]:
            need("item", i, f"recipe {r['Id']}")
    for i in content.items:
        at = f"item {i['Id']}"
        need("recipe", i.get("TeachesRecipe"), at)
        need("ability", i.get("TeachesAbility"), at)
        need("ability", i.get("OnUseAbility"), at)
        need("table", i.get("OpensTable"), at)
        need("buff", i.get("PincerApplyBuff"), at)
        used_tables.add(i.get("OpensTable"))
    for s in content.settlements:
        at = f"settlement {s['Id']}"
        for i in [i for v in s["Vendors"] for i in v["Inventory"]] + [i for items in (s.get("Restock") or {}).values() for i in items]:
            need("item", i, at)
        for q in s.get("QuestGivers") or []:
            need("quest", q, at)
        for n in s.get("Npcs") or []:
            need("dialogue", n, at)
    for s in content.armor_sets:
        for i in s["Pieces"]:
            need("item", i, f"armor set {s['Id']}")
    for f in content.factions:
        for h in f["Heroes"]:
            need("class", h, f"faction {f['Id']}")
        for r in f["Regions"]:
            need("theme", r, f"faction {f['Id']}")
    for d in content.duos:
        for h in d["Pair"]:
            need("class", h, f"duo {d['Id']}")
    fought = {e["Class"] for _, s in battles for w in s["Waves"] for e in w.get("Enemies") or []}
    fought |= {e["Class"] for g in content.encounters for e in g["Enemies"]}
    for f in content.foes:
        if f["Id"] not in fought and not any(f["Id"] in (c.get("Remains"), c.get("LaysEgg")) for c in content.classes):
            problems.append(f"class {f['Id']}: in no stage, library battle or encounter group")
    sources = item_sources(content)
    for i in content.items:
        if (i["Type"] != "Equipment" or i["Slot"] in content.gear_slots) and not sources[i["Id"]]:
            problems.append(f"item {i['Id']}: nothing sells, makes, drops or rewards it")
    for d in content.drop_tables:
        if d["Id"] not in used_tables:
            problems.append(f"drop table {d['Id']}: no foe or chest uses it")
    return problems + [f"text {m}" for m in dict.fromkeys(content.missing_words)]


# ------------------------------------------------------------------------------------------------ output

CATALOGUES = [
    ("heroes", "Heroes", "Stats, growth, actives, passives, support, how each joins", render_heroes),
    ("abilities", "Abilities", "Skills, spells and item casts: owner, cost, target, effect, rules", render_abilities),
    ("passives", "Passives", "Supporter passives, Duo supports, passive and reactive abilities", render_passives),
    ("enemies", "Enemies", "Every foe by family: stats, attacks, resistances, boss phases", render_enemies),
    ("items", "Items", "Gear, consumables, materials, sets, enchants, drop tables", render_items),
    ("stages", "Stages", "Every battle: level, rules, blocked tiles, waves", render_stages),
    ("regions", "Regions", "Each road stop by stop, settlements, factions", render_regions),
    ("quests", "Quests", "Objectives, givers and rewards; bounties and road requests", render_quests),
    ("statuses", "Statuses", "Every boon and affliction and who gives it", render_statuses),
    ("tiles-and-traps", "Tiles and traps", "Board rules, tile states, traps, pickups, element reactions", render_tiles),
]


def render_index(rows):
    """The Catalogues table of docs/GDD.md: each catalogue, what it lists and how many records."""
    return "\n".join([FENCE_START, *table(["Catalogue", "What it lists", "Records"], rows)[:-1], FENCE_END])


def with_index(gdd, table_text):
    """docs/GDD.md with the text between the fences replaced; everything outside them stays as it is."""
    if FENCE_START not in gdd or FENCE_END not in gdd:
        sys.exit("gdd_catalog: docs/GDD.md has lost its gdd_catalog fences under '## Catalogues'; put them back")
    before, rest = gdd.split(FENCE_START, 1)
    return before + table_text + rest.split(FENCE_END, 1)[1]


def build(content):
    """Every generated file as {path from the repo root: text}."""
    out, rows = {}, []
    for name, title, what, render in CATALOGUES:
        text, count = render(content)
        out[f"{CATALOG}/{name}.md"] = text
        rows.append([f"[{title}](gdd/catalog/{name}.md)", what, count])
    out["docs/GDD.md"] = with_index(read_text(GDD), render_index(rows))
    return out


def main(argv=None):
    parser = argparse.ArgumentParser(description="Write the game design document's catalogues.")
    parser.add_argument("--check", action="store_true", help="write nothing; exit 1 when a catalogue is stale")
    args = parser.parse_args(argv)
    sys.stdout.reconfigure(encoding="utf-8")

    content = Content()
    stale = []
    for path, text in build(content).items():
        full = os.path.join(ROOT, *path.split("/"))
        if os.path.exists(full) and read_text(full) == text:
            continue
        stale.append(path)
        if not args.check:
            os.makedirs(os.path.dirname(full), exist_ok=True)
            with open(full, "w", encoding="utf-8", newline="\n") as f:
                f.write(text)
    for path in stale:
        print(("stale: " if args.check else "wrote ") + path)
    if not stale:
        print("catalogues are up to date")
    problems = find_problems(content)
    print(f"{len(problems)} data problems" + (":" if problems else ""))
    for p in problems:
        print("  " + p)
    return 1 if args.check and stale else 0


if __name__ == "__main__":
    sys.exit(main())
