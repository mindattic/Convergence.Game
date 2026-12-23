# World, regions and stages

> Every region in order, its road, stages, rules, camps and settlements, and how a stage is authored.
>
> Part of the [game design document](../GDD.md).

Full records: [regions](catalog/regions.md), [stages](catalog/stages.md), [enemies](catalog/enemies.md), [tiles and traps](catalog/tiles-and-traps.md). Paths below are under `Assets/Convergence/`; content files are under `Resources/Content/`.

## Campaign structure

The campaign is eight regions in a fixed order. There is no overworld map: a region is a road (a list of stops) with a stage list.

- `campaign.json` holds `Tutorial`, `Prologue` and `Themes`. A theme is a region. Its `Entries` list is its road, in order.
- An entry is a `Stage`, a `Settlement`, a `Dialogue`, a `Cutscene` or a `Crawl`.
- Each region has exactly 10 stages (`ThemeDef.RegionStages`) of 5 waves each (`ThemeDef.StageWaves`). The campaign has 80 stages.
- Every campaign stage has a `LevelOverride`, and it never falls along the road. It is `start + floor(index / 2)`, where `index` is the stage's place in its region (0 to 9) and `start` is 1, 6, 11, 16, 21, 26, 31, 36.
- At spawn a foe's level is `max(level on the spawn, stage LevelOverride) + 10 x New Game+ cycle + difficulty offset` (`BattleRunner.Setup`).
- The next region opens when the last stage of the previous one has been cleared once.
- Clearing a region's last stage for the first time pays the theme's `MilestoneReward` item and 3 Aura Shards.

`storylines/cdos.json` binds the story to the regions. It opens with the crawl `crawl:opening` (5 pages, "Tithe Day"), plays a chapter card when a region is finished, and ends with `crawl:ending` ("Still Here") and the credits. A region's entry crawl (`region/<themeId>`) plays once.

The Prologue (`campaign.json` `Prologue`) runs on the first stops of the Tithe Moors: `prologue-vault`, `prologue-ambush`, `prologue-bridge-skirmish`, `prologue-bridge-a`, `prologue-bridge-b`, `prologue-ward`. `Tutorial` is `tutorial-01` to `tutorial-03`. Products and the demo's own chapter list (`storylines/cdos-demo.json`) are in [vision](01-vision.md).

## The region road

`Meta/RegionRoad.cs` builds the road.

**Stops.** Stage and Settlement entries are major stops. Dialogue, Cutscene and Crawl entries are story dots on the way into the next major stop. A story dot never blocks.

**Spaces between stops.** Between two major stops there are 3 to 6 generated spaces (`MinDots`, `MaxDots`). They are the same on every visit: the seed is an FNV-1a hash of `regionId|fromKey`, lower-cased. A space's id is `<fromKey>~<i>`.

| Space kind | Weight (percent) | What it does (`Meta/RoadStops.cs`) |
|---|---|---|
| Empty | 35 | 12% chance of a wanderer (`WandererChance`). |
| Gather | 20 | 1 or 2 of the region's material. |
| Treasure | 15 | Gold and one item from the region's drop table. Gold is 25 (`TreasureMinGold`) times the region's place on the road, plus a roll of up to 40% (`TreasureSpread`): 25 to 35 in the first region, 200 to 280 in the eighth. A foe table with coins may pay more (`table roll x 3`), but none has any. |
| Grind | 15 | 20 XP to each party hero (`GrindXp`). |
| SideQuest | 15 | A region side-story meeting or an unmet request. |

- A road has at most one set piece per gap between stops, with chance 0.35 (`SetPieceChainChance`), never on the first space, and never in
  the gap before a settlement: only a settlement heals true wounds, so a beaten party must be able to reach it (GG-T3783).
- Each space has a 0.3 chance to show as an encounter space (`EncounterDotChance`) and 0.15 to show as a mystery (`MysteryDotChance`). The road is revealed 2 spaces ahead (`RevealAhead`).
- Gather spaces regrow after 4 steps (`RegrowSteps`).
- The first payout of a Treasure, SideQuest or mystery space has a 0.1 chance of an XP find (`SkillFindChance`).
- A space can be explored once: 55% a cache (half the treasure gold and an item), 15% an XP find, otherwise nothing.

**Movement.** The party moves one space at a time, to an adjacent space. Going back is always allowed. Going forward needs the current space to be passable: a set piece must be won, a blocking story or prologue stage must be passed, a battle must be passed once. A settlement always passes.

**Ambushes.** The roll is a hash of region, space and the road's arrival count, so reloading does not change it.

| Space | Chance |
|---|---|
| Ordinary space | 0.25 (`AmbushChance`) |
| A stage space already won | 0.15 (`StageAmbushChance`) |
| A space the party has quelled | 0.04 (`QuelledAmbushChance`) |
| Right after a wipe, a set piece, a story dot, an unwon stage | 0 |

Road battles are in [Hand-crafted battles](#hand-crafted-battles-and-the-crucible). Each region sets its own terrain names (`RegionRoad.Terrains`); place names are in `roadspots.json`. A space's terrain biases who attacks: wild terrain brings beasts; farmsteads, huts, streets, passes and bridges bring brigands; ruins, stones, shrines, sewers and towers bring the restless dead; fords and oases bring a mix.

## Regions

Levels are the stages' `LevelOverride`. "Stage n" is the place in the region's list, which is not always the number in the stage id. "Teaches" is what the region's foes and board rules make the player practise. Story purpose follows [STORY_OUTLINE](../STORY_OUTLINE.md) section 3.

| # | Region (theme id) | Levels | Board rules | Settlement |
|---|---|---|---|---|
| 1 | The Tithe Moors `greenvalley` | 1-5 | slime, barricades | Tithe, Harrowmere |
| 2 | The Reddenwood `bloom` | 6-10 | none | Blackwick |
| 3 | The Lantern Road `lanternroad` | 11-15 | none | Sevenfold Gate |
| 4 | The Arkgrave `swamp` | 16-20 | rising tide | Keelmoot |
| 5 | The Ember Reach `desert` | 21-25 | fire, shardfall | Cinderhall |
| 6 | The Ashfells `morrowsshadow` | 26-30 | darkness | Glassdelve |
| 7 | The Hoarfrost `cave` | 31-35 | ice, cracking floor, mines, anchors | Whitefold |
| 8 | Halcyon `cityruins` | 36-40 | cracking floor | Spire Market |

### 1. The Tithe Moors

- **Theme:** grey-green moor, stone walls, barrows and the Free Holds' hill-forts. Home ground, sheep country that pays the Choir's tithe. Art `tithe-moors`.
- **Story purpose:** the crew wakes the sleeper and the first engine and waystone, gains the caravan, and breaks out east through the hill holds. No revelation yet, only the questions.
- **Stages:** 10. First-clear milestone: Tome of Regenerate.
- **Foes:** slimes, wolves, bats, frogs, goblin thugs, gangers, soldiers, the Captain, undead, harpies, werewolf, the Holdwright's squad, tree golems (stage 8 on), Greymane.
- **Region rules:** `slimetrail` on stage 2. `holds-barricades` on stages 4 and 5.
- **Settlements:** Tithe (inn) after stage 1; Harrowmere (no inn) after stage 5.
- **Boss:** stage 10, two bosses in a row: Greymane (2x2) on wave 4, then the Holdwright with two Hold Rams, a Hold Marksman and the Captain on wave 5. The Captain is first a boss on stage 3, and Ronin can be recruited there.
- **Teaches:** pincers, chains, Hold and spells; plated foes; slime that slows; barricades that become rubble to use.

### 2. The Reddenwood

- **Theme:** red-leaved forest over Road Builder ruins; woodcutters, charcoal burners, Lettered House scholars.
- **Story purpose:** the Long Road is older than its builders; the waystones are Halcyon's milestones.
- **Stages:** 10. Milestone: gilded chest.
- **Foes:** wolves, goblin thugs, tree golems, Templars, werewolf, phantom, flying monkey; oni and harpy late.
- **Region rule:** none.
- **Settlement:** Blackwick (inn) after stage 6.
- **Boss:** stage 10, the Heartwood Colossus (2x2) with the Rooted Templar (`templar05`), the region's Guardian, first met on stage 7. Ripper joins as a guest on stage 1.
- **Teaches:** plate that must be opened, and reading the timeline: whoever acts next is the danger.

### 3. The Lantern Road

- **Theme:** stone stairs up night gorges, torii and paper lanterns; sword-schools that toll the road.
- **Story purpose:** a shrine mural shows Halcyon commanders climbing with lit orbs; the Commander's mana is not like anyone else's.
- **Stages:** 10. Milestone: Tome of Steadfast.
- **Foes:** bats, harpies, oni, Steppin Razors, flying monkeys, werewolf, wolves, the Herd, cyclopes, mountain troll; marsh foes on stages 9 and 10.
- **Region rule:** none.
- **Settlement:** Sevenfold Gate (inn) after stage 5.
- **Boss:** stage 10, an oni (`oni02`) and a 2x2 Cyclops (`cyclops00`) together. That oni is first met on stage 8.
- **Teaches:** agile and flying foes, big bodies, moving first.

### 4. The Arkgrave

- **Theme:** wrecked ship hulls in gold-hazed fen; the Fen-dark kin-circles; water that keeps the dead.
- **Story purpose:** Halcyon's Arks were thrown inland the night it fell. An Ark door opens for the Commander, and the Choir starts hunting them.
- **Stages:** 10. Milestone: Tome of Poison Ward.
- **Foes:** harpies, frogs, toad, lurkers, marsh shamblers, oni, hags, naga, ghost, Swamp Mistress, undead, slime, tidestrider, stormcaller, scorpion, sand maw, Bloated Drowner, Arkgrave Naga, Lich.
- **Region rule:** `rising-tide` on stages 8 and 10.
- **Settlement:** Keelmoot (inn) after stage 7.
- **Boss:** stage 10, the Arkgrave Naga and the Lich with three Bloated Drowners. Wave 3 spawns at level 22. The Swamp Mistress holds stage 5. Drifter is a guest on stage 2.
- **Teaches:** attrition; wet and lightning; keeping heroes off flooded rows.

### 5. The Ember Reach

- **Theme:** red canyons, red rivers, giant horns of rock; the Ember's warrior kingdom at Cinderhall. Art `shardfall`.
- **Story purpose:** Halcyon built war-frames and armed itself before it fell. The Captain falls for the last time.
- **Stages:** 10. Milestone: Tome of Thorns.
- **Foes:** lurkers, scorpions, sand maws, soldiers, tech gremlins, skelepedes, vultures, infernalists, Steppin Razors, hellspawn, Purple Prototypes, Mecha Armor, Captain, Crystal Brute, shardcallers, shard skitters, Great Sand Maw.
- **Region rules:** `firetrail` on stage 5. `shardfall-strikes` on stages 8 and 10.
- **Settlement:** Cinderhall (inn) after stage 7.
- **Boss:** stage 10, the Great Sand Maw, the Captain and Crystal Brutes. Stage 5 is the Captain with Mecha Armor. Dervish is a guest on stage 2; Sellsword can be recruited on stage 3.
- **Teaches:** never stand still; lit tiles mean something is about to land.

### 6. The Ashfells

- **Theme:** black glass, lava and ash; obsidian and sulphur miners in debt to the Choir; exiled Infernalists.
- **Story purpose:** the Demon Lord is what drinking from an engine makes of a thing.
- **Stages:** 10. Milestone: gilded chest.
- **Foes:** lamp snuffers, hellspawn, dusk stalkers, scorpion, sand maw, Choir cultists, gloom menders, dusk mimic, skelepede, infernalists, the Watch, void sentinels, reaper, ice mauler, yeti, Ashfell Tyrant, Demon Lord.
- **Region rule:** `morrows-dark` on every stage (theme rule).
- **Settlement:** Glassdelve (inn) after stage 5.
- **Boss:** stage 10, the Ashfell Tyrant (2x2) and the Demon Lord.
- **Teaches:** fighting blind: keep the line tight and near the light.

### 7. The Hoarfrost

- **Theme:** blue stone arches over pink-lit snow; herding clans and their winter fair; the Still, the Choir's white tithe vault. Art `anchor-wastes`.
- **Story purpose:** the Still's tanks hold the tithe, and it kept the Commander alive through the sleep.
- **Stages:** 10 (`cave-*` and `still-*`). Milestone: Tome of Lifesteal.
- **Foes:** cyclopes, ice maulers, infernalists, the Watch, mountain troll, yeti, hellspawn, void sentinels, werewolf, cultists, Bulwark troopers, cyber zombies, ceramic knights, undead, Chronomancer, chain wardens, hookthrowers, anchor hulks, ironbark golem, tech gremlins, Hoarfrost Skelepede.
- **Region rules:** `icetrail` stage 2; `crackingfloor` stage 3; `landmines` stage 6; `anchor-pull` stages 8 and 10.
- **Settlement:** Whitefold (inn) after stage 6.
- **Boss:** stage 10, the Hoarfrost Skelepede with chain wardens, an anchor hulk and a hookthrower. The Chronomancer holds stage 6. Lancer is a guest on stage 2; a hold guard joins at the region's start (the Knight, or the Paladin when the Knight is owned).
- **Teaches:** the field fights too, and foes get pincers as often as the player does. Fire melts ice.

### 8. Halcyon

- **Theme:** a lived-in dead city: the Underspire's night markets and guild-gangs, and the Choir's Cathedral on the spire.
- **Story purpose:** the mana in everyone is the Somnolith's; the Commander helped choose it. The Hierarch falls and the eighth engine wakes.
- **Stages:** 10 (`cityruins-*` and `cathedral-*`). Milestone: Tome of Double Attack. Cathedral stages have `Place` "shrine". Each city stage has a 25% once-only ruin find (`RuinFindChance`).
- **Foes:** ice maulers, phantom, tech gremlins, cyber zombies, reaper, ghost, mannequin, undead, Bulwark troopers, mocking echo, yeti, cultists, ceramic knights, gangers, harpy, the Herd, spire burrower, pit lurker, floorbreaker, mecha armor, Purple Prototypes, Templars, Cathedral Colossus, Hierarch.
- **Region rule:** `crackingfloor` on stages 4, 5 and 9.
- **Settlement:** Spire Market (inn) after stage 5.
- **Boss:** stage 10, the Cathedral Colossus (2x2) and the Hierarch with a cantor. The last battle. Machinist is a guest on stage 1.
- **Teaches:** keep moving off cracked floor; everything learned before.

### Board rules

A stage lists rules in `Rules`; a theme may add them for every stage. Definitions are in `regionrules.json`. A trail or mine rule only says what a tile does: foes with a `Trail`, a trail rule or a mining ability lay the tiles.

| Rule | Effect |
|---|---|
| `slimetrail` | Slime lasts 14 s. Entering it gives `slowed`. |
| `holds-barricades` | Each wave clears and places 4 barricades. A hero ending a turn next to one damages it by 1; at 3 it becomes rubble for 20 s. A hero entering rubble gets `empowered` and clears it. |
| `firetrail` | Fire lasts 10 s. Entering: 6 Fire damage and `burning`. Ending a turn on it: 4 Fire damage. |
| `icetrail` | Ice lasts 12 s. Entering: `slowed`, and 35% also `frozen`. |
| `crackingfloor` | Each wave cracks 3 random tiles. Entering, turn end and hits add 1; at 3 the tile crumbles (a heavy unit makes a hole at once). A cave-in 3 s later leaves a hole for 16 s: it blocks, and a fall costs 15% HP. |
| `landmines` | Entering a mine arms it; it blows 1.5 s later for 14 Fire damage within 1 tile. Mines last 40 s; a buried mine is visible for 2 s. |
| `shardfall-strikes` | At each wave one strike marks a random hero (radius 1) and lands after 6 s; then one every third enemy turn end, landing after 4 s. It deals 40 Arcane to anyone there and leaves a shard for 25 s. A unit ending a turn on a shard gets `ward` and uses it up. |
| `anchor-pull` | Each wave places a blocking anchor post. Every 5 s it pulls units within 3 tiles one tile closer, with 12 damage on collision. |
| `rising-tide` | Rows 7, 6 and 5 flood 8, 16 and 24 s after the wave appears. Starting a turn in floodwater gives `slowed` and `wet`. |
| `morrows-dark` | Each wave lights 2 braziers (radius 1). A foe more than 2 tiles (Manhattan) from every living hero and on no lit tile is hidden on the board and masked on the timeline (`RegionState.DarkSight`). The rules of play do not change. |

## Settlements and camps

**Settlements** (`settlements.json`) are major road stops with an inn flag, vendors, restocks, quest givers and townsfolk (`Npcs`). Vendors are in [economy](08-economy.md#vendors-and-stations).

- Arriving at a settlement past the checkpoint rests the party there automatically.
- Resting at a settlement heals HP, heals True Wounds, restocks, and at an inn gives Well Rested.
- A settlement with `"Inn": false` (Harrowmere) rests the party but gives no Well Rested, and its meal costs Food as at a camp (`Checkpoints.HasInn`).

**Camps** (`Meta/Checkpoints.cs`, `Meta/CampSupplies.cs`).

- A new camp costs 1 Camp Kit. Resting at an existing camp, a waystone or a settlement is free. Camping is allowed on any space except a set piece and a prologue stage (a waystone always works).
- Resting heals the whole roster, feeds it if there is Food, clears quelled spaces on every road, and sets the region checkpoint. Entries after the checkpoint lock again, except the next one.
- Vendors, crafting and the caravan are closed on the road until the party makes camp.
- Kits: cap 3; one free on the first win in each region; one on the first clear of the 5th and 10th stage (`MilestoneEvery` 5); 12.5% from a replay (`ReplayDropChance`).

**After a battle.**

| Result | What carries |
|---|---|
| Victory | HP carries. A fallen hero stands up at 1 HP; a level-up refills HP. |
| Wipe | Only the fight is lost: nothing relocks, no heal, HP is as before the fight, True Wounds apply, and on a stage space the party steps back one. |
| Retreat | Wounds carry, never below 25% HP (`RetreatFloor`); half of coins and item stacks are kept (`RetreatKeepFraction`), and XP. |
| Escape | Wounds carry; no reward. |
| Scripted withdrawal | No cost, full heal. |

A **True Wound** takes 20% of max HP (`TrueWoundRules.Share`), at most 3, never below 40% (`Floor`). It comes from a battle that ends with every own hero down, or a wounding foe ability, and only a settlement heals it.

The camp people join on story beats: Merchant (the prologue wake), Blacksmith (after stage `greenvalley-01`), Innkeeper and Alchemist (`greenvalley-02`), Enchantress (`swamp-01`), Aetherist (`desert-02`). Stations open the same way: Summon (`lanternroad-02`), bounties (`lanternroad-03`), caravan (`swamp-02`), Crucible (`desert-01`).

## Stage recipe

A stage is one object in `stages.json`.

| Field | Meaning |
|---|---|
| `Id`, `Name`, `Theme` | Unique id, player name, region. |
| `Waves` | Exactly 5. Each wave has `Enemies` (class, level, position) or a `Group` id from `encounters.json`; optional `Guests`, `Recruitables`, `SurpriseSpeaker`. |
| `LevelOverride` | The level floor for every foe on the stage. |
| `Rules` | Board rule ids. |
| `Blocks` | Rock tiles. |
| `Background`, `Music`, `Intro`, `Scenes` | Presentation. |
| `PartySize`, `Lessons`, `Withdraw`, `Seed`, `IsTest` | Tutorial, prologue and test use. |

`Intro` and `Music` are presentation only. A guest standing at victory joins the roster. Board size, spawning and wave turnover are in [battle board](03-battle-board.md). Foes and drops are in [enemies](06-enemies.md).

**Pacing rules** (`python -I tools/region_waves.py check <theme|all>`):

- 10 stages in the region.
- Each stage's power is at least 90% of the one before (`RISE_FLOOR`); a stage with a board rule counts 1.25 times (`RULE_BONUS`).
- The last wave is the strongest, or at least 90% of the strongest (`LAST_WAVE_SLACK`).
- No wave is below 60% of the first, and no roster repeats in a region.
- Stage 10 fields a boss: a class with `BossPhases` or a footprint larger than 1x1.

Arrival levels and win-rate targets are in [BALANCE_TARGETS](../BALANCE_TARGETS.md).

## Hand-crafted battles and the Crucible

Every campaign stage and road battle is hand-authored. Only the Crucible is generated.

**Road battles** (`Meta/RoadBattles.cs`, library under `Resources/Content/battles/`).

| Type | Library kinds | Rules |
|---|---|---|
| Ambush | `Ambush`, `Hunt`, `GameAnimals` | 1 wave (`MaxEncounterWaves`). Winning pays 1 or 2 of each wave's material and quells the space. Retreat steps back one. |
| Keep hunting | `GameAnimals` | XP x `1 + min(0.5, 0.1 x chain)`. Meat becomes Food, up to 4 per party hero per chain (`CarryPerHero`). |
| Set piece | `Guardian`, `WildBoss`, `Defend` | The same battle every visit, no elite or level offset. Winning sets a checkpoint without healing. |

- The picker takes the region's battles of the wanted kinds, in a difficulty tier band, preferring the families of the region's stage foes (weight 4 for the terrain bias, 3 for a quest foe).
- A road battle is built at the party's level.
- Each region draws its own battles. Every region has its own set of every kind, built from its own stage foes: `road.json` holds 5 `Ambush`, 5 `Hunt` and 3 each of `Guardian`, `WildBoss` and `Defend` in each region after the Tithe Moors (whose set is `moors_batch1.json`), and `animals.json` holds the game. An ambush's one wave is about 0.5 to 0.8 of the region's mean stage wave; a set piece's three waves rise from about 0.6 to 1.2. Named bosses stay on the stages, and no road battle fields a ward engine, since only Lightning hurts one well and a set piece blocks the road.

**The Crucible** is an endless arena started from a camp. See [economy](08-economy.md#the-crucible).

## Replay and New Game+

- A cleared stage can be replayed. First-clear rewards pay once. A replay can pay an XP find and a Camp Kit (12.5%). On a win, a hero below the foes' level gets catch-up XP (`Formulas.CatchUpXp`).
- New Game+ needs every campaign stage cleared (`Progression.StartNewGamePlus`). It resets cleared stages, road reach, seen entries, crawls, dialogues and the ending flag. It keeps everything else.
- Each cycle adds 10 enemy levels (`NgPlusLevelStep`) and pays coins x `1 + 0.5 x cycle` (`NgPlusCoinBonus`). All vendor tiers and camp stations are open, and onboarding steps count as done.

## How to add a region or stage

**A stage.**

1. Add it to `stages.json` with a unique `Id`, 5 non-empty waves and a `LevelOverride` that does not fall.
2. Add `{"Kind":"Stage","Id":"<id>"}` to the theme's `Entries` in `campaign.json`. Keep 10 stages per region.
3. Run `python -I tools/region_waves.py check <theme>` (`pool` and `budget` help to build waves).

**A region** also needs:

1. A theme in `campaign.json` with `HasCrawl`, `MilestoneReward` and its 10 stages.
2. A chapter in `storylines/cdos.json` (`Id`, `Region`, `Card`), and the chapter crawl entry after the previous region's last stage.
3. Terrains in `RegionRoad.Terrains` and place names in `roadspots.json`.
4. A settlement in `settlements.json` and its `Settlement` entry.
5. A `region/<theme>` crawl, and a vendor tier step in `VendorTiers.OpensAfter` if the Merchant should open stock there.
6. Road battles of every kind under `battles/<theme>/`, listed in `battles/index.json`.

Then regenerate the catalogues with `python tools/gdd_catalog.py`.
