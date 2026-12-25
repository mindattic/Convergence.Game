# Convergence and Prose: the story conduit (GG-T355)

Owner, 2026-11-07: *"the Game handles gameplay, and Prose handles narrative"*; *"all dialog/conversations,
descriptions, screen crawls, everything is sourced from prose"*; *"everything will be assigned guids and retrieved at
compile time … its not hard coded into the game its pulled from a dedicated literary system."*

Convergence is a consumer of the Prose narrative engine (`D:\Projects\MindAttic\Prose`), universe **`gridgame`**
("GridGame"). The standard is Prose's [RFC 0017](../../Prose/docs/rfc/0017-game-data-conduit.md) and
[docs/CONDUIT.md](../../Prose/docs/CONDUIT.md). Gameplay (numbers, rules, stages, AI, balance) lives in this repo.
Story (canon entities and every word a player reads as story) lives in Prose. This repo never authors story.

## The flow

```text
content JSON ──tools/prose_map.py──> Data/Prose/gridgame.universe.json ──kit push──> Prose 'gridgame' (entities, edges)
                                                                                         │
                         the author writes and approves texts in Prose; agents only draft (RFC 0009)
                                                                                         │
Assets/Convergence/Resources/Content/Text/*.json <──tools/prose_apply.py── pending/ <──kit pull── published texts
                └──────────────── Data/Prose/applied.jsonl {id, version, hash, key, kind} ────────────────┘
```

| Piece | File | Notes |
|---|---|---|
| Config | `Data/Prose/prose.config.json` | consumer and universe `gridgame`, kinds, choice tags; committed |
| Key scheme | `tools/prose_keys.py` | shared by the mapper, the seed and the applier |
| Mapper | `tools/prose_map.py` | content JSON (read only) → interchange file (gitignored), deterministic, no balance numbers |
| Seed | `tools/prose_seed.py` | the game's words → `prose-text/1` drafts (the first seed, RFC 0017 §7); reads Content/Text since Phase 2 |
| Text tool | `tools/prose_text.py` | Phase 2: `check` (no story in gameplay JSON, every key has a text), the one-time `snapshot`, the Python join, `upsert_seed` for generators |
| Loader join | `Core/Content/ProseText.cs` | reads Content/Text into the models, placeholders and `TextRef` (id, GUID, version) |
| Applier | `tools/prose_apply.py` (+ `tools/test_prose_apply.py`, fixture `tools/fixtures/prose/`) | pending texts → `Content/Text/<kind>.json` |
| Build-time pull | `tools/prose-sync.ps1`, `tools/build.ps1`, `ConvergenceBuild.SyncProse` | kit pull + apply before every build |

Gitignored (local): `Data/Prose/*.universe.json`, `pending/`, `drafts/`, `outbox.jsonl`, `.kit/`. Committed: the config,
`applied.jsonl` and the applied texts under `Content/Text`.

## Commands

The kit runs by path from the Prose checkout (one copy, never vendored):

```powershell
$kit = 'D:\Projects\MindAttic\Prose\consumer-kit\kit.ps1'
& $kit validate                 # the universe file and any pending texts
& $kit push --map               # map, import (replace mode: retires game entities the content no longer has), round trip
& $kit pull --status published  # published texts newer than applied.jsonl -> Data/Prose/pending/
& $kit apply                    # tools/prose_apply.py writes Content/Text, the kit records applied.jsonl
& $kit status                   # entity and text counts on the Hub

python tools/prose_seed.py <dir>          # draft the game's current words (Content/Text joined on) for Prose
python tools/prose_text.py check         # no story text in gameplay JSON, every key has a text, no orphans
python tools/prose_text.py seed-missing --drafts <dir>   # seed only keys with no text yet; drafts for Prose
python ../Convergence.Studio/tools/prose_lorem.py --drafts <dir>              # GG-T387: every conversation's lines and labels as lorem ipsum
prose --texts-draft gridgame <dir>        # drafts; identical content changes nothing
python -m unittest tools/test_prose_apply.py   # the applier's tests (run only when the owner asks)
```

**Approval is the owner's** (RFC 0009; agents never approve or publish).

> **WARNING: every approve or publish command must name a batch (`--batch <batch>`).** Without it, `--texts-approve-all`
> takes the newest draft of **every** text of that kind that is waiting, including about 900 older drafts. They carry
> retired words (such as "Manalith") and at least one lorem ipsum text, and publishing them replaces finished words in
> the next build. The same applies to `--texts-publish-all`, and to `--texts-publish` run with no text ids.
> Never pass `--batch lorem-387` (placeholder conversations, below).

A batch is the tag its drafting pass gave `prose --texts-draft ... --batch <batch>`. It is named on the ticket that
drafted the words, normally as the ticket id, the same as its folder under `Data/Prose/drafts/`. Do one batch and one
kind at a time, dry run first, and read the list before publishing. The publish line takes exactly the dry run's flags.

```powershell
cd D:\Projects\MindAttic\Convergence.Game
prose --texts-approve-all gridgame --kind crawl --batch <batch> --by <name> --dry-run
prose --texts-approve-all gridgame --kind crawl --batch <batch> --by <name> --publish
# likewise --kind conversation | description | quest | glossary | bark; narrow further with --prefix item: or --about class-lich
```

## Dialogue trees (GG-T1295, GG-T1589)

A conversation is authored in one readable file, `Data/Dialogue/<id>.tree`, and `tools/dialogue_tree.py` (standard
library only) moves it between that file and the game's data. The tool's docstring is the format reference; this is the summary.

| Command | Does |
|---|---|
| `python tools/dialogue_tree.py compile [TREE ...] [--drafts DIR]` | Tree to its `dialogues.json` entry (merged by `Id`, the rest of the file untouched), its words as **seed** texts in `Content/Text`, and `prose-text/1` drafts in `DIR` (default `Data/Prose/drafts/dialogue`). Lints first and refuses a tree with an error. |
| `python tools/dialogue_tree.py decompile ID [ID ...] [--out Data/Dialogue]` | A `dialogues.json` entry plus its texts back to `<out>/<id>.tree`. |
| `python tools/dialogue_tree.py lint [TREE ...]` | Unreachable nodes, dangling `next`, stranded choices, farmable effects on a loop, the Trust and cohesion range each path reaches, orphaned Prose dialogue keys. |

With no `TREE`, every `Data/Dialogue/*.tree`.

```
dialogue talk_quiz_knight
title: Advice
trigger: Talk knight                 Kind [Id] [Other] [level=N]
when: QuestAvailable q_bridge         a dialogue condition (one per line)
once                                  Talk only: play once
backdrop: desert
crawl: A paragraph of the opening crawl (one per line; any crawl line sets HasCrawl)
speaker hero $with                    Id Class [name="Display name"] [portrait=class]; Class "-" for none
start: ask                            defaults to the first node

node ask hero                         Id Speaker
  The line, wrapped over as many lines as it needs.
  do: AddTrust $with 5                an effect when the node is reached
  -> next                             auto-advance (no choices); none ends the dialogue
  * A reply -> right                  a choice: label, then where it goes (no arrow ends the dialogue)
    if: TrustAtLeast $with 20         a condition for offering it
    do: GrantSkillPoint $with         an effect of taking it
```

Indentation is two spaces; `#` starts a comment line. A condition or effect is `Type [Id] [Other] [Amount] [role=Role]`:
the first word is `Id`, a second is `Other` (the pair's second hero for `AddCohesion` / `CohesionAtLeast`), an integer
is `Amount`. The words are the game's (`DialogueRunner`, `ContentModels`; BIBLE 27.1). A node's text and a choice's label
go to Prose, never to `dialogues.json`.

Trigger kinds: `ThemeStart`, `StageCleared`, `Talk`, `Recruit`, `LevelReached`, `StageStart`, and the bond
and roster kinds `Trust` (`Id` hero, tier in `level=`, GG-T1298), `Cohesion` (`Id` and `Other`, tier in `level=`,
GG-T1298), `Founding` (no `Id`), `Joined` (`Id` a hero class or faction, or none; binds `$hero`, GG-T1593) and
`Prologue` (`Id` a prologue onboarding step from `DialogueDef.PrologueSteps`, a drill's number in `level=`, GG-T2066;
the trees are `Data/Dialogue/prologue_*.tree`, the beats in [STORY_SLICE.md](STORY_SLICE.md)).  A `Cohesion` tree writes
`trigger: Cohesion knight mage level=2`.

## Placeholder conversations (GG-T387, 2026-11-16)

Owner: "set up all the lorem ipsum for story crawls and conversations". Every `dialogue:<id>` text (story beats, Camp
talks, Advice quizzes, wanderer talks) is lorem ipsum, written by `Convergence.Studio/tools/prose_lorem.py`: the game's own records give
the node ids, speakers, `next`, choice order and tags (via `prose_seed.conversation`), so the game plays the same flow;
each line keeps roughly its old word count, and each choice label is a short phrase behind a marker (`A ·`, `B ·`, `C ·`).
It writes seeds through `prose_text.upsert_seed` (never over a Prose-applied text) and drafts that went to Prose as
batch `lorem-387` (`prose --texts-draft gridgame <dir> --by claude --batch lorem-387`): v2 of every conversation (v3 for
one). **Why the build's pull can't bring the retired words back:** `prose-sync` pulls only published texts, nothing is
approved or published yet, and approval in Prose only ever takes a text's newest draft, which is now the lorem one. The
retired words survive only as older versions in Prose's history. Dialogue crawls (`crawl:dialogue/*`) are crawls and are
not touched by it.

## Keys

A text's `key` is the game's lookup handle; it keeps the game's own ids verbatim. The text id is the kind plus those
ids slugged. A key exists exactly when the gameplay record it names exists (`prose_keys.game_keys`), which is how the
applier tells an orphan from a text to apply.

| Kind | Key | Text id | Gameplay record (the words were here before Phase 2) |
|---|---|---|---|
| conversation | `dialogue:<dialogueId>` | `conversation-<id>` | dialogues.json, every dialogue (title, nodes, choices) |
| crawl | `crawl:opening/<n>`, `crawl:ending` | `crawl-opening-<n>`, `crawl-ending` | campaign.json Opening.Pages (one key per page) / Ending |
| crawl | `crawl:<themeId>` | `crawl-<themeId>` | campaign.json Themes[].Crawl |
| crawl | `crawl:dialogue/<dialogueId>` | `crawl-dialogue-<id>` | a dialogue's Crawl (the level-10 interlude) |
| description | `class:<classId>` | `description-class-<id>` | classes.json Description (short) and Lore (long): hero blurbs, enemy and Bestiary text |
| description | `item:<itemId>` | `description-item-<id>` | items.json Description, every item |
| description | `armorset:<setId>` | `description-armorset-<id>` | armorsets.json Description |
| description | `skilltree:<treeId>`, `skillnode:<nodeId>` | `description-skilltree-…`, `description-skillnode-…` | skilltrees.json |
| description | `npc:<npcId>` | `description-npc-<id>` | the camp NPC's blurb (innkeeper, blacksmith, alchemist, enchantress, merchant) |
| description | `place:<themeId>` | `description-place-<id>` | a campaign region (GG-T374), shown under its expedition header on the stage select; seeded from the crawl's first paragraph |
| description | `place:<stageId>` | `description-place-<id>` | a campaign stage (in a theme's Stages, not `IsTest`); seeded "A battlefield of <region>." |
| description | `settlement:<id>` | `description-settlement-<id>` | a settlement (settlements.json, GG-T2730): payload `name` is its shown name (`SettlementDef.Title`), `short` its blurb; the record's `Name` holds this key |
| description | `settlement:<id>/vendor/<vendorId>` | `description-settlement-<id>-vendor-<vendorId>` | a settlement's own vendor: `name` is the vendor's shown name (`SettlementVendorDef.Title`) |
| description | `faction:<factionId>` | `description-faction-<id>` | factions.json, every faction; shown in the post-battle wanderer box; seeded from the mapper's summary |
| description | `character:<crew>` | `description-character-<crew>` | caravan.json `Crew`, a named character with no class or npc key; `<crew>` is the crew name slugged (its entity id without `character-`); shown on the Caravan card |
| description | `ui:<id>` | `description-ui-<id>` | the interface's own words (GG-T3159): toasts, hints and help, the battle tutorial's lessons, the dev Settings rows; `ProseText.UiIds` / `prose_keys.UI_LINES`, payload `short` (+ `context` for the author), any `{token}` filled where shown (`UiText.Get`, `ManaText.Points`) |
| quest | `quest:<questId>` | `quest-<id>` | quests.json Name, Giver, Summary, TurnIn |
| glossary | `glossary:<glossaryId>` | `glossary-<id>` | glossary.json Term, Aliases, Text |
| bark | `bark:caravan/<upgradeId>` | `bark-caravan-<id>` | caravan.json Barks (the wagon's crew) |
| bark | `bark:merc/<classId>/pitch`, `…/renewal` | `bark-merc-<class>-pitch` | mercenaries.json Pitch, Renewal |
| bark | `bark:bossphase/<classId>/<n>` | `bark-bossphase-<class>-<n>` | classes.json BossPhases[n].Announce |
| bark | `bark:surprise/<stageId>/<wave>` | `bark-surprise-<stage>-<wave>` | stages.json Waves[wave].SurpriseLine |

**Stays in the game** (UI and mechanics, not story): unit, item, ability, theme and stage names (Prose holds them as
entity names; the game owns the ids), ability Description and Trigger.Callout, class Card and Support.Label, item
PassiveName/PassiveDescription, caravan Description and level text, pickups, bounties, encounters and Credits.txt.
The battle tutorial's lessons are `ui:tutorial/<lesson>/title|short|text|example|hint` (GG-T3161); its system popups
`ui:tutorial/system/<id>/title|text`, its chrome (`tutorial/lesson-of`, `drill-of`, `next-wave`, `got-it`, `next`,
`skip`, `new`), the battle coach captions `ui:coach/*`, the Power Amplifier card `ui:amp/*` and the pause menu's dev
rows `ui:pause-dev/*` (GG-T3162). The camp coach is `ui:camp-coach/*` (station, graduation, Journey, road,
repair, potion, Codex, equip, Sunder and tome lessons, their captions and the camp station tips;
`camp-coach/station/<id>/title|text`), with the default lesson kicker `ui:coach/lesson` (GG-T3163).
The camp vendors (GG-T3165): each vendor page's name, service rows, captions and Talk line `ui:vendor/<vendor>/*`
(`aetherist`, `alchemist`, `blacksmith`, `enchantress`, `merchant`; the Aurasmith's Buy and Refine pages too), shared
vendor labels `ui:vendor/max|costs|needs`, the station verbs `ui:camp/verb/brew|enchant|craft|learn` (row labels,
recipe chips and buttons, camp tip captions), the Summon Circle tile `ui:camp/tile/summon-circle` and the Craft and
Journal buttons `ui:camp/group/craft|journal`; tile and button names stay in code, and the coach's Tap captions read
the same keys as the tiles.
The rest of the camp vendor screens (GG-T3170): shared vendor lines `ui:vendor/*` (`build`, `build-name`, `build-cost`, `spend`, `verb-what`, `need-ingredients|materials`, `coming-later`, `opens`, `needs-rank`, `requires-rank`, `needs-facility`, `have-line`, `missing`, `pick-recipe`), the Blacksmith's salvage and repair lines `ui:vendor/blacksmith/*`, the Enchantress screen `ui:vendor/enchantress/*`, the Aurasmith's rate note `ui:vendor/aetherist/rate|rate-shards`, the shop `ui:shop/*`, and the shared vendor rows `ui:vendor/row/buy|sell|talk|exit` (also the Buy and Sell page titles and commits), looked up by row id; singular and plural lines are separate keys.
The camp journal screens and tile labels (GG-T3173): the bounty board `ui:bounty/*`, the Crucible `ui:crucible/*`, the Bestiary `ui:bestiary/*`, the Caravan `ui:caravan/*`, the camp tiles `ui:camp/tile/*` (also the Bounties, Crucible, Bestiary and Caravan titles; the keeper tiles read `ui:vendor/<vendor>/name`) and their values `ui:camp/value/*`, read by Meta's CampMenu through `ContentDb.Ui`, and the vendor captions `ui:vendor/nothing-to-say|talk-to|exit-camp|exit-settlement`, filled by the App's VendorPage where Meta leaves them null; ids stay in code.
The front door (GG-T3166): shared buttons `ui:common/*` (`cancel`, `skip`, `continue`, `play`, `equip`, `equipped`; `common/open` as before), Character select `ui:charselect/*`, the Credits `ui:credits/*`, the demo's full-game page and chapter list `ui:demo/*` (what the demo skipped `demo/skipped/<id>` and `/tip`, read by id), the Pioneer card `ui:pioneer/*`, save slots `ui:saves/*`, the new-game question `ui:newgame/*`, the Title menu `ui:title/*`, About `ui:about/*` and Create Profile `ui:profile/create*`; tip and element ids stay in code.
The hub (GG-T3180): shared `ui:common/done|cant|level|begin`; the Camp page, banner, menu, caravan cast (`hub/cast/<dest>/role|service`, read by destination id) and meals `ui:hub/*`; the settlement section `ui:settlement/*`; RegionScreen's rest toasts `ui:region/cant-rest|rested`; the stage card and Journey list `ui:stage/*`. Reuses `camp/tile/*`, `camp/value/set-up-camp` and `battle/back`.
The heroes tabs (GG-T3182): the Abilities page `ui:abilities/*` (the pages under it `abilities/tab/*`, the Locked page's sources `abilities/found-*`), the drill-down's hero page and page names `ui:hero/page/*` (GG-T3817), the Abilities sheet arranger `ui:abtree/*`, Trust, Bonds and Cohesion `ui:bonds/*`, the Equipment pages `ui:equip/*`, the Party page `ui:party/*` (its card buttons `hero/page/swap-in|swap-out`) and the Status page and the pages under it `ui:hero/*` (GG-T3820); shared `ui:common/empty`. Reuses `common/cancel|level`, `battle/move` and `hud/skill|instant`; element and tab ids stay in code.
The items and hero screens (GG-T3183): the Items screen and item detail `ui:items/*` (type labels `items/type/*`, ring and earring slots `items/slot/*`), the Level up fanfare `ui:levelup/*` and the Quests screen `ui:quests/*`. Reuses `common/level|skip|done`, `hero/weapon|gear` (`hero/talents` went with the board, GG-T3636); element, glossary and giver ids stay in code. The Mercenary screen filed as GG-T3187.
The Mercenary screen (GG-T3187; its SkillHex twin and `ui:hex/*` went with the board, GG-T3636, the guided first lesson card keeping `ui:lesson/*`): the Recruit screen, hire sheet and renewal `ui:merc/*`. Reuses `common/empty` and `stage/battles`; plurals as -one twins; stat ids and class ids stay in code.
Region travel (GG-T3181): the Journey road, its stop sheets, wounds banner, rest and camp confirms and payouts `ui:travel/*`, and the road's glossary cards `ui:road/<key>` (term) with `ui:road/<key>/<tip>` (text; `text` by default), read by `Road(key, tip)` so the card id stays `road-<key>`. Reuses `camp/tile/journey`, `region/rested`, `travel/road-closed`, `stage/cleared|new|locked`, `common/play` and `hex/points(-one)`; plurals as -one twins; the major's state id (boss, cleared, town, battle) and glossary ids stay in code.
Profiles, Wardrobe and UI helpers (GG-T3179): more shared buttons `ui:common/*` (`back`, `buy`, `delete`, `ok`), the Profiles list and name form `ui:profile/*`, the save transfer screens `ui:saves/*`, Settings' `ui:settings/px`, the Wardrobe `ui:wardrobe/*` (its sections `wardrobe/kind/<kind>`, read by cosmetic kind), the lucky craft `ui:lucky/*`, the hero look picker `ui:variant/*` and the commit bar `ui:commit/*`; element ids stay in code.
The store screens (GG-T3178): the Shard Store `ui:store/*` (its status lines `store/state/*`), the Season Pass `ui:season/*`, the Shop and its offers `ui:shop/*` (`shop/tab/*` for its tabs) and the paid jobs `ui:paywall/*`, read in Meta's Paywall through `ContentDb.Ui`; shared `ui:common/*` and `shop/short`. Microtransactions stay in code, switched off; product and element ids stay in code.
The results screens (GG-T3184): PostBattleScreen's outcome, Crucible, withdrawal and drill results, carried box, last hits, combo, bond, loot, tame and wanderer rows `ui:results/*`; reuses `common/continue|back`, `mint/mana`, `hub/season-pass`, `bonds/bonds|tier` and `wave/loot`. Element ids and the compared "Clutch Play: " prefix stay in code.
The summon, story and dialogue screens (GG-T3185): SummonScreen, SummonReveal and SummonHistory `ui:summon/*`, DrillPicker `ui:drill/*`, the dialogue bond chips `ui:dialogue/bond/*`, the Talk list `ui:talk/*` and the window editor `ui:windows/*`; reuses `common/skip|continue|done|delete|cancel|equip`, `results/next`, `camp/tile/mercenaries|talk|items`, `commit/confirm` and `season/premium`. Element ids, theme ids and the stored "Custom {n}" default theme name stay in code; story beats, crawl pages and dialogue lines are Prose content already.
The Camp hints and leftover labels (GG-T3175): the make-camp, opens and joins hints `ui:camp/hint/*`, the results screen's unlock lines `ui:camp/arrival/*`, the Heroes tile's `camp/value/ability-ready`, the settlement vendor's fallback name and Buy caption `ui:vendor/settlement/*` and the nav's `ui:nav/home` (the other nav tabs reuse `camp/tile/journey|heroes`, `summon/recruit` and `shop/title`). A destination shut on the road is flagged `CampDestination.WaitsForCamp`, not compared by its text.
The Meta action results (GG-T3186): each generic Result message the Meta systems repeat (Paywall, Caravan, Crafting, Shop, Repair, Mercenaries, Quests, RestedPool and the rest) is one shared key `ui:result/<message>` (`result/not-enough-gold`, `result/already-under-way`, `result/the-party-is-rested`, ...); Paywall.Start and RestedPool take the ContentDb.
The one-off Meta action results (GG-T3188): each Result message a single Meta system gives (AutoEquip, Bounties, Caravan, Checkpoints, Quests, Abilities, Equipment, Summon and the rest) is its own key `ui:result/<message>` (`result/pick-a-hero`, `result/nothing-to-sell`, `result/no-one-here-sells-that`, ...); DiamondExchange.CanPay|Pay, CampKits.MakeCamp, CampRestService.Rest and Abilities.Swap take the ContentDb.
The interpolated Meta action results (GG-T3190): each Result message that carries a name or number is a whole template `ui:result/<message>` with {tokens} (`result/shards-short` "Not enough {shards}: {n} more, or {gold} G to exchange", `result/added-with-nodes`, ...), a count's singular a `-one` twin; Party.Toggle takes the ContentDb, and Summon reuses `variant/joins`.
The last Meta rest lines (GG-T3191): `result/camp-made-fully-rested` and `result/the-party-rests-at-camp` for every camp rest, Checkpoints.RestedLine reads `result/the-party-is-fully-rested` and its news is `result/rested-news` "{rested}. {news}"; a banner pull's lines `result/pull-echo|pull-fragments|pull-refunded`; a quest's reward pieces `result/paid-*`; Settings' `settings/replay-tutorials` and `settings/lessons-reset`.
Core's battle callouts (GG-T3193): an AnnounceEvent Core gives an Id is worded `ui:announce/<id>` (`announce/too-heavy`, `announce/blocked-wall`, `announce/missed`, ...), and a DamagedEvent's own note is NoteId, worded `ui:note/armored|warded|life-price|dev`; the App compares the ids, never the text.
Core's callouts with names and numbers (GG-T3196): AnnounceEvent.Args fill the `ui:announce/<id>` template, `{name}` (a unit, worded by the App from its id), `{ability}`, `{item}`, `{set}`, `{remains}`, `{victim}`, `{target}`, `{mana}`, `{turns}` (`announce/echo`, `announce/fallen`, `announce/armor-shatters`, ...); only content-authored lines (a wave's line, a phase's announce, a tame's refusal) keep AnnounceEvent.Text.
Core's refusals and rule-break banners (GG-T3197): AbilityRefusedEvent.Reason is an id worded `ui:refuse/<id>` (`refuse/too-little-time`, `refuse/already-acted`, `refuse/no-room`, ...), and so is a refusal's echo over its caster (AnnounceEvent.Refusal); a RuleBrokenEvent's Id and Args fill `ui:rulebreak/<id>` (`rulebreak/arrives-axis-ward`, `rulebreak/ward-shatters`, ...). The App compares ids (`rb.Id == "ward-shatters"`), never the text.
Core's last reasons (GG-T3198): `Taming.WhyNot` returns an id worded `ui:tame/why/<id>` (shown via AnnounceEvent.Untameable); `BattleEngine.OrderRefusal` and OrderRefusedEvent.Reason are ids worded `ui:orders/refuse/<id>`, except `used` (`ui:orders/used`) and Regroup's `wont-budge` (`ui:announce/wont-budge`). The ability slot panel's blocked states that read the same as a refusal use `ui:refuse/*` (`still-charging`, `recharging`, `none-left`, `silenced`, `too-many-spells`, `cant-act`); `ui:slot/*` keeps only the lines that differ (`empty`, `locked`, `no-targets`, `too-little`).
Core and Meta helpers (GG-T3200): `EnemyPlanner.Describe`/`DescribeBrain` take ContentDb and read `ui:planner/targeting/<targeting>` and `ui:planner/brain/<brain>` (enum names lower-cased, Auto as closest); `StageDef.GoalText(c)` reads `ui:goal/*` (counts from `goal/one-blow|blows|one-turn|turns`); `Domestication.WhyNot` reads `ui:domesticate/why/*` and `Tomes.WhyNot` `ui:tome/why/*`; ActionBeganEvent.Id (`move`, `shield`, `talk`) is worded `ui:action/<id>`, Label is only an ability's name.
Trigger sentences (GG-T3203): `TriggerText.KindLabel(c, a)` reads `ui:trigger/kind/<passive|reactive>`; `Describe` builds the rule from `ui:trigger/on/*` (when), `ui:trigger/effect/*` (what, with `ui:trigger/who/*`), `ui:trigger/if/*` (conditions), the sentence templates `ui:trigger/when|when-if|while|chance|luck|extras` and the limits `once-per-action|once-per-battle|rests-one|rests`; lists fold through `ui:trigger/and` and `ui:trigger/or`. [Bracketed] glossary terms stay in the text; numbers are formatted in code.
Aim help (GG-T3202): `TargetText.How(c, a)` and `Who(c, a)` take ContentDb and read `ui:aim/how/<id>` and `ui:aim/who/<id>`; the reach (`ui:aim/reach/*`), area (`ui:aim/area/*`, singular `-1` keys) and tag limit (`ui:aim/only`, leading space) fill {reach}, {area} and {only}; a picked or area target phrase sits in `ui:aim/who/sentence` or `aim/who/swaps`.
Labels (GG-T3204): the inspect card's `ui:inspect/how-it-targets` and `inspect/who-it-targets` (trailing space), the Settings subtitle `ui:settings/profile` ({name}) and the Codex toast `ui:codex/new-entries` ({n}), `codex/new-entry` and `codex/new-entry-named` ({title}).
The battle chrome (GG-T3164): the description panel `ui:panel/*` (Info tips `panel/tip/*`), commit verbs
`ui:verb/use|cast|perform` (also inside `coach/tap`), aim nouns `ui:aim/*`, shared buttons and lines `ui:battle/*`
(`close`, `back`, `cancel`, `move`, `ask`, `info`, `abilities`, `now`), unit cards and the skills panel `ui:hud/*`,
status names `ui:status/*`, Abilities sheet slot states `ui:abilities/ready*|none-left`, commander orders
`ui:orders/*`, combat floats `ui:combat/*`, the tap move card `ui:tap-move/*`, the timeline `ui:timeline/*` and the
pause menu `ui:pause/*`. Counts that read differently for one keep a `-one` twin (`panel/tap-move-one`).
The battle callouts and floats (GG-T3168): board callouts `ui:callout/*`, the Choir `ui:choir/*`, combo rank
`ui:combo/rank`, taming `ui:tame/*`, wanderers `ui:wanderer/*`, tempo `ui:tempo/*`, neutrals `ui:recruit/*`, region
rules and hazards `ui:region/*`, wave banners and floats `ui:wave/*`, Momentum gain sources `ui:mint/*`, turn lines
`ui:turn/*` and foe casts `ui:cast/*`.
Its second part (GG-T3172): pincer cards, callouts, feed and Momentum lines `ui:pincer/*` and `ui:pincer-mana/*`, foe
action labels `ui:beat/*`, the intent line `ui:intent/*`, drag and turn banners `ui:input/*`, sheet, card and
examine lines `ui:inspect/*`, outcome tags `ui:outcome/*` and the amplifier's lines `ui:amp/*`.
Its third part (GG-T3174): bounty lines `ui:bounty/*`, support lines `ui:support/*`, shard lines `ui:shard/*`,
ability slot states `ui:slot/*`, tap-move lines `ui:tap-move/*`, the guest tags `ui:guest/*`, and more `ui:combat/*`,
`ui:callout/*`, `ui:orders/*`, `ui:aim/*`, `ui:abilities/*`, `ui:hud/*`, `ui:inspect/*` and `ui:timeline/*` lines.

**Conversations carry words and shape only.** Node ids, `next`, and choice order are kept so the game can join the text
back onto its own records. Triggers, conditions, effects, speaker classes and portraits stay in dialogues.json.
Speakers are `$placeholders` (`$hero`, `$with`, `$lead`, `$recruit`) or entity ids (`class-<id>`, `character-<npc>`).
Choice **tags** carry the meaning the game's logic keys on:

- `right-answer`: the Advice-quiz answer that grants XP (the game of wits and its wanderer talks are gone,
  GG-T2750).
- `conditional`: a choice the game shows only when its Conditions hold.

## Entities

`tools/prose_map.py` writes the game-owned entities. Ids are stable and type-prefixed:

- `class-<id>` for every class: team, role, boss and traits. A hero is `member-of` its faction, an enemy is
  `found-in` the regions whose stages field it, and a boss `guards` its finale stage.
- `faction-<id>` for each hero faction in factions.json.
- `place-<theme>` for each region, and `place-<stage>` for each stage, which is `part-of` its region.
  - **Travel geography:** each region is `road-to` the next in campaign order (the main route, then into the
    postgame) and `contains` its stages.
  - A postgame region `extends` the main region its stages belong to.
  - The stated facts in `ADJACENCY`: the Still is `foot-of` Halcyon, the Cathedral `top-of` it, and the Underspire
    `beneath` it.
  - All of this is derived from campaign order, so it stays right as chapters are added.
- `character-<id>` for the camp NPCs and the caravan crew.
- `concept-<id>` for each glossary term.
- `armorset-<id>` for each armor set, and `item-<id>` for every item (a set piece is `part-of` its set).

**Every place, faction and character has a description** (GG-T374). Prose's verifier raises `TEXT-OBLIGATION
[undescribed]` when a story text names an entity that no `description` text is `about`. `prose_keys.description_keys`
gives each place, faction and character entity its key (`place:`, `faction:`, `npc:` for camp NPCs, `character:` for the
crew); the mapper refuses to write an entity without one, and `prose_text.py check` reports it. The game joins them into
`ContentDb.PlaceBlurbs`, `FactionBlurbs` and `CrewBlurbs` (a missing key shows the placeholder). New keys get their seed
with `python tools/prose_text.py seed-missing --drafts <dir>`, which only fills keys that have no text yet, then
`prose --texts-draft gridgame <dir> --batch <tag>`.

The universe record's setting, logline and rules (`UNIVERSE_RECORD` in `tools/prose_map.py`) are a short seed of the
owner's canon, "the Somnolith" (2026-11-21, amended GG-T577), which retires "Under Morrow" and "A War in Heaven". The
canon itself is Prose's UniverseCanon sections for `gridgame` (preamble, GG-SOMNOLITH, GG-ONE-LIGHT, GG-WHY-NOW,
GG-PEOPLES, GG-ARC), written with `prose --set-canon-section` (no approval step); `Data/Prose/canon/` is the staging copy.

**Momentum and Aura (GG-T3241, owner 2026-12-16).** Player text names the one shared battle bar **Momentum**, a proper name capitalised in running text ("+300 Momentum", "Not enough Momentum"), and never calls it mana or Aura. **Aura** is lore only: the Somnolith gives off Aura, which imbues people and monsters; the Choir's collectors tithe it from every hold, sung up by the Lullaby; Aura is what casts magic; pay too much and you come back Hollow. Story, dialogue, codex and item lore say Aura; battle effects say Momentum. Keys and `{mana}` tokens keep their old names until the code rename (GG-T3242). The renamed items and terms are listed in [AMENDMENTS.md](AMENDMENTS.md).

**Canon is Prose-authored.** The Somnolith, Aura (once mana), the Choir and its orders (the Red Seal, the Bulwark, the Kiln Guard),
the Watch, the Infernalists, the tithe, the Hollow, the Anchors, the Arks, the reservoir, the Bloom, the Hierarch (the
Choir's human leader, the villain), the party ("the Crew") and Saltmoss were created in Prose with its own authoring
tools, not the interchange file, so a pruning push never retires them. They are tagged `DECIDED`; the Hierarch
`appears-as` `class-hierarch`. GG-T577 archived the old-premise entities (the old white order, the Bright Host, the
celestials, the Herald as the Host's messenger, the breaches, the falls, the old ending, the v1 to v3 premises), tagged
`RETIRED`; the hero Herald is `class-herald`.

Because the universe now holds entities the game does not own, `kit push`'s round-trip check reports them as "only in
theirs" and as a leak. The import itself is unaffected (`retired 0`, `relations invalidated 0`). Teaching the kit to set
Prose-authored entities aside is Prose's fix. Until then, read the diff as clean when it lists only canon entities.

## GUIDs

The owner wants every text and entity to carry its Prose GUID through the conduit.

- **What the applier does.** It writes `guid` beside the readable key in every `Content/Text` entry
  (`{"key": "crawl:swamp", "id": "crawl-swamp", "guid": …, "version": n, "hash": …}`). It takes the value from the
  pulled document's `guid` (or `entityId`) field.
- **The gap, as of 2026-11-07:** `prose-text/1` documents expose only the slug `id`, and interchange entities only
  their slug. Prose stores both as entity rows with GUIDs, but neither pull nor export returns them, so `guid` is null
  today.
- **Also in the kit:** it writes `applied.jsonl` itself (id, version, hash, key, kind), and since Prose PRS-T923 it
  records a pulled text's `guid` there too.
- **In the game** (Phase 2): the GUID and version reach `ContentDb.TryText(key)` (`TextRef.Guid`, `TextRef.Version`).
- **The fix belongs in Prose.** Add `guid` to `prose-text/1` and to the interchange export, and have the kit log it.
  The applier needs no change.

## Build-time pull

Every build ships the latest **published** Prose text.

- **Where the pull runs:**
  - `tools/build.ps1` runs `tools/prose-sync.ps1` (kit pull with `--status published`, then kit apply) before Unity.
  - `ConvergenceBuild.Build` calls `SyncProse()`, which does the same for menu and batch builds.
  - `ConvergenceProsePreBuild` (an `IPreprocessBuildWithReport`) covers File > Build.
  - Each pull runs once per build. After `build.ps1` has pulled, Unity does not pull again (`GG_PROSE_SYNCED=1`).
- **When Prose can't be reached** (the Hub is offline, the kit is missing, or a kit step fails), the step logs a warning
  and the build uses the committed `Content/Text` snapshot. A build never fails because Prose is down.
- **To skip the pull** (offline or CI builds), use `tools/build.ps1 -SkipProse`, `GG_SKIP_PROSE=1`, or `-skipProse` on
  Unity's command line.
- **Defaults** can be overridden with `PROSE_KIT` (the path to `kit.ps1`) and `PROSE_HUB` (the Hub URL).

## Phase 2 (done 2026-11-07): the game reads every story string from Content/Text

1. **The seed snapshot.** `python tools/prose_text.py snapshot` (one-time, refuses to run again) wrote
   `Content/Text/*.json` from the text the gameplay JSON held, *not* from Prose: nothing is approved yet and only the
   owner approves. Each entry is exactly what the applier writes (same key, text id and payload as the Prose draft),
   with `guid` null, `version` 0 and `source` `"seed"` (an applied text says `"prose"`). The seed is recorded in
   `Data/Prose/applied.jsonl` (`status` `"seed"`, `version` 0), which the kit's format allows: any published version is
   higher, so the next build-time pull replaces each seed as soon as the owner publishes its text. 1976 texts:
   conversation 132, crawl 18, description 1671, quest 13, bark 28, glossary 114. The game reads the same words as before.
2. **Stripped from gameplay JSON** (2802 fields; `ProseText.NarrativeFields` / `prose_text.NARRATIVE`):

   | File | Fields moved to Prose | Kept (gameplay, UI) |
   |---|---|---|
   | classes.json | `Description`, `Lore`, `BossPhases[].Announce` | Name, Card, Support.Label, everything else |
   | dialogues.json | node `Text`, choice `Label`, `Crawl` (now the `HasCrawl` marker) | Id, Title (the Talk row label), Trigger, Conditions, Effects, Speakers, node ids, Next, choice order |
   | campaign.json | `Prologue.Crawl`, `Ending.Crawl`, `Themes[].Crawl` | titles, theme names, backdrops, stages |
   | quests.json | `Summary`, `TurnIn` | Name, Giver, objective, rewards |
   | glossary.json | `Text` | Term, Aliases, link |
   | items.json, armorsets.json | `Description` | Name, PassiveName/PassiveDescription, stats |
   | skilltrees.json | tree and node `Description` | names, grants, costs |
   | caravan.json | `Barks` | Description and level text (mechanics), Crew |
   | mercenaries.json | `Pitch`, `Renewal` | rate, terms, temperament |
   | stages.json | `Waves[].SurpriseLine` | `SurpriseSpeaker` (the marker for its key) |

   A key exists exactly when its gameplay record does; the optional ones hang on a marker: a dialogue's crawl on
   `HasCrawl`, a surprise line on `SurpriseSpeaker`, caravan barks on `Crew`; every boss phase announces.
3. **The join** (`ProseText.Join`, called by `ContentLoader.Load`) reads `Content/Text/<kind>.json` and fills the same
   model fields consumers always read, so no screen changed. Conversations join by node id (lines) and choice order
   (choice texts); crawls are their paragraphs joined by a blank line; a bark's first line is a one-liner.
   - **A missing key** shows `(missing text: <key>)` (a dialogue node `(missing text: dialogue:<id>#<node>)`), is recorded
     in `ContentDb.TextProblems`, reported by `ContentLoader.Validate` and logged as a `[Content]` warning by `GameApp`.
     It never throws, nor does an unreadable text file.
   - **Debugging and telemetry:** `ContentDb.TryText(key)` gives a `TextRef` (key, kind, Prose text id, GUID, version,
     source, hash, missing). NPC blurbs (`npc:<id>`) are in `ContentDb.NpcBlurbs`.
   - A hand-built fixture with no Content/Text at all is not joined (`TextJoined` false) and keeps the words it was given.
4. **Validation** (`ContentLoader.Validate`, via the join): every key resolves; no orphan text; no story text in gameplay
   JSON (a field put back is reported and Prose's text wins); conversation shape agrees (nodes, choice count, each
   choice's `next`); the `right-answer` tag sits exactly on the answers the game rewards (`ProseText.RewardsRightAnswer`:
   a choice that grants XP).
   *(Tests: `TextSourcingTests` (C#) and `TextSourcingTests` in `tools/test_prose_apply.py`; written, run when the owner
   asks.)*
5. **New content gets a key, its words go to Prose.** A new record's key exists as soon as the record does; until its
   text is approved it shows the placeholder and Validate names it. Draft the words in Prose
   (`prose --texts-draft gridgame <dir>`). Generators use `prose_text.upsert_seed`, which writes a seed entry (never over
   a Prose-applied text) and a draft in `Data/Prose/drafts/` (`Convergence.Studio/tools/weapons.py` does this for weapon descriptions).
   BIBLE §20 has the new-unit steps.
6. **docs/STORY.md** is a pointer to the `gridgame` universe.

**Still open (Prose side):** GUIDs in `prose-text/1` pulls (the kit already records a pulled `guid`), and the owner's
approval, kind by kind (see Commands). Then `tools/prose-sync.ps1` replaces the seed text by text.
