# Balance data: the economy and progression events

Status: **Decided**, GG-T3086 (story GG-T3067, feature GG-T3059 "Balance decided from data"). This page is the one
schema for the balance events Convergence writes to MindAttic.Telemetry sessions: which events there are, the fields
each one carries, and the session tags every balance session starts with. The code that writes them copies from here:

- **GG-T3087** (Meta balance sink): a pure C# `IBalanceLog` in Meta, no UnityEngine, a null sink by default, called from
  the single points listed under each event below.
- **GG-T3088** (App telemetry adapter): forwards `IBalanceLog` to `TelemetryUnity.RecordEvent` in editor, development and
  playtest players, and starts the sessions with the tags in section 2.
- **GG-T3089 / GG-T3090** (BalanceSim): the headless simulator writes the same events through the same sink.
- **GG-T3092** (`tools/balance_report.py`): reads player and sim sessions alike and computes the
  [BALANCE_TARGETS.md](BALANCE_TARGETS.md) metrics (GG-T3091) from these fields.

The owner delegates design calls (memory: owner delegates design calls): every choice below says why. Balance is tuned
with monetization off (memory: two products, no IAP), and Telemetry decides balance (memory: Convergence series), so
these events are what the numbers are fitted to.

## 1. Where the events go

MindAttic.Telemetry writes one NDJSON file per session (`<root>\Convergence\<date>_<id>\<id>.ndjson`, see GameTelemetry
for the per-platform root). Each line is an envelope `{seq, kind, atUtc, name, payload}`: the first is `SessionStart`
(game id, session id, app version, content version, seed, **tags**), each balance event is an `Event` line whose `name`
is the event name below and whose `payload` is its fields, and the last is `SessionEnd`. `TelemetryReader.Flatten`
turns every `Event` line into one flat row (`_name`, `_seq`, `_atUtc` plus the payload's fields), which is what the
report reads.

**Sessions and runs.** The library keeps one current session, and `Begin` closes the one before it. A battle already
opens its own session (BattleScreen, GG-T59/GG-T548) and closes it at the end, so in the Unity player:

- a balance event recorded while a battle session is open goes into that session;
- a balance event recorded while no session is open makes the adapter (GG-T3088) open a **meta** session with the same
  tags (`scope` `meta`), which stays open until the next battle's `Begin` closes it or the app quits;
- every session of one play run carries the same `run` tag, so the report joins a run's sessions by `run` and orders
  its events by the payload's `n` (section 3), never by file or by clock.

The simulator (BalanceSim) writes one session per run (`scope` `run`) holding every event of that run, with no battle
sessions. *Why this shape:* it needs no change to MindAttic.Telemetry and none to the battle sessions, which keep their
`encounter` record (GG-T59); the run id and the run-wide counter make the split invisible to the analysis.

**Never in release.** `TelemetryUnity.IsTelemetryBuild` is false in a release player, so nothing is written there; the
balance data comes from the editor, development and playtest players and from the simulator. No personal data is
recorded: ids are content ids (stages, items, classes), never names the player typed.

## 2. Session tags

Every balance session (battle, meta or sim run) starts with these tags in `SessionStart.tags`. The four the ticket asks
for come first; the rest are the context a balance question needs to compare like with like.

| Tag | Type | Values | Why |
|---|---|---|---|
| `product` | string | `prologue` or `fall-of-somnolith` | The two products ([PRODUCTS.md](PRODUCTS.md) 1, the data id `Product.Current` gives once GG-T3078 lands). The Prologue and the full game have their own targets (DEMO.md minutes, REGIONS.md bands), so no metric mixes them. |
| `difficulty` | int | 1 to 10 (`DifficultyTable`, default 10) | The profile's difficulty when the session began (`SettingsSave.Difficulty.Level`). A change mid-run starts a new session with the new value, because the multipliers it applies change every reward. Each event that depends on it (stage.result) also carries the value it ran at. |
| `build` | string | `editor`, `development`, `playtest` or `sim` | Which build wrote it: the Unity editor, a development player, a playtest player (`MINDATTIC_TELEMETRY` defined in an otherwise release build), or BalanceSim. The exact version is already `SessionStart.appVersion`; this says how far to trust timing (editor seconds are slower, sim seconds are modelled). |
| `source` | string | `player`, `bot` or `sim` | Who made the decisions: `player` a person at the controls (autoplay switched on for a battle does not change it: the person still chose the stage, the gear and the purchases); `bot` the game's own bots driving the Unity player (the endless harness, `-autobattle`, `-automation`, CampRoutine); `sim` BalanceSim. The report keeps them apart: player sessions check the sim, never the other way round. |
| `monetized` | bool | `false` in both products today | The product's `Monetized` switch (PRODUCTS.md 1, GG-T3055). Balance is tuned with it off; a session with it on is never mixed into the fit. |
| `run` | string | a GUID | One play run: from a save loaded or started to the app quitting (player, bot), or one simulator run. Joins a run's sessions (section 1). |
| `storyline` | string | `cdos`, `cdos-demo` | `SaveData.StorylineId`, so a Prologue chapter preset and the full campaign are never confused inside one product. |
| `scope` | string | `battle`, `meta`, `run` | What opened the session (section 1). |
| `balanceSchema` | int | `1` | This page's version. A change to an event's fields that the report must know about raises it (section 5). |
| `profile` | string | `casual`, `steady`, `greedy`; absent for players | BalanceSim's player profile (GG-T3090). |
| `overrides` | string | file name and short hash; absent for players | BalanceSim's `--overrides` file, so each candidate's runs group together (GG-T3093). |

Battle sessions keep the tags they already have (`stage`, `diffEnemyHp` and the other dial multipliers, GG-T309); the
adapter adds the ones above to them. The run's seed is `SessionStart.seed` for sim runs (the battle's seed for a battle
session, as today).

**A sim seed replays exactly (GG-T3776).** The same build, content, seed and options give the same events: BalanceSim takes the
save's creation time, the time each battle ends and every craft roll from the seed (`Tests/BalanceSim/SimClock.cs`), not from the
machine. Only the session id, the `run` tag and `atUtc` differ. Results from before this fix can't be compared seed by seed, with
each other or with later ones: their shops, summons and wanderers followed the clock.

## 3. Fields on every balance event

| Field | Type | Meaning | Why |
|---|---|---|---|
| `n` | int | Run-wide event counter, 1 for the run's first balance event | Orders a run's events across its sessions and inside a sim run whose events share one clock instant. |
| `playSeconds` | number | `SaveData.PlaySeconds` when the event happened; the simulator writes its modelled play time | Minutes per region and per Prologue chapter (BALANCE_TARGETS.md) are read off this, not off wall clock, so a paused or backgrounded game does not count. |
| `region` | string or null | The region (theme id) the party is in | Every target is per region. |
| `chapter` | string or null | `SaveData.ChapterId` in a storyline chapter, else null | Prologue targets are per chapter. |
| `gold` | int | The purse after the event (`SaveData.Gold`) | Lets the report check "gold is never the wall" at any moment without replaying the ledger. |
| `ng` | int | `SaveData.NewGamePlus` | New Game+ runs are tuned separately and filtered out of first-run targets. |

## 4. The events

Field types: int unless stated; ids are content ids. "Called from" names the single point GG-T3087 hooks, so each
change of gold, XP or roster is recorded exactly once.

**The ledger rule.** `gold.earned` and `gold.spent` are the gold ledger: every change to `SaveData.Gold` in play writes
exactly one of them, and the report sums gold only from these two. The activity events (`shop.purchase`, `craft`,
`summon`, `stage.result`) repeat the gold involved for convenience, but are never summed with the ledger. A save being
set up rather than played (a storyline preset in `StorylineRunner`, the dev `ScenarioBuilder`, Settings' debug grants,
the automation server) writes no ledger event; DevCheats already records its own `dev-grant`.

### gold.earned

Gold coming in.

| Field | Meaning |
|---|---|
| `amount` | Gold added (always > 0). |
| `source` | One of the values below. |
| `ref` | What paid it: the stage id, quest id, bounty id, item id sold, and so on; null when nothing names it. |
| `lifetime` | `SaveData.LifetimeCoins` after it (only sources that count toward it raise it). |

| `source` | Called from |
|---|---|
| `battle` | `BattleFactory.PayCoins` on a victory, the Crucible and drills. |
| `retreat` | `BattleFactory.PayCoins` on a voluntary retreat (`BattleConfig.RetreatKeepFraction` of the coins). |
| `autosell` | `BattleFactory.GrantItems`: loot past the stack cap sold on the spot. |
| `sell` | `Shop.Sell` (one event per sale, `ref` the cart's item ids joined by `,`). |
| `quest` | `Quests` reward gold. |
| `bounty` | `Bounties` reward. |
| `dialogue` | `DialogueRunner` gold effect with a positive delta. |
| `road` | `RoadStops` finds and paid stops. |
| `passive` | `PassiveRewards` haul. |
| `seasonpass` | `SeasonPass` tier reward (only with `monetized` true or a free tier). |
| `refund` | `Paywall` refund of a job that fizzled or was cancelled. |

### gold.spent

Gold going out.

| Field | Meaning |
|---|---|
| `amount` | Gold taken (always > 0). |
| `sink` | One of the values below. |
| `ref` | What it bought: item, recipe, class, stage id and so on. |

| `sink` | Called from |
|---|---|
| `shop` | `Shop.Buy` (the Merchant). |
| `vendor` | `SettlementShop` and `Restock` (the settlement and caravan vendors, both through `Shop.BuyLines`); `ref` is the vendor id. |
| `bargain` | `Bargains` offer. |
| `craft` | `Crafting.Craft` (the gold part of a recipe; brewing is an Alchemy recipe and an unguided forge calls it too) and the guided first forges in `Forging`. |
| `enchant` | `ArmorEnchanting.Enchant`. |
| `repair` | `Repair`. |
| `summon` | `Summon.Recruit` / the Summon Circle's paywall job. |
| `exchange` | `DiamondExchange.Pay`: gold paid in place of Shards (a Shard draw or a lucky craft with no Shards). |
| `mercenary` | `Mercenaries` hire and renewal. |
| `caravan` | `Caravan` upgrade. |
| `dust` | `DustEconomy` gold-for-dust purchase. |
| `paywall` | `Paywall` and `RestedPool` time and Rested refills paid in gold. |
| `quest` | A `PayGold` quest objective. |
| `inbattle` | `BattleFactory.Commit`: gold paid to a recruitable mid-battle (`BattleResults.CoinsSpent`, GG-T132). |
| `dialogue` | `DialogueRunner` gold effect with a negative delta. |

*Why sources and sinks are fixed lists:* the report charts "where the gold came from and went" per region; a free-text
reason would split one sink into many spellings. A new place that touches gold adds a value here first.

### xp.earned

One event per hero per grant.

| Field | Meaning |
|---|---|
| `hero` | Class id. |
| `amount` | XP actually added to `HeroSave.TotalXp` (after catch-up, `Formulas.CatchUpXp`, and `Domestication.XpFor`). |
| `base` | XP before catch-up and domestication, so the report can tell the reward from the catch-up. |
| `source` | `battle` (a win), `hardwon` (XP kept on a defeat or retreat), `crucible`, `drill`, `grind` (`RoadStops` grind XP). |
| `ref` | Stage id. |
| `levelBefore`, `levelAfter` | `Progression.Level` either side. |
| `totalXp` | `HeroSave.TotalXp` after. |

Called from `Progression.GrantXp`'s callers in `BattleFactory` (victory and `GrantXp`), `Crucible`, `Drills` and
`RoadStops`, which know the source. A hero joining already trained (`Progression.RaiseTo`) is not XP earned: it shows
as that hero's `level` on `summon`.

### level.up

One event per hero whose level rises, written right after that grant's `xp.earned`.

| Field | Meaning |
|---|---|
| `hero` | Class id. |
| `from`, `to` | Levels; `to` may be more than `from + 1` after a big grant. |
| `skillPoints` | Skill points the rise gave (`Formulas.SkillPointsForLevelUp`). |
| `source`, `ref` | As the `xp.earned` that caused it. |
| `partyLevel` | Mean level of the party's own heroes after it (one decimal). |

*Why a separate event when `xp.earned` has both levels:* "arrival level per region" and "levels per hour" are counts of
this event; filtering every XP row for a level change would repeat that work in every query.

### stage.result

One event per battle that ends, every outcome. Called from `BattleFactory.Commit` (the Crucible and drills included),
after the report is built.

| Field | Meaning |
|---|---|
| `stage` | Stage id. |
| `kind` | `campaign`, `road`, `crucible`, `drill`, `bounty`, `library`, `endless`. |
| `outcome` | `win`, `wipe`, `retreat`, `escape`, `withdrawn` (a scripted withdrawal, GG-T2070), `stalled` (the endless stall guard). |
| `attempt` | Tries of this stage on this save, this one included. GG-T3087 keeps the count on the save (a per-stage counter), so it survives a relaunch: first-try win rate is `outcome = win` and `attempt = 1`. |
| `firstClear` | `BattleReport.FirstClear`. |
| `difficulty` | `BattleReport.Difficulty`, the level this battle ran at. |
| `partyTurns`, `rounds` | `BattleState.PartyTurns`, `BattleState.Rounds`. |
| `seconds` | Real seconds from first command to end (player and bot); null in the sim. |
| `partyLevels` | Array of the party's own heroes' levels at the start (guests and visitors left out). |
| `foeLevel` | Highest foe level (`BattleFactory.TopFoeLevel`). |
| `heroesDown` | Party heroes down at the end. |
| `trueWounds` | Heroes who took a true wound (`BattleReport.TrueWounded` count). |
| `goldPaid` | Gold the battle paid (`BattleReport.Gold`, autosell included); 0 on a wipe. |
| `xpEach` | `BattleReport.XpEach`. |
| `items` | Object of item id to count granted. |
| `wellRested` | Whether the party fought Well Rested. |
| `comboXpPct`, `comboGoldPct` | The combo bonus a win paid, in percent (`BattleReport.ComboBonus`, GG-T3407); 0 when none. |
| `comboXp`, `comboGold` | The XP each and the gold that bonus added; already inside `xpEach` and `goldPaid`. |

### shop.purchase

One event per bought cart, at any vendor. Called from `Shop.BuyLines` (the Merchant, settlements, caravan restock) and
`Bargains`.

| Field | Meaning |
|---|---|
| `vendor` | `merchant`, `bargain`, or the settlement or caravan vendor id. |
| `lines` | Array of `{item, n, price, tier}`: price each (`ItemDef.BaseCost` or the bargain's price), the item's vendor tier (`VendorTiers.ShopTier`). |
| `total` | Gold paid (the matching `gold.spent`). |
| `gear` | True when any line is a weapon, armor or jewelry piece, so "next gear tier affordable within N stages" reads straight off it. |

Sales are not purchases: they are `gold.earned` with `source` `sell`.

### craft

One event per finished craft, forge, brew or enchant. Called from `Crafting.Craft` (every recipe, brews included, and
`Forging.Forge`'s unguided path), `Forging`'s guided first forges and `ArmorEnchanting.Enchant`, each once.

| Field | Meaning |
|---|---|
| `station` | `forge`, `alchemist`, `brew`, `enchant`. |
| `recipe` | Recipe id (the enchant id for `enchant`). |
| `result` | Item id made; `count` how many. |
| `tier` | The recipe's station tier. |
| `inputs` | Object of item id to count consumed. |
| `gold` | Gold part paid (the matching `gold.spent`). |
| `shards` | Shards paid; 0 with monetization off. |
| `potency`, `lucky`, `masterwork` | Bools: the potency recipe, the lucky craft, whether it came out masterwork. |

### summon

One event per hero who joins the roster, however they come. Called from `Summon.Arrive` / `Summon.Join`,
`DiamondSummon` through `Paywall.Finish`, `BattleFactory.JoinRoster` (guests and wanderers), `Domestication` (tamed
monsters) and the dialogue `RecruitHero` effect.

| Field | Meaning |
|---|---|
| `hero` | Class id. |
| `method` | `gold` (the Summon Circle's chosen hire), `draw` (the random draw), `ticket` (a draw paid with a Summon Ticket), `guest`, `wanderer`, `tame`, `dialogue`, `story`. |
| `level` | The level the hero arrives at. |
| `gold`, `shards`, `tickets` | What it cost (0 for the free routes). |
| `waitSeconds` | The paywall job's wait, 0 for an instant join. |
| `roster` | Roster size after. |
| `inParty` | Whether it took a party slot. |

*Why every join and not only the Summon Circle:* how fast the roster grows is one balance question whatever the route,
and a free join that arrives too early or too strong is as much a balance problem as a cheap hire.

### camp.rest

One event per rest. Called from `Checkpoints.Rest` (camp and settlement; `MakeCamp` and the Inn night go through it) and
`Checkpoints.MakeCampOnDot` (a road camp, which heals on its own path).

| Field | Meaning |
|---|---|
| `where` | `camp` or `settlement`. |
| `entry` | The rested entry key (`Progression.EntryKey`). |
| `campMade` | True when this rest placed a new camp and spent a Camp Kit. |
| `kitsLeft` | `CampKits.Count` after. |
| `hpHealed` | HP restored across the party. |
| `trueWoundsHealed` | True wounds healed (settlements only). |
| `wellRested` | True when the rest granted Well Rested (an Inn night). |
| `relocked` | Entries locked again (`Checkpoints.RelockCount` before the rest). |
| `ate` | Whether the party ate (a camp meal or the Inn's). |

### profile.apply

One event per loadout profile put on (GG-T3396). Called from `LoadoutProfiles.Apply`.

| Field | Meaning |
|---|---|
| `hero` | Class id. |
| `kind` | `Recommended`, `LastUsed`, `Save1` or `Save2`. |
| `by` | `player`, or `camp` when `CampRoutine` matched a save's name to the next stage. |
| `skipped` | Entries left out. |
| `reasons` | Count per `ProfileSkipReason` (`Missing`, `Broken`, `WornElsewhere`, `CannotWear`, `NotLearned`). |

### wipe

One event per party wipe, written right after that battle's `stage.result` (`outcome` `wipe`), with what the wipe cost.
Called from the wipe branch of `BattleFactory.Commit`, beside `Checkpoints.Wipe`.

| Field | Meaning |
|---|---|
| `stage` | Stage id. |
| `attempt` | As on `stage.result`. |
| `wave` | The wave the party fell on (`BattleState.Wave`), so a gauntlet's wall shows. |
| `partyTurns` | Turns survived. |
| `partyLevels`, `foeLevel` | As on `stage.result`. |
| `xpKept` | Hard-won XP kept, summed over the party. |
| `goldForgone` | The coins the fight would have paid on a win (`BattleResults.Coins`), lost. |
| `steppedBack` | Whether the party stepped back one space on the road (`Checkpoints.Wipe`). |
| `trueWounds` | Heroes who took a true wound. |

*Why its own event beside `stage.result`:* "every foe has a preparable counter; losing teaches" (memory: prepare or
brute force) is read off where and how parties wipe, and the cost fields belong to the wipe alone.

## 5. Changing this schema

- Adding an optional field or a new `source`/`sink`/`method` value: edit this page, keep `balanceSchema` as it is; the
  report treats a missing field as unknown.
- Renaming or removing a field, or changing what a field means: raise `balanceSchema`, and the report (GG-T3092) reads
  both versions or says which runs it skipped. Sessions are dev data and are not migrated.
- A new event: add its section here first, then the sink call (GG-T3087), then the report.

*Why the page leads the code:* the sink, the adapter, the simulator and the report are four tickets by different hands;
one written schema is what keeps a player session and a sim run comparable field for field.
