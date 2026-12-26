# Enemies and bosses

> How a foe is built and thinks, every family, every boss, and the counter each one asks for.
>
> Part of the [game design document](../GDD.md). Full records: [enemy catalogue](catalog/enemies.md).

Every foe must have two answers. The **prepared** answer is something the player brings: a hero, an ability, an item or
gear, fixed when the battle starts. The **brute-force** path needs none of them: slide, pincer and out-level it.

## Anatomy of an enemy

A foe is one `ClassDef` row in `Resources/Content/classes.json` with `Team: "Enemy"`. Its rules are data on that row.

| Field | What it does |
|---|---|
| `BaseStats`, `Growth`, `Milestones` | Stats by level (`Formulas.StatsAtLevel`). |
| `Resistances` | Damage multiplier per element. Above 1 is a weakness, 0 is immune. |
| `Tags` | `Sentient` lets it pincer. `Agile` lets it dodge pincer blows. `Boss` makes it boss-like. `Remains`, `Egg` and `Mimic` switch on those behaviours. |
| `Brain`, `Targeting` | How it moves and whom it wants. |
| `MoveRange`, `AttackRange` | Steps per turn. A range above 1 shoots in a straight row or column. |
| `ChargeAbility`, `ChargeShape` | The spell it telegraphs on the timeline. |
| `Abilities` | Passives, reactives and the special moves the planner looks for (lob, bury, burrow, rune, sabotage). |
| `Support` | What it lends a pincer it stands behind. Every enemy must have one. |
| `Trap`, `Trail` | A trap it lays beside itself; a trap or mark it leaves on tiles it walks off. |
| `OnHitBuff`, `OnHitChance`, `OnHitTurns` | The status a landed blow may inflict. |
| `Plates` | Armor walls by side, in pips. `Unyielding` pips come off only to a `ShattersPlate` ability. |
| `Heavy`, `Footprint`, `SnakeSegments` | Cannot be moved; 2x2 body; trailing body segments. |
| `ImmuneBuffs`, `RuleImmune` | Statuses and region rules it ignores. |
| `Remains`, `DeathBurst`, `OnDeathRule` | What happens where it falls. |
| `LaysEgg`, `EggInterval` | Lays an egg every Nth turn; the egg hatches into another of the layer on its own turn. The Naga (`naga00`) lays a `nagaegg` every 4th turn. A hatchling never lays and pays no loot. |
| `BossPhases` | HP thresholds with an on-enter ability. |
| `XpReward`, `DropTable`, `Meat` | What it pays. |

- **Family.** In this chapter a family is the class id without its trailing digits (`frog00` to `frog03` are `frog`).
  Sounds and hit effects (`attacktypes.json`, `hitfx.json`) look up the exact id first, then the family.
  `families.json` is the hero families and has nothing to do with foes.
- **Breeds** (`breeds.json`: normal 800, red 120, shadow 20, gilded 8, spectral 2) recolour a foe and change no rule.
  Bosses, remains and art without a region mask never roll one.
- **Remains.** `corpse` blocks its tile, has no turn, never rises, does not hold up a wave and rots after 6 player
  actions (`CorpseDecayActions`). `gravestone` and `bonepile` have 25% of the owner's max HP (`RemainsHpFraction`),
  hold the wave open, and raise the owner on their third turn (`RemainsTurnsToRise`) at half HP. It rises once, pays
  nothing the second time and leaves no new remains.
- **Snakes.** A body segment has half the head's max HP and no turn. While any segment behind it lives, a blow on a
  segment or the head lands at x0.25 (`ArmoredDamageShare`). Cut from the tail. A snake never retreats, and a head stuck for three turns swaps ends with
  its tail (`CoilTurnsRoundAfter`).

## How enemies decide

### One turn, in order

The first step that claims the turn ends it (`BattleRunner.RunEnemyTurn`).

1. Remains count down or rise; an egg hatches.
2. Turn-start triggers fire. An egg layer lays.
3. Boss phases advance: every threshold the HP has fallen to is entered, and its ability resolves at once, free.
4. An immobile foe skips. A frightened foe flees up to `MoveRange` steps and does not attack.
5. A rule-breaker's start-of-turn rule bites (see Bosses).
6. Brain tricks: Skirmisher strike and retreat, Blinker, Burrower.
7. A walk that completes a pincer is taken.
8. An afterimage in reach is struck.
9. A charge is queued, if the foe is not already casting.
10. Sabotage, bury, rune, burrow, lob, then trap-laying.
11. A walk that sets up or joins a pincer is taken.
12. Otherwise it marches up to `MoveRange` steps, re-planning each one.
13. It attacks, then turns its plate walls and runs end-of-turn effects.

**Standing next to a foe is the basic counter.** With a hero adjacent it cannot charge, lob, bury, lay a trap, paint a
rune, burrow or sabotage. The one exception is a boss phase with `PrefersCharge` (the Captain and the Hierarch below
half HP).

### Whom it wants

| `Targeting` | Picks |
|---|---|
| Closest | The nearest hero. |
| Weakest | The lowest current HP. |
| Threat | The hero who has dealt the most damage; Closest until someone has. |
| Squishy | The lowest Vitality, then max HP. |
| Caster | The highest Intelligence plus Wisdom. |
| Erratic | A different hero by a hash of the clock and its id. |
| Auto | Weakest at Intelligence 14 or more, else Threat if it can pincer, else Closest. |

Ties go to distance, then HP, then id. A prone hero is never picked. A taunting hero in reach overrides everything.

### Brains

| `Brain` | Behaviour | Counter in sliding terms |
|---|---|---|
| Hunter | Closes on its target. | Let it come into a pincer lane. |
| Relentless | Same, and never retreats. | Same. |
| Berserker | Charges in, ignores flanking danger, never retreats. | It walks between your heroes. |
| Pack | Scores +1.5 per ally beside it. | One pincer catches several. |
| Guardian | Stays beside the most valuable ally (Boss, caster, Commander, Medic). | Pull it off, or take the ally first. |
| Commander | Holds about 3 tiles back behind an ally. | Break the screen, then pincer. |
| Kiter | Holds about 3 tiles, or its attack range with a firing lane. | Reach, pull, or stand adjacent. |
| Trapper | Holds about 3 tiles and lays traps. | Disarm, or route around. |
| Medic | Stays one tile from the most wounded ally. | Kill it first. |
| Ambusher | Waits until a hero is within 2 tiles, for at most 3 turns (`AmbushPatienceTurns`). | Set the pincer before you approach. |
| Sluggish | Moves every other turn. | Position on the rest turn. |
| Skirmisher | Adjacent at turn start: strikes at x0.8, steps one tile away. | It is still one tile off; close again. |
| Hopper | May leap two tiles over units or blocks. | Root it, or pincer with a long chain. |
| Duelist | Wants exactly one hero adjacent. | Two adjacent heroes unsettle it. |
| Stalker | Avoids tiles beside several heroes. | Approach from two sides in one drag. |
| Bomber | Dives where it touches the most heroes; bursts on death. | Do not cluster. |
| Scavenger | Retreats below half HP. | Finish it in one pincer. |
| Blinker | Every 2nd turn, appears beside its target and strikes. | Keep the wounded in a pair. |
| Burrower | Every 3rd turn, surfaces beside its target and strikes. | Pincer it where it surfaces. |
| Sentinel | Never moves. | Walk to it. |
| Flee | Always runs. | Corner it, or use reach. |

- **Retreat.** Below 30% HP (`RetreatHpThreshold`) most foes step away. Scavengers do so below 50%. Berserker,
  Relentless, Bomber and Sentinel never do.
- **Penned in.** A foe avoids hazard tiles until it has been idle for 6 turns (`HazardPatienceTurns`).
- **Last foe.** The last foe standing retreats for at most 3 turns (`LastFoeRetreatTurns`), then fights.
- **Lone hero.** With one hero left no foe retreats, and Commander, Trapper, Kiter, Medic and Ambusher act as Berserker.
- **Last of its escorts.** A Commander, Trapper, Kiter or Medic with no fighting ally left also acts as Berserker.

### Choosing a tile

`EnemyPlanner.PlanStep` scores staying and each legal step, and takes the highest. It never steps into a hazard.

| Term | Score |
|---|---|
| Distance to target | -1 per tile; +1 per tile when retreating |
| Ranged, not retreating (replaces the line above) | -1.5 per tile off `AttackRange`; +3 with a shot; -2 if adjacent |
| Adjacent to target | +2 |
| A retreating foe, or a regenerating one, on a tile no pincer can reach | -3 (`FleeCornerPenalty`, `HoldCornerPenalty`) |
| Would be flanked (not Berserker or Bomber, one-tile only) | -100 |
| Staying put | -0.5 |
| Shoving the Power Amplifier (Weakest or Threat targeting) | +4 |
| Under a shard about to fall | -30 (`ShardFoeAvoidValue`) |
| Forms its own pincer | +50 |
| Backs an ally's pincer | +25 |

Brain terms: Guardian -1.4 per tile from its ward, +3 beside it, +0.6 per tile from the target. Commander -1.3 per tile
off 3, +2 per ally screening it. Bomber +2.5 per adjacent hero. Duelist +2.5 for one adjacent hero, -6 for two. Stalker
-1.5 per adjacent hero past one. Medic -1.6 per tile off 1 from its patient. Trapper and melee Kiter hold 3 tiles.

### Pincers and attacks

- Only a one-tile `Sentient` foe (or one with the Pincer keyword) engineers pincers. It may swap through allies and
  heroes like a hero drag. A Commander, Trapper, Kiter or Medic takes only a walk that completes one.
- A foe that ends a pincer resolves it. Otherwise it strikes the adjacent hero its targeting picks. With none, a ranged
  foe shoots the first unit in a straight line within range.
- Enemy strikes are multiplied by 1.2 (`EnemyStrikeMultiplier`).

### Charges

A charge is a telegraphed cast on the timeline (default 2.5 s, or the ability's `CastTime`). `Single` shapes follow the
target unit; `Line` marks tiles from the caster to the board edge, so step off them.

- **Readiness.** Foes pay as heroes do. A charge spell recharges over 90 s of battle time, starts full
  (`FoeChargeStart` 1.0) and costs 15% of the caster's max HP. So a caster opens with its lesson, then settles to its
  own rhythm, and a foe at 15% HP or less cannot charge. A special skill (lob, bury, burrow, rune, sabotage) recharges
  over 75 s, from half.
- **Rest turn.** After Smite or Siege Shot (`RestTurns` 1) the foe's next turn comes one of its own turns later: the
  opening to pincer it.
- **True wounds.** Soulfire, Hellfire and Hook Line wound. A Ward takes the wound in the hero's place and breaks; the
  damage still lands, cut as usual. So a brought Ward answers them as an interrupt does.
- **Stagger.** Any damaging hit on a casting foe delays it: `0.6 x (1 + attacker STR / 20) / (1 + its WIS / 15)`
  seconds. It may shrug the delay, `min(60%, WIS x 1.5%)`. A cast is never cancelled by a hit.
- Full casting and damage rules: [chapter 4](04-battle-actions.md).

## Families

"Prepared" names one bring-along answer. "Brute" is the path with none.

| Family | Lesson | Behaviour | Prepared | Brute |
|---|---|---|---|---|
| `slime` | Ground control | Sluggish. Slime trail that Slows. Some lob a glob that hatches in 8 s. | Fire clears trail and glob (Fire Flask) | Step on the glob; pincer on the rest turn |
| Acid Slime (`slime03`) | Tend your gear | Its touch and a charged Acid Spit leave Corroded: weaker blows, worse each turn. First met on The Tithe Moors VII; a pair beside a tree golem on IX. | Whetstone supporter; Pocket Whetstone; cleanse | Kill it first; let a clean hero strike and the corroded one support |
| `frog`, `toad` | Hitting it has a price | Hopper. Toxic Skin poisons attackers; toad Slows. Weak Lightning. | Storm Flask or `bolt`; Antidote | Pincer and absorb the poison |
| `bat`, `flyingmonkey` | Some things dodge a pincer | Skirmisher, Erratic, Agile. Bat drains; monkey Blinds. | Reach grounds them; Cheer! supporter | Keep pincering until it lands |
| `vulture` | Do not feed it | Scavenger. Heals when an ally falls. | Kill it first, with reach | Burst it in one pincer |
| `ganger` | Protect the weak | Pack, hunts Squishy, Blinds, Empowered by deaths. | Taunt (`tank`); cleanse | Screen the soft hero |
| `goblinthug` | Look before you step | Trapper. Caltrops. Blinds. | Disarm Kit | Route around; close on it |
| `soldier` | Flank the plate | Duelist. Front plate. Counter Attack. | `sunder`; many-strike skills | Pincer from the sides |
| `captain`, `collector`, `moorcaptain` | Interrupt and flank | Rally (Protection). Collector's front plate is Unyielding and he never moves. | Stagger or silence; `sunder` | Pincer the flanks; stand beside him |
| `lurker` | Set up before you approach | Ambusher, hunts Weakest, Agile, poisons, ripostes a dodge. | Cheer!; Antidote | Two adjacent heroes, pincer |
| `marshshambler` | Mobility | Sluggish. Mire trail. Tough Hide (physical x0.7). | Frost clears mire; an element | Pincer on the rest turn |
| `undead` | Finish the job | Relentless. Lifesteal. Gravestone. Weak Holy. | `cleric_turn_undead`; Blessed Flask | Break the gravestone |
| `skelepede` | Finish the job | Pack. Poisons. Bone pile. Weak Holy. | Blessed Flask; Antidote | Break the bone pile |
| `ghost` | Elements beat spirits | Blinker. Physical x0.8. Slows. Weak Holy. | Holy damage; cleanse | Pincer where it lands |
| `phantom` | Guard the casters | Stalker, hunts Caster, Silences. Physical x0.8. | Taunt; cleanse | Pincer it on arrival |
| `wolf` | Break the pack | Pack. Howl hastens allies. Vengeance. | Stagger the Howl | One wide pincer |
| `werewolf` | Burst, not chip | Berserker. +35% below half HP. Lifesteal. | Shadow Flask (Blind) | Finish from half in one chain |
| `mountaintroll` | Some things will not move | Relentless, Heavy, regenerates 6% a turn. Berserk. | `drifter_float`; Venom Flask | Pincer where it stands, repeatedly |
| `yeti` | Elemental weakness | Hunter. Freezes. Ice trail. Weak Fire. | Fire Flask; cleanse | Pincer |
| `icemauler` | Weakness and telegraph | Guardian. Ice charge. Freezes. Weak Fire. | Fire; stagger | Stand beside it |
| `naga` | Cut from the tail | Ambusher snake. Poisons, ripostes. Weak Lightning. | Lightning | Tail first |
| `sandmaw` | Watch where it surfaces | Burrower. Quicksand trail. Berserk. | Frost clears quicksand | Pincer after it surfaces |
| `scorpion` | Read the mark | Ambusher. Burrow ambush (10 and Poisoned), venom snare. | `hexstalker_flare_shot` forces it up; any element on the burrow; Silence | Leave the marked tile; step on the burrow |
| `hag` | Spread out or close | Kiter. Poison Cloud 3x3 and miasma. May Blind attackers. | Holy or Fire clears miasma; cleanse | Stand beside her |
| `swampmistress` | Kill the healer | Medic, range 3. Mend 30. Toxic Skin. | Stagger | Reach her and pincer |
| `cyclops` | Plan the big hitter | Berserker. Tough Hide. Empowered below half HP. | Elements; Blind | Pincer; it walks in |
| `oni` | Same, faster to kill | Berserker, hunts Threat. +35% below half HP. | Blind | Burst it |
| `treegolem` | Free your pinned hero | Heavy. Regenerates. Roots on every hit. Weak Fire, immune Poison. | Cleanse; Fire | Pincer around the rooted hero |
| `ironbarkgolem` | Strip the walls | Relentless, Heavy, plate on all sides. Counter Attack. | `sunder`; many-strike skills | Break pips with repeated blows |
| `ceramicknight` | Guard-break | Guardian. Plate on three sides. Tough Hide. Immune Poison. | `sunder`; many-strike skills | Pincer from the open back |
| `templar` | Interrupt the holy | Guardian. Plated. Smite. Heals or cleanses as supporter. | Stagger; dispel | Hit the open sides |
| `mechaarmor` | Technology has a fuse | Kiter, Heavy. Thunder charge. May reflect 20%. Plated. | `technician_emp`; `drifter_float` | Pincer the open sides |
| `ward_engine` | One element opens a lock | Guardian, Heavy. Lightning x1.5, physical x0.25, all else 0. | `bolt` or Storm Flask | Many plain pincers |
| `cyberzombie` | Do not cluster | Bomber. 14 damage burst to adjacent. Rots on hit. Weak Holy. | Holy; EMP; Antidote | Kill with one pair, others clear |
| `purpleprototype` | Protect the wounded | Hunter, hunts Weakest. Berserk. | Taunt; heal | Burst it |
| `techgremlin` | Your gadgets can turn | Trapper, Agile. Shock mine, Sabotage. | EMP jams it; Cheer! | Close on it |
| `steppinrazor` | Speed hunts the soft | Skirmisher, Agile, strikes twice, hunts Squishy. | Cheer!; taunt | Pincer until it lands |
| `reaper` | Keep everyone healthy | Scavenger. Lifesteal; heals on a kill. | Heals | Burst it below half |
| `demonlord` | Spread and interrupt | Commander. Fireball charge. Lifesteal. Cannot Burn. | Stagger; Frost | Stand beside it |
| `infernalist` | Know the role | Weak Ice, resist Fire. Zealot burns; Pyromancer calls Hellfire (cross, true wound); Bloodbinder heals; Executioner +50% on the Burning. | Frost Flask or `frost`; cleanse | Healer first |
| `hellspawn` | Do not stay wounded | Weak Ice, resist Fire. All hit +50% below half HP. Red Tide burns a row; scales burn attackers. | Frost; heals | Leave the row; pincer |
| Hellspawn Emberheart (`hellspawn03`) | Do not touch the fire | Wears a Flame Cloak that burns close strikers. First met with two escorts on The Ember Reach V; two stand together at the end of IX. | Reach; Frost Flask or any Ice hit; water; smoke | Pay the Life and burst it: a felled foe burns nobody |
| `harpy` | Stay or scatter with intent | Agile, weak Lightning. Spotter Silences; Shrieker drags heroes in. | Storm Flask; Cheer! | Stand beside the shooter |
| `heavytrooper` | Dismantle the squad | Weak Lightning, resist Poison. Siege line shot, Aegis Ward, Life siphon, Blinding rifle. | Lightning; stagger | Step off the line; pincer |
| `wraithknight` | Fire for the Watch | Weak Holy and Fire, resists Ice. Gravestones. Sentry chills attackers; Vigilant gives Regen; Reaver heals once. | Fire or Holy | Break gravestones |
| `cultist` | Scuff the circle | Weak Dark, resist Arcane. Hymn Silences the party; Psalm Empowers; Confessor heals. Three on runes summon or Empower. | Shadow Flask; stagger | Step on a rune; Confessor first |
| `minotaur` | Kill order | Weak Lightning, resist Arcane. Rage below half HP or when kin fall; stampede; Bull Rush line. Raging is Heavy. | Lightning; stagger | Step off the line; Boss first |
| `voidsentinel` | Step off the line | Guardian. Void Beam Silences. Ward below half HP. Weak Holy, resists Dark. | Holy; stagger | Pincer the flanks |
| `mockingecho` | Your moves can be turned | Kiter. Casts your last skill or spell back. Hurries its allies. May reflect. | Silence stops both; Stagger | Win by sliding alone |
| `mannequin` | Bait | Sentinel. Counter Attack. | Heals | Pincer it |
| `holdwright`, `holdram`, `holdmarksman` | Walls have gaps | Front plate. Raises barricades; rams them; shoots over them. | `sunder`; many-strike skills | Pincer on an open side |
| `shardcaller`, `shardskitter`, `crystalbrute` | Read the sky | Calls or triggers shard strikes. Brute is Heavy, all-plated, immune to shards. | `sunder`; reach | Stand off the telegraph |
| `chainwarden`, `hookthrower`, `anchorhulk` | Formation can be broken | Hauls the anchor; hooks a hero 2 tiles (true wound); Hulk is Heavy, all-plated. | Stagger; reach | Re-form; pincer |
| `tidestrider`, `stormcaller`, `bloatdrowner` | Water conducts | Weak Lightning. Leaves you Wet; shocks all in floodwater; bursts into flood. | Lightning; Frost makes ice | Stay dry; pincer |
| `spireburrower`, `pitlurker`, `spireshover` | The floor fails | Burrows and buries mines; caves in on death; cracks and shoves. | Disarm Kit; mobility | Avoid cracked tiles |
| `lampsnuffer`, `duskstalker`, `gloommender`, `duskmimic` | Hold the light | Snuffs braziers and blinds; hunts; charges Mend (30) on its most wounded ally from the dark; wears a hero's face in the dark. | `hexstalker_flare_shot` lights tiles; Stagger the Mend | Stand within 2 tiles |
| Game animals: `badger`, `boar`, `capling`, `coyote`, `elk`, `fox`, `grouse`, `hedgehog`, `pheasant`, `rabbit`, `snowhare`, `squirrel`, `wildgoat` | Hunting | No abilities. Brain only; capling may put to Sleep. | Reach; cleanse Sleep | Pincer |

`chronomancer` and the named bosses are under Bosses. `corpse`, `gravestone` and `bonepile` are remains. `nagaegg`
is laid by the Naga; break it before it hatches. Its answer is Lightning (x1.5).

## Threats and their counters

| Threat | Prepared | Brute |
|---|---|---|
| Poison, Blind, Silence, Slow, Root, Sleep, Freeze, Burn | Cleanse (`aegiswardens_cleansingvigil`, `cleric`); Antidote; immunity passives | Heal through; wait it out |
| Elemental weakness | The element (hero or flask) | Physical pincers |
| Plate | `sunder` (`barbarian`, Lv 11), or a skill of many strikes: each strike takes one pip, whatever its damage or element | Attack an open side; wear pips down |
| Heavy | `drifter_float` | Come to it |
| Agile (dodges pincer, supporter and extra blows) | A Cheer! supporter: `bluelion`, `dervish`, `herald`, `monstertamer`, `pandagirl`, `prizefighter`, `tactician`, `warchief` | Repeat until it hits |
| Fliers (`Flying` tag) | A reach shot or hook (`GroundsFliers`, 12 actives) grounds one through its next turn: 1 tile, no dodging | Pincer it where it lands |
| Kiters and shooters | Reach (`ranged_quickshot`, flasks), pulls (`grappling_hook`) | Stand adjacent |
| Charges | Stagger; `silence`, `disrupt`, `duelist_cut_the_casting_hand` | Hit the caster; step off; spread |
| Foe buffs | `thief_swipeboon`, `darktemplar_unmake`, `raider_strip`, `redmage_dispel` | Outlast the buff |
| Backline hunters | Taunt | Screen with bodies |
| Traps and hazards | Disarm Kit, Purifying Salts, the clearing element | Walk around |
| Casts turned back (echo) | Silence; Stagger | Do not cast |

No family lacks both a prepared answer and a brute-force path. The thinnest prepared answers are the game animals and
`mannequin`, which need none, and `duskmimic`, whose only brought answer is a light.

Stage-by-stage demands are in [ABILITY_ROSTER.md section 2](../ABILITY_ROSTER.md#2-threat-map).

## Bosses

A foe is **boss-like** (`Unit.IsBossLike`) if it has the `Boss` tag, `BossPhases`, or a stage rule-break. It gets the
top-bar HP gauge, and cannot be frightened or tamed. `naga00`, `cyclops01` and `cyclops02` are
ordinary foes without the tag; a stage that gives one a rule-break makes it boss-like there.

### Rule-breakers

A stage spawn may set `RuleBreak`. That one foe breaks one standard rule, announced on arrival. A frozen or sleeping
rule-breaker skips the rule with its turn.

| `RuleBreak` | The rule it breaks | Effect | Counter |
|---|---|---|---|
| `TwinTurn` | One turn at a time | With no hero adjacent after its turn, marches and strikes again. | Keep a hero beside it. |
| `AxisWard` | Every pincer lands | Same-row pincers glance off. The third shatters the ward. | Pincer top to bottom. |
| `MireSwap` | One tile at a time | With a hero adjacent, swaps with its ally farthest from the party. | Kill the allies first. |
| `GravityStamp` | Only you move heroes | Every 2nd turn, drags heroes within 3 tiles 2 tiles closer. Warns one turn ahead. | Stay out of reach, or use the drop to pincer. |
| `Undying` | The fallen stay down | First death with a thrall standing: rises at half HP, debuffs shed. A thrall is any other foe, or for the Hierarch only the Choir (the class's `UndyingKin` tag). | Kill the thralls first. |

### Each boss

Phase thresholds are shares of max HP. "Wave 5/5" is the stage's wave. Stats are in the catalogue.

#### Ward-Engine (`ward_engine`)
- **Where.** `prologue-ward`, one wave.
- **Pattern.** Guardian, Heavy. No phases.
- **Counter.** Lightning. Plain blows work at a quarter.

#### Tithe Collector (`collector`)
- **Where.** `prologue-bridge-a`, `prologue-bridge-b`.
- **Pattern.** Sentinel. Charges Rally; Empowered when an ally falls. Unyielding 4-pip front plate.
- **Counter.** Flank him, or `sunder`.

#### The Captain (`moorcaptain`)
- **Where.** `greenvalley-03`, wave 5/5. `TwinTurn`.
- **Phases.** At 50%: rallies at once, then charges even with a hero adjacent.
- **Counter.** Keep a hero beside him; flank the front plate; stagger Rally.

#### Greymane (`greymane`)
- **Where.** `greenvalley-10`, wave 4/5.
- **Pattern.** 2x2 Berserker, hunts Weakest. Lifesteal; +35% below half HP.
- **Phases.** At 50%: Enrage (its next turn comes sooner).
- **Counter.** Pincer along a whole side. Burst from half HP.

#### Holdwright (`holdwright`)
- **Where.** `greenvalley-10`, wave 5/5. `AxisWard`.
- **Pattern.** Raises barricades; front plate.
- **Counter.** Pincer top to bottom on an open side.

#### Heartwood Colossus (`heartwoodcolossus`)
- **Where.** `bloom-10`, wave 5/5.
- **Pattern.** 2x2, Heavy, Sluggish. Roots on every hit; regenerates 6%. Immune to Poison and Sleep.
- **Phases.** At 50%: Enrage.
- **Counter.** Fire (x1.5) and cleanse. Brute: pincer a side on its rest turns.

#### Oni chief (`oni02`)
- **Where.** `lanternroad-03` and `lanternroad-10`, wave 5/5. `Undying`.
- **Pattern.** Berserker, hunts Threat.
- **Counter.** Clear his escort first.

#### Cyclops (`cyclops00`)
- **Where.** `lanternroad-10` and `cave-06`, `cave-07`.
- **Pattern.** 2x2 Berserker. Tough Hide; Empowered below half.
- **Phases.** At 50%: Enrage.
- **Counter.** Elements beat Tough Hide; pincer a whole side.

#### Mecha Armor (`mechaarmor01`)
- **Where.** `desert-03`, wave 5/5. `AxisWard`.
- **Pattern.** Heavy Kiter. Thunder charge; plate on front and sides.
- **Counter.** Pincer top to bottom; the back is open.

#### Great Sand Maw (`greatsandmaw`)
- **Where.** `desert-05`, wave 5/5, with a `GravityStamp` Crystal Brute.
- **Pattern.** 6-segment Burrower, quicksand trail, Berserk.
- **Phases.** At 50%: Enrage.
- **Counter.** Tail first. Frost clears the quicksand.

#### Swamp Mistress (`swampmistress00`)
- **Where.** `swamp-03`, wave 5/5. `MireSwap`.
- **Counter.** Cut down her allies; stagger Mend.

#### Lich (`lich`)
- **Where.** `swamp-05`, wave 5/5.
- **Pattern.** Commander, range 3, resists Dark. Soulfire: 3x3 Dark, may Burn, true wound. Leaves a gravestone.
- **Phases.** At 50%: Soul Harvest (5 Dark to every hero, heals 6 per hero).
- **Counter.** Holy (x1.75); spread; smash the gravestone.

#### Arkgrave Naga (`arkgravenaga`)
- **Where.** `swamp-05`, wave 5/5, beside the Lich.
- **Pattern.** 5-segment Ambusher. Poisons; may counter.
- **Phases.** At 50%: Enrage.
- **Counter.** Tail first; Lightning (x1.5); Antidote.

#### Ashfell Tyrant (`ashfelltyrant`)
- **Where.** `morrowsshadow-03`, wave 5/5.
- **Pattern.** 2x2 Commander. Fireball charge; Lifesteal; cannot Burn.
- **Phases.** At 50%: Enrage.
- **Counter.** Stand beside it to stop the charge; pincer a whole side.

#### Cyclops stamper (`cyclops02`)
- **Where.** `cave-03`, wave 5/5. `GravityStamp`.
- **Counter.** Keep 4 tiles off on the warning, or use the drag.

#### Chronomancer (`chronomancer`)
- **Where.** `still-03`, wave 5/5. `TwinTurn`.
- **Pattern.** Kiter, range 3, cannot be Frozen or Slept. Temporal Drag: 4 Arcane and Slowed to all. Time Slip may push an
  attacker's turn back.
- **Phases.** At 40%: Rewind (heals 20, skips ahead).
- **Counter.** Keep a hero beside her; cleanse Slowed or haste.

#### Chain Warden (`chainwarden`)
- **Where.** `cave-05`, wave 5/5. `GravityStamp`.
- **Counter.** As any stamper; it hauls the anchor, so stagger the charge.

#### Hoarfrost Skelepede (`hoarfrostpede`)
- **Where.** `cave-05`, wave 5/5.
- **Pattern.** 3-segment Pack snake. Poisons. Leaves a bone pile.
- **Phases.** At 50%: Enrage.
- **Counter.** Tail first; Fire or Holy (x1.5); break the pile.

#### Kiln Guard captain (`ceramicknight06`)
- **Where.** `cityruins-03`, wave 5/5. `AxisWard`.
- **Pattern.** Guardian, plated on three sides, Tough Hide.
- **Counter.** Pincer top to bottom from the back.

#### Cathedral Colossus (`cathedralcolossus`)
- **Where.** `cathedral-03`, wave 5/5, with the Hierarch.
- **Pattern.** 2x2 Guardian. Plate 5 front, 3 each side. Immune to Poison and Sleep.
- **Phases.** At 50%: Enrage.
- **Counter.** Its back is open; `sunder` or many strikes break a wall.

#### Hierarch (`hierarch`)
- **Where.** `cathedral-03`, wave 5/5. `Undying`. A Choir Cantor stands with them.
- **Pattern.** Hunter, hunts Weakest, Vampire's Kiss. Tithe Draught: 5 Dark to all, heals per hero.
- **Phases.** At 50%: Open the Reservoir (heals 25, Empowered, skips ahead), then charges even with a hero adjacent.
- **Counter.** Kill the Cantor first; stagger the Draught.

## Bestiary and Info mode

Knowledge is per class and comes from defeats (`BestiaryKnowledge`). This battle's kills count at once. A lost or
retreated battle still credits its kills.

| Defeats | Adds |
|---|---|
| Seen | Name, description, its card (what it does and what beats it), drops, Heavy and Agile lines |
| 1 | Elemental weaknesses and resistances |
| 2 | Speed |
| 3 | HP and stats |
| 10 | Abilities, support, brain and targeting |

- **The card shows from the first meeting** (`BestiaryKnowledge.CardText`), because losing teaches: a player who lost to a
  foe can read what beats it. A sentence that names an element the foe is weak or resistant to is held back until the
  first kill reveals its elements.
- **Stage intel** (`StageIntel`). The stage confirm card and the road's stage sheet name the armored foes with their walls
  and pips, and the Agile foes, that the party has met, or all of them once it has lost there. An unknown stage says nothing.
- **Aiming.** A foe whose elements are known is tagged "Weak ×1.5", "Resists" or "Immune" to the aimed move.
- **Weakness mark.** A foe's tile wears its weak elements' icons, "?" before its first kill, and nothing when it has no
  weakness. Its card says "Weakness: ?" until then, one mark for all eight elements.
  The kill that teaches it flips every "?" of that kind over into the icons, with one chime (`battle.reveal`, GG-T3404).
- **Weak and resisted hits (GG-T3404).** A blow on a weakness holds its frame 90 ms longer, rings (`battle.weak`) and
  calls a big "Weak!". A resisted one gives a dull clink and "Resisted". Both play in pincers and after the cast
  cinematic too. A miss adds nothing. Under the Momentum arm the bar's motes leave the foe that was hit. The dials are
  in the Hit Lab ([FEEL_LAB](../FEEL_LAB.md)).
- A class with `RevealResistances` (only `ward_engine`) shows its elements from the start.
- **Info mode** (the magnifier) taps any tile. A foe's card always shows its next action, any charge and its plate
  walls. The rest is gated by the table above, and a locked row says how many more defeats it needs.
- The **Bestiary** groups foes by region in campaign order. Unmet foes are one "?" card per region.

## Scaling and difficulty

| Quantity | Rule |
|---|---|
| Level | `max(spawn Level, stage level) + NewGamePlus x 10` (`NgPlusLevelStep`) `+ dial level offset`; bounty targets +2 |
| Max HP | `floor(12 + VIT x 5 + level) x 0.45` (`EnemyHpScale`) `x party scale x dial HP` |
| Strike damage | `x 1.2` (`EnemyStrikeMultiplier`) `x party scale` |
| Any damage to a hero | `x dial damage`, at least 1 |
| Party scale | `1 + 0.3 x (party size - 3)`, never below 1 |
| Plate pips | As authored; no scaling |
| XP | `XpReward + level x 2 + (STR + VIT) x 0.10 + (INT + WIS) x 0.08` |
| Coins | The drop table's range, else 0.4 of the XP (`CoinXpShare`), +/-20%; above foe level 9 that share falls as 9 / level |

The dial is 1 to 10, default 10 (`DifficultyTable`). Level 10 is the designed fight. Level 1 gives foes 55% HP, 60%
damage, 60% speed and -2 levels. Test stages use no scaling.

**Worked example.** `soldier00` at level 1 has Vitality 12: `floor(12 + 60 + 1) = 73`. At dial 10 with three heroes it
spawns with 73 x 0.45 = 33 HP. With five heroes: 73 x 0.45 x 1.6 = 53. At dial 1 with three: 73 x 0.45 x 0.55 = 18.

## How to add an enemy

1. Add the row to `classes.json`: `Team: "Enemy"`, stats, `Tags`, `Brain`, `Targeting`, `Support` and any fields from
   Anatomy. Write no story text there.
2. Name its lesson, its prepared counter and its brute-force path. A foe lacking either path does not ship.
3. Draft `class:<id>` (and `bark:bossphase/<id>/<n>` per phase) in Prose.
4. Add its portrait (1024x1024, transparent) under `Resources/Portraits`.
5. Add an `attacktypes.json` entry for its family if the default (blunt) is wrong, and `hitfx.json` if it needs its own
   hit.
6. Field it in a `stages.json` wave; add a drop table if wanted.
7. Run `python tools/gdd_catalog.py` and add its family row here.

A new brain, rule-break or special move needs code in `EnemyPlanner` or `BattleRunner`.
