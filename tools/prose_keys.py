#!/usr/bin/env python3
"""GG-T355: Convergence's side of the Prose conduit, the parts the mapper, the seed and the applier share
(docs/PROSE.md; Prose docs/CONDUIT.md, RFC 0017).

- Loading the content JSON (read only; never written here).
- Stable ids: entity ids (`class-<id>`, `place-<theme>`, ...) and text ids (`conversation-<dialogue>`, ...).
- The text KEY scheme: the handle the game will look each text up by (Phase 2's loader join).

    kind          key                              text id                              from
    conversation  dialogue:<dialogueId>            conversation-<dialogueId>            dialogues.json (every dialogue)
    crawl         crawl:opening/<n>                crawl-opening-<n>                    campaign.json Opening.Pages[n-1] (GG-T1363:
                                                                                        the paged opening, n from 1; the retired
                                                                                        Prologue's crawl:prologue is still read)
    crawl         crawl:ending                     crawl-ending                         campaign.json Ending.Crawl
    crawl         crawl:chapter/<chapterId>        crawl-chapter-<chapterId>            campaign.json Chapters[] (GG-T386: one after
                                                                                        every fifth stage; the per-theme crawls
                                                                                        crawl:<themeId> are retired)
    crawl         crawl:region/<themeId>           crawl-region-<themeId>               campaign.json Themes[] HasCrawl (GG-T1478: played
                                                                                        once on first arrival in the region)
    crawl         crawl:dialogue/<dialogueId>      crawl-dialogue-<dialogueId>          dialogues.json Crawl (interludes)
    description   class:<classId>                  description-class-<classId>          classes.json Description (short) / Lore (long)
                                                                                        (hero blurbs, enemy and Bestiary entries)
    description   item:<itemId>                    description-item-<itemId>            items.json Description (every item)
    description   armorset:<setId>                 description-armorset-<setId>         armorsets.json Description
    description   npc:<npcId>                      description-npc-<npcId>              the camp NPC's blurb (no gameplay field yet)
    description   place:<themeId>                  description-place-<themeId>          a campaign region (GG-T374: chapter select)
    description   place:<stageId>                  description-place-<stageId>          a campaign stage (not test stages)
    description   faction:<factionId>              description-faction-<factionId>      factions.json (wanderer talk, recruits)
    description   character:<crew>                 description-character-<crew>         caravan.json Crew (a named character with
                                                                                        no class; <crew> is its entity slug)
    description   character:commander              description-character-commander      the Commander (GG-T1591: the player, who
                                                                                        speaks story beats as $commander)
    quest         quest:<questId>                  quest-<questId>                      quests.json Name/Giver/Summary/TurnIn
    glossary      glossary:<glossaryId>            glossary-<glossaryId>                glossary.json Term/Aliases/Text
    description   order:<orderId>                  description-order-<orderId>          orders.json Name/Text (GG-T1465: the
                                                                                        Commander's order, payload name + short)
    description   duo:<duoId>                      description-duo-<duoId>              duos.json Support Label/Text (GG-T1310:
                                                                                        a Duo support, payload name + short)
    bark          bark:caravan/<upgradeId>         bark-caravan-<upgradeId>             caravan.json Barks (the wagon's crew)
    bark          bark:commander/order/<orderId>   bark-commander-order-<orderId>       orders.json Barks (GG-T1465: the
                                                                                        Commander's lines issuing it)
    bark          bark:merc/<classId>/pitch        bark-merc-<classId>-pitch            mercenaries.json Pitch
    bark          bark:merc/<classId>/renewal      bark-merc-<classId>-renewal          mercenaries.json Renewal
    bark          bark:bossphase/<classId>/<n>     bark-bossphase-<classId>-<n>         classes.json BossPhases[n].Announce
    bark          bark:surprise/<stageId>/<wave>   bark-surprise-<stageId>-<wave>       stages.json Waves[wave].SurpriseLine
    bark          bark:shop/<npcId>/<occasion>     bark-shop-<npcId>-<occasion>         SHOP_BARKS (GG-T570: the Aetherist's
                                                                                        refinery; DialogueDef.ShopBarks)
    bark          bark:commander/advice/<kind> bark-commander-advice-<kind>         COMMANDER_ADVICE (GG-T1461: the battle
                                                                                        advice card; ProseText.AdviceKinds;
                                                                                        lines may use {hero} and {ability})
    description   ui:<id>                          description-ui-<id>                  UI_LINES (GG-T3159: toasts, hints, help;
                                                                                        ProseText.UiIds; payload "short", any {token})
    description   codex:<kind>/<id>                description-codex-<kind>-<id>        codex.json Key "<kind>:<id>" (GG-T936: a
                                                                                        Codex entry's body, payload "long"; OPTIONAL,
                                                                                        the entry falls back to its record's words)

Stays in the game (UI and mechanics, not story): names (class, item, ability, theme, stage, quest-board labels;
Prose holds them as entity names, the game owns the id), ability Description and Trigger.Callout (mechanical floats),
class Card and Support.Label, item PassiveName/PassiveDescription (numbers), caravan Description/Levels[].Text,
pickups, bounties, encounters, the battle tutorial (BattleScreen.Tutorial.cs) and Credits.txt.

Keys keep the game's own ids verbatim (underscores and all); text and entity ids are those ids slugged
(lowercase, `_` -> `-`). A key exists exactly when the gameplay record it names exists, so `game_keys()` is also
how the applier tells an orphan (a text no gameplay record would look up) from a text to apply.

Standard library only.
"""

from __future__ import annotations

import json
import os
import re

CONTENT_DIR = os.path.join("Assets", "Convergence", "Resources", "Content")
UNIVERSE = "gridgame"

# Camp NPCs: the game's npc id (Talk trigger "npc:<id>", JoinNpc) -> the name dialogues and quests use for them.
NPCS = {
    "innkeeper": "Innkeeper",
    "blacksmith": "Blacksmith",
    "alchemist": "Alchemist",
    "enchantress": "Enchantress",
    "merchant": "Lantern Merchant",
    "aetherist": "Manasmith",  # GG-T570: the retired hero class, now the refinery's keeper; named Manasmith by GG-T675 (id kept)
}
NPC_BY_NAME = {v: k for k, v in NPCS.items()}

# GG-T1591: the Commander (the player) as a Prose character; story beats speak as $commander.
COMMANDER = "commander"

# GG-T570: a Camp shop keeper's bark occasions, "<npcId>/<occasion>" -> key bark:shop/<npcId>/<occasion>. Mirrors the
# game's DialogueDef.ShopBarks.
SHOP_BARKS = ("aetherist/greet", "aetherist/refine", "aetherist/short", "aetherist/leave")

# GG-T1461: the Commander's battle advice kinds -> key bark:commander/advice/<kind>. Mirrors ProseText.AdviceKinds.
COMMANDER_ADVICE = ("move", "pincer", "skill", "guard", "tip")

# GG-T3159: the interface's own words (toasts, hints, help) -> key ui:<id>, a description (payload "short"). Mirrors
# ProseText.UiIds.
UI_LINES = (
    "common/deleted",
    "save/failed",
    "settings/save-failed",
    "settings/how-to-play",
    "settings/how-to-play-text",
    "battle/wait-turn",
    "battle/cant-win",
    "battle/pickup",
    "battle/pickup-dropped",
    "battle/pickup-grabbed",
    "mana/points",
    "mana/from-bar",
    "mana/fills",
    "mana/gain",
    "dev/already-on",
    "dev/on",
    "feedback/empty",
    "blacksmith/costs",
    "shop/restocks",
    "profile/playing-as",
    "profile/create-failed",
    "profile/delete-failed",
    "store/wrong-answer",
    "saves/checking-cloud",
    "saves/unreadable",
    "saves/code-copied",
    "saves/imported",
    "equip/best-on",
    "equip/tap-again",
    "travel/ahead",
    "travel/beat-boss",
    "travel/nothing-waits",
    "travel/road-closed",
    "travel/road-quiet",
    "stage/no-battle",
    "merc/price-changed",
    "hunt/no-game",
    "season/tier",
    "season/need-shards",
    "wardrobe/not-yours",
    "crawl/tap-skip",
    "windows/discarded",
    "windows/locked",
    "windows/preset-name",
    "windows/name-taken",
    "windows/slots-full",
    "windows/cant-save",
    "hub/meal-malnourished",
    "hub/meal-fed-one",
    "hub/meal-fed-many",
    "hub/meal-next",
    "tutorial/pincer/title",
    "tutorial/pincer/short",
    "tutorial/pincer/text",
    "tutorial/pincer/example",
    "tutorial/pincer/hint",
    "tutorial/read/title",
    "tutorial/read/short",
    "tutorial/read/text",
    "tutorial/read/example",
    "tutorial/shove/title",
    "tutorial/shove/short",
    "tutorial/shove/text",
    "tutorial/shove/example",
    "tutorial/shove/hint",
    "tutorial/hold/title",
    "tutorial/hold/short",
    "tutorial/hold/text",
    "tutorial/hold/example",
    "tutorial/chain/title",
    "tutorial/chain/short",
    "tutorial/chain/text",
    "tutorial/chain/example",
    "tutorial/chain/hint",
    "tutorial/support/title",
    "tutorial/support/short",
    "tutorial/support/text",
    "tutorial/support/example",
    "tutorial/support/hint",
    "tutorial/spell/title",
    "tutorial/spell/short",
    "tutorial/spell/text",
    "tutorial/spell/example",
    "tutorial/buffs/title",
    "tutorial/buffs/short",
    "tutorial/buffs/text",
    "tutorial/buffs/example",
    "tutorial/timeline/title",
    "tutorial/timeline/short",
    "tutorial/timeline/text",
    "tutorial/timeline/example",
    "tutorial/taunt/title",
    "tutorial/taunt/short",
    "tutorial/taunt/text",
    "tutorial/taunt/example",
    "tutorial/guard/title",
    "tutorial/guard/short",
    "tutorial/guard/text",
    "tutorial/guard/example",
    "tutorial/pickup/title",
    "tutorial/pickup/short",
    "tutorial/pickup/text",
    "tutorial/pickup/example",
    "tutorial/pickup/hint",
    "tutorial/interrupt/title",
    "tutorial/interrupt/short",
    "tutorial/interrupt/text",
    "tutorial/interrupt/example",
    "tutorial/interrupt/hint",
    "tutorial/plate/title",
    "tutorial/plate/short",
    "tutorial/plate/text",
    "tutorial/plate/example",
    "tutorial/immune/title",
    "tutorial/immune/short",
    "tutorial/immune/text",
    "tutorial/immune/example",
    "tutorial/bolt/title",
    "tutorial/bolt/short",
    "tutorial/bolt/text",
    "tutorial/bolt/example",
    "tutorial/pincer-front/hint",
    "tutorial/move-hint",
    "common/on",
    "common/off",
    "common/open",
    "settings-dev/heading",
    "settings-dev/cheats",
    "settings-dev/perf-hud",
    "settings-dev/gallery",
    "settings-dev/cheats-off",
    "settings-dev/no-save",
    "settings-dev/gold",
    "settings-dev/gold-value",
    "settings-dev/gold-done",
    "settings-dev/items",
    "settings-dev/items-value",
    "settings-dev/items-done",
    "settings-dev/stages",
    "settings-dev/stages-value",
    "settings-dev/stages-done",
    "settings-dev/stations",
    "settings-dev/stations-done",
    "settings-dev/level",
    "settings-dev/level-value",
    "settings-dev/level-done",
    "settings-dev/shards",
    "settings-dev/shards-value",
    "settings-dev/shards-done",
    "settings-dev/story",
    "settings-dev/story-done",
    "inspect/spell-cost",
    "inspect/spell-cost-short",
    "inspect/spell-row",
    "abilities/spell-cost",
    "abilities/no-mana",
    "battle/guard-banked",
    "battle/guard-log",
    "battle/mana-grant-log",
    "battle/mana-full-log",
    "hub/road-mana",
    "hub/road-no-mana",
    "hub/road-mana-wounds",
    "hub/road-wounds",
    "items/battle-start-mana",
    "tutorial/drill-of",
    "tutorial/lesson-of",
    "tutorial/next-wave",
    "tutorial/got-it",
    "tutorial/next",
    "tutorial/skip",
    "tutorial/new",
    "tutorial/system/guard/title",
    "tutorial/system/guard/text",
    "tutorial/system/combo/title",
    "tutorial/system/combo/text",
    "tutorial/system/reinforce/title",
    "tutorial/system/reinforce/text",
    "tutorial/system/heavy/title",
    "tutorial/system/heavy/text",
    "tutorial/system/tactical/title",
    "tutorial/system/tactical/text",
    "tutorial/system/hidden/title",
    "tutorial/system/hidden/text",
    "tutorial/system/sunder/title",
    "tutorial/system/sunder/text",
    "tutorial/system/pincer-front/title",
    "tutorial/system/pincer-front/text",
    "tutorial/system/potion/title",
    "tutorial/system/potion/text",
    "tutorial/system/pickup/text",
    "tutorial/system/amplifier/text",
    "coach/heavy",
    "coach/mark-holds",
    "coach/mark-faded",
    "coach/mark-fading-yours",
    "coach/mark-fading-theirs",
    "coach/mark/tile",
    "coach/mark/firewall",
    "coach/mark/mine",
    "coach/combo-rank",
    "coach/lift-cancel",
    "coach/read-card",
    "coach/tap-info",
    "coach/immune-card",
    "coach/tap-the",
    "coach/find-ability",
    "coach/tap",
    "coach/tap-tab",
    "coach/open",
    "coach/aim-unit",
    "coach/aim-tile",
    "coach/buff-pips",
    "coach/timeline-next",
    "coach/timeline-flow",
    "coach/timeline-ringed",
    "coach/guard-mana",
    "coach/tap-guard",
    "coach/mana-bar",
    "coach/ability-bar",
    "coach/plate",
    "coach/arrived",
    "coach/arrived-icon",
    "coach/pickup",
    "coach/amplifier",
    "pickup/heal",
    "pickup/hasten",
    "amp/name",
    "amp/kind",
    "amp/rule",
    "amp/charge",
    "amp/shove",
    "amp/summary",
    "pause-dev/kill",
    "pause-dev/win",
    "pause-dev/heal",
    "pause-dev/shard",
    "pause-dev/magic-shard",
    "pause-dev/shard-combo",
    "pause-dev/mana",
    "pause-dev/speed",
    "pause-dev/speed-value",
    "pause-dev/instant",
    "pause-dev/instant-on",
    "pause-dev/instant-off",
    "panel/no-hero",
    "panel/trap",
    "panel/no-trap",
    "panel/acted",
    "panel/aim-unit",
    "panel/aim-multi",
    "panel/aim-direction",
    "panel/tap-move-one",
    "panel/tap-move",
    "panel/examine",
    "panel/examine-card",
    "panel/hint-use",
    "panel/hint-guard",
    "panel/hint-drag",
    "panel/hint-trap",
    "panel/info-tip",
    "panel/resting",
    "panel/resting-row",
    "panel/vanished",
    "panel/vanished-row",
    "panel/tip/repeat",
    "panel/tip/move",
    "panel/tip/hold",
    "verb/use",
    "verb/cast",
    "verb/perform",
    "aim/tile",
    "aim/foe",
    "aim/ally",
    "aim/unit",
    "aim/tiles",
    "aim/foes",
    "aim/allies",
    "aim/units",
    "battle/now",
    "battle/info",
    "battle/abilities",
    "battle/close",
    "battle/back",
    "battle/cancel",
    "battle/move",
    "battle/ask",
    "hud/crucible-goal",
    "hud/crucible-wave",
    "hud/wave",
    "hud/level",
    "hud/health",
    "hud/mana",
    "hud/spells-ready",
    "hud/speed-only",
    "hud/charging",
    "hud/frozen",
    "hud/acts-next",
    "hud/acts-in",
    "hud/plate",
    "hud/side/down",
    "hud/side/up",
    "hud/side/right",
    "hud/side/left",
    "hud/corpse",
    "hud/corpse-foe",
    "hud/buff-turns",
    "hud/buff-secs",
    "hud/teleport",
    "hud/no-one",
    "hud/on-self",
    "hud/on",
    "hud/skills",
    "hud/item-left",
    "hud/skill-ready-in",
    "hud/skill-recharge",
    "hud/skill",
    "hud/spell-charges",
    "hud/instant",
    "status/stunned",
    "status/stunned-text",
    "status/vanished",
    "abilities/ready-charges",
    "abilities/ready-spell",
    "abilities/ready",
    "abilities/ready-in-one",
    "abilities/ready-in",
    "abilities/none-left",
    "orders/used",
    "orders/no-target",
    "orders/aim-foe",
    "orders/aim-two",
    "orders/aim-swap",
    "orders/log",
    "orders/focused",
    "combat/respite",
    "combat/armored",
    "combat/dodge",
    "combat/resolve",
    "tap-move/strike",
    "tap-move/pushed",
    "timeline/round",
    "timeline/fits-both",
    "timeline/fits-move",
    "timeline/fits-skill",
    "timeline/fits-guard",
    "timeline/one-hero",
    "timeline/fit-move",
    "timeline/fit-skill",
    "pause/title",
    "pause/resume",
    "pause/auto-on",
    "pause/auto-off",
    "pause/log",
    "pause/settings",
    "pause/note",
    "pause/how-to-play",
    "pause/leave-crucible",
    "pause/keep-all",
    "pause/leave-confirm-one",
    "pause/leave-confirm",
    "pause/leave",
    "pause/retreat",
    "pause/keep-pct",
    "pause/retreat-confirm",
    "pause/log-empty",
    "coach/lesson",
    "camp-coach/kicker",
    "camp-coach/station/shop/title",
    "camp-coach/station/shop/text",
    "camp-coach/station/blacksmith/title",
    "camp-coach/station/blacksmith/text",
    "camp-coach/station/alchemist/title",
    "camp-coach/station/alchemist/text",
    "camp-coach/station/enchantress/title",
    "camp-coach/station/enchantress/text",
    "camp-coach/station/summon/title",
    "camp-coach/station/summon/text",
    "camp-coach/graduate/title",
    "camp-coach/graduate/text",
    "camp-coach/graduate/text-skipped",
    "camp-coach/graduate/ok",
    "camp-coach/adventure/title",
    "camp-coach/adventure/start",
    "camp-coach/adventure/text",
    "camp-coach/road/kicker",
    "camp-coach/road/title",
    "camp-coach/road/text",
    "camp-coach/road/camp-kit",
    "camp-coach/road/next-stop",
    "camp-coach/road/here-battle",
    "camp-coach/road/make-camp",
    "camp-coach/road/here-spot",
    "camp-coach/road/camp-here",
    "camp-coach/board/title",
    "camp-coach/board/text",
    "camp-coach/board/node",
    "camp-coach/tap-heroes",
    "camp-coach/tap-abilities",
    "camp-coach/tap-skill-hex",
    "camp-coach/tap-repair",
    "camp-coach/tap-buy",
    "camp-coach/tap-items",
    "camp-coach/tap-equip",
    "camp-coach/tap-learn",
    "camp-coach/tap-slot",
    "camp-coach/cart-potion",
    "camp-coach/repair/title",
    "camp-coach/repair/text",
    "camp-coach/repair/all",
    "camp-coach/potion/title",
    "camp-coach/potion/text",
    "camp-coach/potion/tap-potion",
    "camp-coach/codex/title",
    "camp-coach/codex/text",
    "camp-coach/equip/title",
    "camp-coach/equip/text",
    "camp-coach/equip/tap-slot",
    "camp-coach/equip/compare",
    "camp-coach/equip/again",
    "camp-coach/sunder/title",
    "camp-coach/sunder/text",
    "camp-coach/bolt/kicker",
    "camp-coach/bolt/title",
    "camp-coach/bolt/text",
    "camp-coach/tip/recipe",
    "camp-coach/tip/mend",
    "camp-coach/tip/draw",
    "camp-coach/tip/auto-equip",
    "camp-coach/tip/armor",
    "camp-coach/tip/here",
    "vendor/aetherist/name",
    "vendor/aetherist/refine",
    "vendor/aetherist/refine-caption",
    "vendor/aetherist/talk",
    "vendor/aetherist/buy-dust",
    "vendor/aetherist/buy-panel",
    "vendor/max",
    "vendor/costs",
    "vendor/needs",
    "vendor/aetherist/buy",
    "vendor/aetherist/buy-commit",
    "vendor/aetherist/refine-panel",
    "vendor/aetherist/refine-button",
    "vendor/aetherist/short",
    "vendor/aetherist/refine-commit",
    "vendor/alchemist/name",
    "vendor/alchemist/brew-caption",
    "vendor/alchemist/talk",
    "vendor/blacksmith/name",
    "vendor/blacksmith/forge",
    "vendor/blacksmith/forge-caption",
    "vendor/blacksmith/repair",
    "vendor/blacksmith/repair-caption-workshop",
    "vendor/blacksmith/repair-caption",
    "vendor/blacksmith/talk",
    "vendor/blacksmith/upgrade",
    "vendor/blacksmith/salvage",
    "vendor/enchantress/name",
    "vendor/enchantress/locked",
    "vendor/enchantress/enchant-caption",
    "vendor/enchantress/talk",
    "vendor/merchant/name",
    "vendor/merchant/buy-caption",
    "vendor/merchant/sell-caption",
    "vendor/merchant/talk",
    "camp/verb/brew",
    "camp/verb/enchant",
    "camp/verb/craft",
    "camp/verb/learn",
    "camp/tile/summon-circle",
    "camp/group/craft",
    "camp/group/journal",
    "callout/afterimage",
    "callout/anchored",
    "callout/braced",
    "callout/scuffed",
    "choir/answers",
    "choir/swells",
    "combo/rank",
    "callout/float",
    "callout/linked",
    "callout/echo",
    "callout/magnetize",
    "callout/redirect",
    "callout/sabotaged",
    "callout/crushed",
    "callout/substitution",
    "callout/stolen",
    "tame/tamed",
    "callout/tamed",
    "tame/resisted",
    "tame/bonded",
    "tame/bond",
    "tame/breaks-free",
    "callout/vanish",
    "callout/vault",
    "wanderer/needs",
    "wanderer/brought",
    "wanderer/joins",
    "wanderer/trusts",
    "wanderer/trust",
    "tempo/up",
    "tempo/down",
    "tempo/slowed",
    "tempo/hastened",
    "tempo/normal",
    "recruit/talk",
    "recruit/wants-more",
    "recruit/apart",
    "recruit/wants",
    "recruit/paid",
    "recruit/joins",
    "region/rule",
    "callout/click",
    "region/hazard-lands",
    "region/hazard",
    "region/lands",
    "region/lands-on-one",
    "region/lands-on",
    "callout/squish",
    "callout/broke-through",
    "callout/blocked",
    "callout/bashed",
    "callout/down",
    "callout/hatched",
    "wave/cleared",
    "wave/crucible-cleared",
    "wave/cleared-coins",
    "wave/coins",
    "wave/loot",
    "wave/joins",
    "wave/remains",
    "wave/rises",
    "wave/egg",
    "wave/hatches",
    "wave/unknown-foe",
    "callout/enraged",
    "wave/crucible-first",
    "wave/crucible-level",
    "wave/elites-one",
    "wave/elites",
    "wave/float",
    "wave/foes-one",
    "wave/foes",
    "wave/of",
    "wave/round",
    "wave/round-feed",
    "callout/revived",
    "mint/rule",
    "mint/mana",
    "callout/pushback",
    "callout/steady",
    "callout/stagger",
    "callout/haste",
    "turn/feed",
    "turn/banner",
    "cast/spell",
    "cast/on",
    "cast/down-line",
    "cast/charges",
    "cast/casts",
    "callout/charging",
    "callout/casting",
    "callout/clutch",
    "cast/clutch-play",
    "cast/targets",
    "mint/pincer",
    "mint/critical",
    "mint/interrupt",
    "mint/clutch",
    "mint/amplifier",
    "mint/guard",
    "mint/support",
    "mint/passive",
    "mint/armor",
    "mint/steal",
    "mint/item",
    "mint/aether",
    "mint/battle-start",
    "mint/carried",
    "mint/time-bank",
    "mint/pickup",
    "vendor/build-name",
    "vendor/no-recipes",
    "vendor/need-ingredients",
    "vendor/need-materials",
    "vendor/missing",
    "vendor/pick-recipe",
    "vendor/coming-later",
    "vendor/opens",
    "vendor/needs-rank",
    "vendor/spend",
    "vendor/verb-what",
    "vendor/build-cost",
    "vendor/the-facility",
    "vendor/build",
    "vendor/close-to-recipe",
    "vendor/requires-rank",
    "vendor/needs-facility",
    "vendor/blacksmith/first-forge",
    "vendor/blacksmith/first-armor",
    "vendor/alchemist/rarer",
    "vendor/blacksmith/upgrade-confirm",
    "vendor/blacksmith/salvage-empty",
    "vendor/blacksmith/salvage-help",
    "vendor/blacksmith/broken",
    "vendor/blacksmith/breaks-into",
    "vendor/blacksmith/salvage-commit",
    "vendor/blacksmith/repair-help",
    "vendor/blacksmith/repair-help-salvage",
    "vendor/blacksmith/repair-none",
    "vendor/blacksmith/repair-all",
    "vendor/blacksmith/repairs-on-one",
    "vendor/blacksmith/repairs-on",
    "vendor/blacksmith/all-sound-one",
    "vendor/blacksmith/all-sound",
    "vendor/blacksmith/no-wear",
    "vendor/blacksmith/cheaper-wait",
    "vendor/blacksmith/wear-cost",
    "vendor/blacksmith/salvage-instead",
    "vendor/blacksmith/salvage-over-repair",
    "vendor/blacksmith/destroy-commit",
    "vendor/enchantress/armor",
    "vendor/enchantress/weapons",
    "vendor/enchantress/worn-armor",
    "vendor/enchantress/no-armor",
    "vendor/enchantress/piece",
    "vendor/enchantress/bound",
    "vendor/enchantress/unbound",
    "vendor/enchantress/commit",
    "vendor/enchantress/pick",
    "vendor/enchantress/heading",
    "vendor/have-line",
    "vendor/enchantress/first-free",
    "vendor/enchantress/wagon",
    "vendor/enchantress/already",
    "vendor/enchantress/into",
    "vendor/enchantress/replaces",
    "vendor/row/buy",
    "vendor/row/sell",
    "vendor/row/talk",
    "vendor/row/exit",
    "shop/bargain",
    "shop/nothing-to-sell",
    "shop/sold-out",
    "shop/own",
    "shop/receive",
    "shop/pay",
    "shop/item",
    "shop/items",
    "shop/sell-commit",
    "shop/bare",
    "shop/sold",
    "shop/pick-piece",
    "shop/durability",
    "shop/used-warn",
    "shop/owned",
    "shop/buy-for",
    "vendor/aetherist/rate",
    "vendor/aetherist/rate-shards",
    "pincer/chain",
    "pincer/support-tag",
    "pincer-mana/heroes",
    "pincer-mana/clean",
    "pincer-mana/chain",
    "pincer-mana/gain",
    "beat/pincer",
    "beat/charge",
    "beat/cast",
    "beat/ability",
    "beat/lay-trap",
    "beat/bolt",
    "beat/strike",
    "beat/exclaim",
    "battle/actor-action",
    "outcome/ko",
    "outcome/ko-pct",
    "intent/up-to",
    "intent/a-foe",
    "intent/will-ko",
    "intent/ko-chance",
    "intent/next-hit",
    "input/wanderer",
    "input/tamed",
    "input/cant-move",
    "input/party-acted",
    "input/drop-marked",
    "input/heroes",
    "input/can-act-secs",
    "input/can-act",
    "input/move-any-secs",
    "input/move-any",
    "input/rally",
    "input/for-any-hero",
    "input/too-little",
    "input/times-up",
    "input/hold-secs",
    "input/shoving",
    "input/shoving-one",
    "pincer/callout-n",
    "pincer/callout",
    "input/shove",
    "input/shove-n",
    "input/shatter",
    "input/weapon",
    "input/shard-combo",
    "input/shard-combo-n",
    "input/shard-falls",
    "inspect/charges-left",
    "inspect/recharging-one",
    "inspect/recharging",
    "inspect/tap-to-aim",
    "inspect/spell-lands",
    "inspect/foe-spell-lands",
    "inspect/prone",
    "inspect/row-item",
    "inspect/row-skill-cd",
    "inspect/row-skill",
    "inspect/row-spell",
    "inspect/row",
    "inspect/empty-tile",
    "inspect/rule",
    "inspect/region-rule",
    "inspect/pickup-walk",
    "inspect/pickup-fades-one",
    "inspect/pickup-fades",
    "inspect/mark-blocks",
    "inspect/mark-harmful",
    "inspect/mark-counter",
    "inspect/marked-tile",
    "outcome/mana",
    "outcome/fills-one",
    "outcome/fills",
    "inspect/move-cancelled",
    "battle/shields-up",
    "battle/item-used",
    "pincer/chain-callout",
    "pincer/enemy",
    "pincer/feed",
    "pincer/feed-chain",
    "pincer/feed-enemy",
    "pincer/feed-enemy-chain",
    "pincer/support",
    "pincer/bond",
    "pincer/bond-damage",
    "amp/spawned",
    "amp/shoved",
    "amp/billboard",
    "callout/amplified",
    "camp/tile/bounties",
    "bounty/reward-tome",
    "bounty/wanted",
    "bounty/help",
    "bounty/empty",
    "bounty/variant",
    "bounty/reward",
    "bounty/sp-each",
    "bounty/claim",
    "bounty/hunting",
    "bounty/stop-confirm",
    "bounty/stop",
    "bounty/take",
    "camp/tile/crucible",
    "crucible/title",
    "crucible/intro",
    "crucible/first-wave",
    "crucible/first-wave-value",
    "crucible/horde",
    "crucible/horde-value",
    "crucible/pay",
    "crucible/pay-value",
    "crucible/foes",
    "crucible/families-one",
    "crucible/families",
    "crucible/show-names",
    "crucible/hide-names",
    "crucible/record",
    "crucible/best",
    "crucible/best-value",
    "crucible/none-yet",
    "crucible/runs",
    "crucible/runs-value",
    "crucible/team",
    "crucible/change-team",
    "crucible/cost",
    "crucible/enter",
    "camp/tile/bestiary",
    "bestiary/met",
    "bestiary/elsewhere",
    "bestiary/region-met",
    "bestiary/to-meet",
    "bestiary/tap",
    "bestiary/unknown",
    "bestiary/unmet-region-one",
    "bestiary/unmet-region",
    "bestiary/unmet-outside-one",
    "bestiary/unmet-outside",
    "bestiary/defeated",
    "bestiary/known",
    "bestiary/drops",
    "bestiary/speed",
    "bestiary/spd",
    "bestiary/stats",
    "bestiary/hp-at-1",
    "bestiary/eva",
    "bestiary/elements",
    "bestiary/abilities",
    "bestiary/known-all",
    "bestiary/known-elements",
    "bestiary/known-stats",
    "bestiary/known-speed",
    "bestiary/known-name",
    "camp/tile/caravan",
    "caravan/intro",
    "caravan/level",
    "caravan/now",
    "caravan/next",
    "caravan/crew",
    "caravan/maxed",
    "caravan/buy-confirm",
    "camp/value/set-up-camp",
    "camp/value/food",
    "camp/value/no-meal",
    "camp/tile/journey",
    "camp/value/stage",
    "camp/value/train",
    "camp/value/points",
    "camp/tile/heroes",
    "camp/tile/rest",
    "camp/tile/respec",
    "camp/tile/inn",
    "camp/tile/items",
    "camp/value/upgrades",
    "camp/tile/quests",
    "camp/value/to-hand-in",
    "camp/value/under-way",
    "camp/value/to-collect",
    "camp/value/hunting",
    "camp/tile/mercenaries",
    "camp/value/hired",
    "camp/tile/talk",
    "camp/value/new",
    "camp/tile/codex",
    "camp/tile/settings",
    "camp/tile/new-game-plus",
    "camp/tile/quit",
    "camp/value/endless",
    "camp/value/best-one",
    "camp/value/best",
    "vendor/nothing-to-say",
    "vendor/talk-to",
    "vendor/exit-camp",
    "vendor/exit-settlement",
    "bounty/banner",
    "bounty/float",
    "bounty/slain",
    "bounty/slain-float",
    "callout/clang",
    "callout/clang-n",
    "callout/shattered",
    "callout/armor-broken",
    "support/bond-tag",
    "support/feed",
    "support/feed-what",
    "support/float",
    "support/float-what",
    "combat/miss",
    "combat/feed-hit",
    "combat/feed-hit-from",
    "combat/crit",
    "combat/note",
    "combat/feed-heal",
    "combat/feed-defeated",
    "combat/tally-amp",
    "callout/too-heavy",
    "orders/callout-foe",
    "orders/callout",
    "orders/focus",
    "callout/rage",
    "callout/rule-breaker",
    "shard/falls",
    "shard/falls-magic",
    "shard/combo",
    "tap-move/cant-reach",
    "tap-move/pincer",
    "tap-move/pincer-n",
    "tap-move/secs",
    "aim/no-target",
    "slot/charging",
    "slot/recharging",
    "slot/none-left",
    "slot/silenced",
    "slot/cast-cap",
    "slot/locked",
    "slot/cant-act",
    "slot/too-little",
    "slot/no-targets",
    "slot/empty",
    "aim/picks-full",
    "aim/picked",
    "guest/talk",
    "guest/wanderer",
    "guest/tamed",
    "guest/guest",
    "abilities/none-yet",
    "abilities/hp",
    "abilities/ready-count",
    "hud/unknown-hp",
    "hud/evasion",
    "inspect/skills",
    "timeline/gap",
    "timeline/hero-turn",
    "timeline/you",
    "timeline/now",
    "common/cancel",
    "common/skip",
    "common/continue",
    "common/play",
    "common/equip",
    "common/equipped",
    "charselect/title",
    "charselect/hint",
    "charselect/lock-in",
    "charselect/every-hero",
    "charselect/party-complete",
    "charselect/locked-in",
    "charselect/chosen",
    "charselect/lock-in-ask",
    "charselect/tap-first",
    "credits/title",
    "credits/thanks",
    "demo/full-game",
    "demo/title-term",
    "demo/title-tip",
    "demo/skipped",
    "demo/skipped/lands",
    "demo/skipped/lands/tip",
    "demo/skipped/battles",
    "demo/skipped/battles/tip",
    "demo/skipped/council",
    "demo/skipped/council/tip",
    "demo/skipped/road",
    "demo/skipped/road/tip",
    "demo/buy",
    "demo/buy-term",
    "demo/buy-tip",
    "demo/soon",
    "demo/pledge",
    "demo/pledge-term",
    "demo/pledge-tip",
    "demo/replay",
    "demo/replay-tip",
    "demo/chapters",
    "demo/chapter",
    "demo/chapter-tip",
    "pioneer/title",
    "pioneer/thanks",
    "pioneer/pack",
    "pioneer/count",
    "pioneer/camp-kit",
    "pioneer/continue-tip",
    "pioneer/frame",
    "pioneer/frame-name",
    "pioneer/frame-tip",
    "pioneer/yours",
    "pioneer/equip-tip",
    "pioneer/frame-equipped",
    "saves/choose-slot",
    "saves/choose-save",
    "saves/slot",
    "saves/slot-damaged",
    "saves/slot-empty",
    "saves/slot-value",
    "saves/slot-note",
    "saves/restore",
    "saves/restored-none",
    "saves/restored-one",
    "saves/restored",
    "saves/overwrite-ask",
    "saves/overwrite",
    "saves/overwrite-damaged",
    "newgame/ask",
    "newgame/prologue-veteran",
    "newgame/prologue",
    "newgame/play-prologue",
    "newgame/drills-veteran",
    "newgame/drills",
    "newgame/play-drills",
    "newgame/skip-to-camp",
    "title/tagline",
    "title/start",
    "title/load",
    "title/profile",
    "title/settings",
    "title/about",
    "title/version",
    "title/continue-line",
    "title/demo-play",
    "title/demo-begin",
    "title/demo-play-tip",
    "title/demo-buy-tip",
    "about/version",
    "about/legal",
    "about/privacy",
    "about/terms",
    "about/notices",
    "profile/create-title",
    "profile/create-ask",
    "profile/create-name-note",
    "profile/create-settings-note",
    "profile/create",
    "common/back",
    "common/buy",
    "common/delete",
    "common/ok",
    "profile/list-title",
    "profile/choose",
    "profile/list-note",
    "profile/playing",
    "profile/rename",
    "profile/new",
    "profile/delete-ask",
    "profile/delete-ask-last",
    "profile/new-title",
    "profile/rename-title",
    "profile/name-ask",
    "profile/rename-ask",
    "profile/name-empty",
    "profile/name-invalid",
    "profile/name-taken",
    "profile/create-retry",
    "profile/rename-retry",
    "saves/export-title",
    "saves/export-ask",
    "saves/export-note",
    "saves/slot-n",
    "saves/export-empty",
    "saves/copy-code",
    "saves/import-title",
    "saves/import-ask",
    "saves/import-note",
    "saves/paste",
    "saves/into-slot",
    "saves/slot-free",
    "saves/slot-used",
    "saves/import-full",
    "saves/import",
    "saves/import-no-profile",
    "saves/import-pick",
    "saves/import-in-use",
    "saves/import-no-space",
    "settings/px",
    "wardrobe/title",
    "wardrobe/kind/frame",
    "wardrobe/kind/theme",
    "wardrobe/kind/backdrop",
    "wardrobe/no-wallet",
    "wardrobe/empty",
    "wardrobe/take-off",
    "wardrobe/equipped",
    "wardrobe/taken-off",
    "wardrobe/yours",
    "shop/short",
    "lucky/shards",
    "lucky/button",
    "lucky/pay-both",
    "lucky/spend",
    "variant/joins",
    "variant/hint",
    "variant/female",
    "variant/male",
    "commit/tap-ok",
    "commit/confirm",
    "commit/confirms",
    "common/done",
    "common/cant",
    "common/level",
    "common/begin",
    "hub/talk-new",
    "hub/rest-inn",
    "hub/well-rested-one",
    "hub/well-rested",
    "hub/break-camp",
    "hub/gossip",
    "hub/season-pass",
    "hub/season-claim",
    "hub/season-tier",
    "hub/next",
    "hub/recommended",
    "hub/progress",
    "hub/ngp-ask",
    "hub/fight",
    "hub/fight-cost",
    "hub/menu",
    "hub/quit-ask",
    "hub/quit",
    "hub/resume",
    "hub/camped-respec",
    "hub/camped",
    "hub/road-wounded-one",
    "hub/road-wounded",
    "hub/road-wounded-one-heal",
    "hub/road-wounded-heal",
    "hub/cast/shop/role",
    "hub/cast/shop/service",
    "hub/cast/blacksmith/role",
    "hub/cast/blacksmith/service",
    "hub/cast/alchemist/role",
    "hub/cast/alchemist/service",
    "hub/cast/aetherist/role",
    "hub/cast/aetherist/service",
    "hub/cast/enchantress/role",
    "hub/cast/enchantress/service",
    "hub/caravan",
    "hub/no-kit",
    "hub/inn-rested",
    "hub/camp-made-one",
    "hub/camp-made",
    "hub/title-ask",
    "hub/title",
    "hub/meals",
    "hub/meals-tip",
    "hub/meal-choose",
    "hub/meal-chosen",
    "hub/meal-tip",
    "settlement/townsfolk",
    "settlement/nothing-new",
    "settlement/new",
    "settlement/talk-tip",
    "settlement/offer",
    "settlement/quest-term",
    "settlement/quest-tip",
    "settlement/quiet",
    "settlement/replay",
    "settlement/crawl-term",
    "settlement/crawl-tip",
    "settlement/ware-one",
    "settlement/wares",
    "settlement/vendor-term",
    "settlement/vendor-tip",
    "settlement/restock-term",
    "settlement/restock-tip",
    "settlement/name",
    "region/cant-rest",
    "region/rested",
    "stage/battle",
    "stage/gone",
    "stage/battle-n",
    "stage/waves",
    "stage/enemy-level",
    "stage/state",
    "stage/cleared-hunt",
    "stage/cleared",
    "stage/new",
    "stage/travel",
    "stage/sets-out",
    "stage/stamina",
    "stage/stamina-cost",
    "stage/bounty",
    "stage/party",
    "stage/hero-line",
    "stage/no-party",
    "stage/change-party",
    "stage/locked",
    "stage/party-first",
    "stage/enter",
    "stage/bounty-clue",
    "stage/pick-region",
    "stage/region-cleared",
    "stage/region-cleared-rec",
    "stage/region-done",
    "stage/next",
    "stage/more-one",
    "stage/more",
    "stage/all-regions",
    "stage/completed",
    "stage/battles",
    "stage/row-open",
    "stage/row-locked",
    "stage/scouts",
    "stage/drops",
    "store/age-ask",
    "store/gate-ask",
    "store/rate",
    "store/about",
    "store/exchange-title",
    "store/max",
    "store/costs",
    "store/can-buy",
    "store/buy-title",
    "store/processing",
    "store/restore",
    "store/checking",
    "store/note-local",
    "store/note-flat",
    "store/quote",
    "store/exchange",
    "store/exchange-ask",
    "store/state/restoring",
    "store/state/processing",
    "store/no-answer",
    "season/title",
    "season/none",
    "season/claim-all",
    "season/tier-label",
    "season/all-reached",
    "season/xp-of",
    "season/earn",
    "season/premium-title",
    "season/premium-note",
    "season/buy",
    "season/short",
    "season/tier-n",
    "season/reached",
    "season/xp",
    "season/free",
    "season/premium",
    "season/claimed",
    "season/claim",
    "season/cant-claim",
    "season/unlock-ask",
    "season/unlocked",
    "shop/short-any",
    "shop/title",
    "shop/offers",
    "shop/tab/pass",
    "shop/tab/cosmetics",
    "shop/price",
    "shop/left",
    "shop/cosmetic",
    "shop/cosmetics",
    "shop/no-offers",
    "shop/no-offers-yet",
    "shop/got",
    "paywall/secs",
    "paywall/refill-ask",
    "paywall/refill",
    "paywall/resting",
    "paywall/stamina",
    "paywall/unlimited",
    "paywall/next",
    "paywall/ready-s",
    "paywall/ready-min",
    "paywall/ready-h",
    "paywall/no-job",
    "paywall/not-done",
    "paywall/fizzled",
    "paywall/refunded",
    "paywall/rested",
    "common/empty",
    "abtree/caption",
    "abtree/none",
    "abtree/new-folder",
    "abtree/hint",
    "abtree/rename",
    "abtree/remove-folder",
    "abtree/remove-empty",
    "abtree/remove-loose",
    "abtree/pinned",
    "abtree/pin",
    "abtree/pinned-hint",
    "abtree/file-in",
    "abtree/top-level",
    "abtree/up",
    "abtree/down",
    "abtree/moves-one",
    "abtree/moves",
    "abtree/rename-folder",
    "abtree/make",
    "abtree/name-count",
    "abtree/name-ask",
    "abtree/name-taken",
    "abilities/tab/known",
    "abilities/tab/items",
    "abilities/tab/passives",
    "abilities/locked",
    "abilities/bar",
    "abilities/slot-empty",
    "abilities/slot",
    "abilities/bar-hint",
    "abilities/move-left",
    "abilities/move-right",
    "abilities/arrange",
    "abilities/skill-hex",
    "abilities/clear-slot",
    "abilities/no-items",
    "abilities/swap",
    "abilities/tome-source",
    "abilities/not-found",
    "abilities/talents-source",
    "abilities/not-taught",
    "abilities/found-quest",
    "abilities/found-bounty",
    "abilities/found-clearing",
    "abilities/found-merchant",
    "abilities/found-drops",
    "abilities/found-drops-more",
    "abilities/found-chest",
    "abilities/locked-hint",
    "abilities/nothing-left",
    "abilities/own-kit",
    "abilities/passive",
    "abilities/passives-on",
    "abilities/passives-on-next",
    "abilities/passives-hint",
    "abilities/no-passives",
    "abilities/on",
    "abilities/off",
    "abilities/class-passives",
    "abilities/innate",
    "abilities/tomes",
    "abilities/read",
    "abilities/skill-cd",
    "abilities/cast-secs",
    "bonds/trust",
    "bonds/tier-trust",
    "bonds/now",
    "bonds/bonds",
    "bonds/none",
    "bonds/tier",
    "bonds/per-tier",
    "bonds/top",
    "bonds/resolve",
    "bonds/scene",
    "bonds/next",
    "bonds/cohesion",
    "bonds/pair",
    "equip/best-gear-on",
    "equip/auto",
    "equip/plan-line",
    "equip/now",
    "equip/then",
    "equip/enchanted",
    "equip/bag",
    "equip/remove",
    "equip/no-fit",
    "party/active",
    "party/reserve",
    "party/hp",
    "hero/change-look",
    "hero/hp",
    "hero/level",
    "hero/next-xp",
    "hero/skill-points",
    "hero/base",
    "hero/talents",
    "hero/gear",
    "hero/total",
    "hero/weapon",
    "hero/lore",
    "hero/armor-sets",
    "hero/no-sets",
    "hero/known",
    "hero/none-learned",
    "hero/proficiencies",
    "hero/no-profs",
)

# Choice tags the game's dialogue logic keys on (prose.config.json "tags"):
#   right-answer  the answer the game rewards: the Advice-quiz answer that earns a skill point (GrantSkillPoint).
#   conditional   a choice shown only when its gameplay Conditions hold (gold, a flag, the roster).
TAGS = ("right-answer", "conditional")

_SLUG_BAD = re.compile(r"[^a-z0-9]+")


# GG-T936: keys whose text may not exist yet (a Codex body falls back to its record's own words). Mirrors the game's
# ProseText.IsOptional: game_keys lists them (so an applied text is not an orphan), but a missing one is not reported.
OPTIONAL_PREFIXES = ("codex:", "crawl:story/")  # GG-T2929: storyline-owned crawls until authored


def is_optional(key: str) -> bool:
    return key.startswith(OPTIONAL_PREFIXES)


def codex_text_key(codex_key: str) -> str:
    """codex.json Key '<kind>:<id>' -> its body's text key 'codex:<kind>/<id>' (CodexDef.TextKey)."""
    kind, _, rest = codex_key.strip().partition(":")
    return f"codex:{kind}/{rest}" if rest else "codex:" + codex_key.strip()


def slug(s: str) -> str:
    """A stable id piece: lowercase, every run of other characters one '-', no edge dashes."""
    return _SLUG_BAD.sub("-", (s or "").lower()).strip("-")


def load(path: str):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def load_content(content_dir: str = CONTENT_DIR) -> dict:
    """The content files the conduit reads, by name ('classes', 'dialogues', ...). A missing file is an empty list
    (campaign: an empty object), so a partial fixture still loads."""
    out = {}
    for name in ("classes", "factions", "campaign", "stages", "dialogues", "quests", "glossary", "caravan",
                 "mercenaries", "items", "armorsets", "regionrules", "codex", "orders", "duos", "settlements"):
        path = os.path.join(content_dir, name + ".json")
        if os.path.isfile(path):
            out[name] = load(path)
        else:
            out[name] = {} if name == "campaign" else []
    # GG-T2929: storylines/index.json names each storylines/<id>.json (ContentDb.StorylineOrder)
    out["storylines"] = []
    index = os.path.join(content_dir, "storylines", "index.json")
    if os.path.isfile(index):
        for sid in load(index) or []:
            path = os.path.join(content_dir, "storylines", sid + ".json")
            if sid and os.path.isfile(path):
                out["storylines"].append(load(path))
    return out


# ------------------------------------------------------------------------------------------------ ids

def class_entity(class_id: str) -> str:
    return "class-" + slug(class_id)


def faction_entity(faction_id: str) -> str:
    return "faction-" + slug(faction_id)


def place_entity(theme_or_stage: str) -> str:
    return "place-" + slug(theme_or_stage)


def character_entity(name_or_id: str) -> str:
    return "character-" + slug(name_or_id)


def concept_entity(glossary_id: str) -> str:
    return "concept-" + slug(glossary_id)


def item_entity(item_id: str) -> str:
    return "item-" + slug(item_id)


SETTLEMENT_PREFIX = "settlement:"  # GG-T2730: SettlementDef.KeyPrefix


def settlement_key(s: dict) -> str:
    """A settlement's name key (SettlementDef.TextKey): its authored Name when that is a key, else settlement:<id>."""
    name = s.get("Name") or ""
    return name if name.startswith(SETTLEMENT_PREFIX) else SETTLEMENT_PREFIX + s["Id"]


def vendor_key(s: dict, v: dict) -> str:
    """A settlement vendor's name key (SettlementVendorDef.TextKey): its authored Name when that is a key, else
    settlement:<id>/vendor/<vendorId>."""
    name = v.get("Name") or ""
    return name if name.startswith(SETTLEMENT_PREFIX) else f"{SETTLEMENT_PREFIX}{s['Id']}/vendor/{v['Id']}"


def settlement_entity(settlement_id: str) -> str:
    return "place-" + slug(settlement_id)


def npc_id_for(name_or_id: str):
    """The camp NPC id for a speaker/giver name ('Lantern Merchant') or id ('merchant', 'smith'), else None."""
    if not name_or_id:
        return None
    if name_or_id in NPC_BY_NAME:
        return NPC_BY_NAME[name_or_id]
    if name_or_id in NPCS:
        return name_or_id
    if name_or_id == "smith":
        return "blacksmith"
    return None


# ------------------------------------------------------------------------------------------------ keys

def game_keys(content: dict) -> dict:
    """Every text key the gameplay data defines -> its kind. A text with any other key is an orphan."""
    keys = {}
    for d in content.get("dialogues") or []:
        if d.get("Id"):
            keys["dialogue:" + d["Id"]] = "conversation"
            if d.get("HasCrawl") or d.get("Crawl"):  # Phase 2: the record keeps only the HasCrawl marker
                keys["crawl:dialogue/" + d["Id"]] = "crawl"
    camp = content.get("campaign") or {}
    if isinstance(camp, dict):
        if isinstance(camp.get("Prologue"), dict):
            keys["crawl:prologue"] = "crawl"
        if isinstance(camp.get("Opening"), dict):  # GG-T1363: one key per page
            for n in range(1, len(camp["Opening"].get("Pages") or []) + 1):
                keys[f"crawl:opening/{n}"] = "crawl"
        if isinstance(camp.get("Ending"), dict):
            keys["crawl:ending"] = "crawl"
        for ch in camp.get("Chapters") or []:  # GG-T386 (replaces the retired crawl:<themeId>)
            if isinstance(ch, dict) and ch.get("Id"):
                keys["crawl:chapter/" + ch["Id"]] = "crawl"
        for t in camp.get("Themes") or []:  # GG-T1478: a region-entry crawl, where HasCrawl
            if isinstance(t, dict) and t.get("Id") and t.get("HasCrawl"):
                keys["crawl:region/" + t["Id"]] = "crawl"
    for c in content.get("classes") or []:
        if c.get("Id"):
            keys["class:" + c["Id"]] = "description"
            for n, ph in enumerate(c.get("BossPhases") or []):
                if isinstance(ph, dict):  # every boss phase announces itself
                    keys[f"bark:bossphase/{c['Id']}/{n}"] = "bark"
    for i in content.get("items") or []:
        if isinstance(i, dict) and i.get("Id"):
            keys["item:" + i["Id"]] = "description"
    for a in content.get("armorsets") or []:
        if a.get("Id"):
            keys["armorset:" + a["Id"]] = "description"
    for npc in NPCS:
        keys["npc:" + npc] = "description"
    for b in SHOP_BARKS:  # GG-T570
        keys["bark:shop/" + b] = "bark"
    for a in COMMANDER_ADVICE:  # GG-T1461
        keys["bark:commander/advice/" + a] = "bark"
    for u in UI_LINES:  # GG-T3159
        keys["ui:" + u] = "description"
    for key in description_keys(content).values():  # GG-T374: places, factions, crew
        keys[key] = "description"
    for r in content.get("regionrules") or []:  # GG-T359: a region rule's name and description
        if isinstance(r, dict) and r.get("Id"):
            keys["rule:" + r["Id"]] = "description"
    for o in content.get("orders") or []:  # GG-T1465: an order's name and tooltip, and the Commander's lines issuing it
        if isinstance(o, dict) and o.get("Id"):
            keys["order:" + o["Id"]] = "description"
            keys["bark:commander/order/" + o["Id"]] = "bark"
    for d in content.get("duos") or []:  # GG-T1310: a Duo support's label and line
        if isinstance(d, dict) and d.get("Id"):
            keys["duo:" + d["Id"]] = "description"
    for s in content.get("settlements") or []:  # GG-T2730: a settlement's name and its vendors' (name + short)
        if isinstance(s, dict) and s.get("Id"):
            keys[settlement_key(s)] = "description"
            for v in s.get("Vendors") or []:
                if isinstance(v, dict) and v.get("Id"):
                    keys[vendor_key(s, v)] = "description"
    for s in content.get("stages") or []:
        for w, wave in enumerate(s.get("Waves") or []):
            if s.get("Id") and isinstance(wave, dict) and (wave.get("SurpriseSpeaker") or wave.get("SurpriseLine")):
                keys[f"bark:surprise/{s['Id']}/{w}"] = "bark"
    for q in content.get("quests") or []:
        if q.get("Id"):
            keys["quest:" + q["Id"]] = "quest"
    for g in content.get("glossary") or []:
        if g.get("Id"):
            keys["glossary:" + g["Id"]] = "glossary"
    for u in content.get("caravan") or []:
        if u.get("Id") and (u.get("Crew") or u.get("Barks")):  # a crewed wagon has barks
            keys["bark:caravan/" + u["Id"]] = "bark"
    for m in content.get("mercenaries") or []:
        if m.get("Class"):
            keys[f"bark:merc/{m['Class']}/pitch"] = "bark"
            keys[f"bark:merc/{m['Class']}/renewal"] = "bark"
    for e in content.get("codex") or []:  # GG-T936: optional Codex bodies
        if isinstance(e, dict) and (e.get("Key") or "").strip():
            keys[codex_text_key(e["Key"])] = "description"
    for s in content.get("storylines") or []:  # GG-T2929: a storyline's own crawls (ProseText.Keys)
        if not isinstance(s, dict):
            continue
        end = s.get("End") or {}
        cards = [s.get("Open"), end.get("Card"), end.get("Page"), s.get("Pioneer")] + [c.get("Card") for c in s.get("Chapters") or [] if isinstance(c, dict)]  # GG-T2927: Page, the buy page's words; GG-T2937: Pioneer, the Pioneer Pack thank-you
        for key in cards:
            if key and key.startswith("crawl:story/"):
                keys[key] = "crawl"
    return keys


def theme_stage_ids(t) -> list:
    """A campaign theme's stage ids in order: its Entries whose Kind is Stage (GG-T2606), or the older Stages list."""
    entries = t.get("Entries")
    if entries is not None:
        return [e["Id"] for e in entries if isinstance(e, dict) and e.get("Kind") == "Stage" and e.get("Id")]
    return list(t.get("Stages") or t.get("stages") or [])


def campaign_stage_ids(content: dict) -> list:
    """(theme id, stage id) for every campaign stage the mapper emits as a place: in a theme's Stage entries, defined in
    stages.json, not a test stage. Campaign order."""
    camp = content.get("campaign") or {}
    stages = {s["Id"]: s for s in content.get("stages") or [] if isinstance(s, dict) and s.get("Id")}
    out = []
    for t in (camp.get("Themes") or []) if isinstance(camp, dict) else []:
        for sid in theme_stage_ids(t):
            if t.get("Id") and sid in stages and not stages[sid].get("IsTest"):
                out.append((t["Id"], sid))
    return out


def description_keys(content: dict) -> dict:
    """GG-T374: the description key of every place, faction and named character entity (entity id -> key), so each
    one the mapper emits has a text the player can look up (Prose's TEXT-OBLIGATION [undescribed]). Camp NPCs keep
    their npc:<id> key; classes, items and armor sets have their own."""
    out = {}
    camp = content.get("campaign") or {}
    for t in (camp.get("Themes") or []) if isinstance(camp, dict) else []:
        if t.get("Id"):
            out[place_entity(t["Id"])] = "place:" + t["Id"]
    for _, sid in campaign_stage_ids(content):
        out.setdefault(place_entity(sid), "place:" + sid)
    for s in content.get("settlements") or []:  # GG-T2730: a settlement is a place with its own name text
        if isinstance(s, dict) and s.get("Id"):
            out.setdefault(settlement_entity(s["Id"]), settlement_key(s))
    for f in content.get("factions") or []:
        if isinstance(f, dict) and f.get("Id"):
            out[faction_entity(f["Id"])] = "faction:" + f["Id"]
    for npc in NPCS:
        out[character_entity(npc)] = "npc:" + npc
    for u in content.get("caravan") or []:
        if isinstance(u, dict) and u.get("Crew"):
            out.setdefault(character_entity(u["Crew"]), "character:" + slug(u["Crew"]))
    out[character_entity(COMMANDER)] = "character:" + COMMANDER  # GG-T1591
    return out


def text_id(kind: str, key: str) -> str:
    """The text id for a key: the kind, then the key's game id(s) slugged (class texts keep 'class')."""
    scheme, _, rest = key.partition(":")
    if kind == "conversation":
        return "conversation-" + slug(rest)
    if kind == "description":
        return f"description-{slug(scheme)}-{slug(rest)}"
    return f"{kind}-{slug(rest)}"
