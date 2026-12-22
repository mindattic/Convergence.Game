# Heroes and progression

> How a hero is built, grows, is equipped, joins and bonds.
>
> Part of the [game design document](../GDD.md). Full records: [heroes](catalog/heroes.md),
> [abilities](catalog/abilities.md), [passives](catalog/passives.md), [items](catalog/items.md).

## Anatomy of a hero

A hero is a class. There is one of each: the save holds at most one Cleric. A hero class is a `classes.json` row with
`Team: "Hero"`. There are 70.

| Part             | Field                                      | Rule                                                                        |
|------------------|--------------------------------------------|-----------------------------------------------------------------------------|
| Identity         | `Id`, `Name`, `Card`, `Family`, `Tags`     | `Family` is one of `martial`, `brawn`, `shadow`, `wild`, `brains`, `grace`. |
| Role             | `Role`                                     | `Tank`, `Healer`, `Mage`, `Striker`, `Support` or `Ranged`.                 |
| Stats            | `BaseStats`, `Growth`, `Milestones`        | See [Stats and growth](#stats-and-growth).                                  |
| Body             | `MoveRange`, `Footprint`                   | Every hero is 1x1 with `MoveRange` 1.                                       |
| Actives          | `Abilities` (Skill and Spell entries)      | Exactly 4, on no other hero.                                                |
| Innate passives  | `Abilities` (Passive and Reactive entries) | Always on.                                                                  |
| Starting loadout | `DefaultLoadout`                           | 4 entries: three actives and `item:x_potion`.                               |
| Supporter action | `Support`, `Passives`                      | What the hero does when chained behind a pincer attacker.                   |
| Element          | `Element`                                  | Only the six coloured ninjas and the Night Hunter have one.                 |
| How it joins     | `Acquire`                                  | See [Joining the party](#joining-the-party).                                |

A save keeps, for each hero (`HeroSave`): total XP, carried Life, true wounds, known abilities, the 4 loadout slots,
switched-on learned passives, worn gear, Echoes and the female or male look.

## The roster and its roles

The role says what the hero is brought for. It also steers story picks (see [Joining the party](#joining-the-party)).

| Role    | Heroes | Job                                                 |
|---------|--------|-----------------------------------------------------|
| Tank    | 10     | Draws the enemies and protects the casters.         |
| Healer  | 9      | Mends and cleanses.                                 |
| Mage    | 6      | Elemental damage at range.                          |
| Support | 10     | Tempo, field tools, rallying the party.             |
| Ranged  | 3      | Precision damage that does not need to be adjacent. |
| Striker | 32     | Pincer damage and melee skills.                     |

The player swaps heroes per stage to bring the right counter: cleanse for poison, Lightning for amphibians, Arcane or
guard-break for armor plate. The last column is that counter, read from the hero's four actives. Ids differ from names
in places (`assassain`, `sister` = Acolyte, `blackwitch` = Hexer, `whitewitch` = Lightweaver, `shieldmaiden` =
Shieldguard, `pandagirl` = Panda Keeper).

| Hero           | Role    | Joins by                                           | Stage problem it answers                                                                    |
|----------------|---------|----------------------------------------------------|---------------------------------------------------------------------------------------------|
| Dark Templar   | Tank    | Wanderer                                           | templars and casters: clumps a wave, silences, strips boons                                 |
| Defender       | Tank    | Wanderer                                           | big blows and backline hunters: walls, bashes, swaps in for an ally                         |
| Jade Knight    | Tank    | Wanderer                                           | cultists and backline hunters: Dark drain, drags the hunter in, cleaves plate               |
| Knight         | Tank    | Default party                                      | the opening stages: shoves into the pincer, guards an ally, pins fliers, judges undead      |
| Myrmidon       | Tank    | Mercenary                                          | lines and chargers: rushes back, stomps a ring, spears fliers                               |
| Paladin        | Tank    | Wanderer                                           | undead and sleep: heals and wards, Holy smite, an oath against sleep and fear               |
| Shieldguard    | Tank    | Wanderer                                           | backline hunters, sleep and undead: row taunt, hymn, mending, Holy spear                    |
| Tank           | Tank    | Wanderer                                           | backline hunters and big blows: taunt, last stand, overrun, crushes plate                   |
| War Chief      | Tank    | Wanderer                                           | tempo, plants and ice foes: bolsters a hitter, marks, throws fire                           |
| Warden         | Tank    | Summon Circle                                      | ailments, pulls and backline hunters: guards, wakes and cleanses, anchors                   |
| Acolyte        | Healer  | Wanderer                                           | poison, big blows and undead: party heal, rescue cleanse, ward, holy light                  |
| Alchemist      | Healer  | New game pick only                                 | poison and slime: cleanses, soaks and oils foes for elemental partners                      |
| Cleric         | Healer  | Default party                                      | undead and poison clouds: party cleanse, Holy rite on every undead, line-wide stop          |
| Doctor         | Healer  | Mercenary                                          | poison and brutes: treats wounds and ailments, sleeps a hitter, revives                     |
| Herald         | Healer  | Wanderer                                           | poison, crit supporters and undead: regen, cleansing life gift, blinding light, Holy call   |
| Lightweaver    | Healer  | Wanderer                                           | big blows, plate and infernals: pre-emptive wards, Arcane fire, blizzard                    |
| Monk           | Healer  | Wanderer                                           | undead, casters and ailments: self-heal, Holy palm, quiets casters, moves debuffs onto foes |
| Sage           | Healer  | Story                                              | casters, cultists and undead: silences, shields and cleanses, hallowed word                 |
| White Ninja    | Healer  | Wanderer                                           | poison, infernals and plated casters: cleanse, mending, Ice veil, Arcane slash              |
| Drifter        | Mage    | Stage guest                                        | infernals and Heavy foes: freezing areas, Float to move Heavy foes, thundersnow             |
| Harbinger      | Mage    | Wanderer                                           | plate, casters and ice foes: Arcane omen, blinding eclipse, unmakes casts, meteor           |
| Hexer          | Mage    | Wanderer                                           | cultists and templars: Dark that blinds and drains, curse links, strips wards               |
| Operative      | Mage    | Wanderer                                           | amphibians, harpies and infernals: storm bolt, lightning traps, cryo mine, bomb             |
| Red Mage       | Mage    | Story                                              | ice foes, plate and templars: fireball, firewall, Arcane spellblade, ranged dispel          |
| Ritualist      | Mage    | Mercenary                                          | cultists, casters and brutes: festering curse, soul siphon, binding circle                  |
| Blue Lion      | Support | Wanderer                                           | backline hunters: draws or scares foes, pounces clear, thunder roar                         |
| Courier        | Support | Mercenary                                          | tempo: hands out turns, delivers a cleanse anywhere, pushes a flier's turn back             |
| Dervish        | Support | Stage guest                                        | infernals and berserkers: fire dance, slowing ground, ward, blinding sand                   |
| Engineer       | Support | Story                                              | hazard ground: patches ailments, buries a charge, shields, foams mire and slime             |
| Machinist      | Support | Stage guest                                        | fliers, chargers and Tech: turret on three targets, silencing shock, barricade, tesla coil  |
| Monster Tamer  | Support | Summon (switched off)                              | berserkers, big-Life foes and cultists: howl, venom, shadow hound, tame                     |
| Tactician      | Support | Wanderer                                           | ailments, tempo and crit supporters: swaps places, slows, smoke, reorders foe turns         |
| Technician     | Support | Wanderer                                           | Tech, harpies and infernals: EMP, shock wave, cryo spray, phase beam                        |
| Tinkerer       | Support | Wanderer                                           | kiters, casters and plants: magnet, silencing mine, freeze ray, flame jet                   |
| Wild Child     | Support | Wanderer                                           | fliers and Wet stages: ranged snare, den ward, blinding pollen, storm call                  |
| Hex Sniper     | Ranged  | Summon Circle                                      | fliers, chargers and cultists: ranged shot, pin, hex round, execution                       |
| Hex Stalker    | Ranged  | Summon Circle                                      | fliers, burrowers and undead: retreat shot, suppression, revealing flare, Holy arrow        |
| Hex Warden     | Ranged  | Summon Circle                                      | kiters, cultists and casters: grappling hook, hex shot, pitfalls, snare net                 |
| Assassin       | Striker | Wanderer                                           | casters and charging bosses: swaps foes, silences, lies flat under charges                  |
| Barbarian      | Striker | Default party                                      | Heavy and plated brutes: cracks floors, shatters Unyielding plate, throws an axe            |
| Basher         | Striker | Wanderer                                           | plated lines and chargers: launches a foe, knocks plate off, stamps out casts               |
| Black Ninja    | Striker | Wanderer                                           | crit and berserker stages: smoke blinds, shadow stitch pins, vanishes                       |
| Blue Ninja     | Striker | Wanderer                                           | amphibians and swamps: soaks, drags in, freezes, shocks the Wet line                        |
| Bruiser        | Striker | Wanderer                                           | berserkers and hoppers: blinding skull rattle, bear hug, shakes off ailments                |
| Chroma Ninja   | Striker | Wanderer                                           | element checks: carries Arcane, Fire or Holy for whatever the stage asks                    |
| Druid Brawler  | Striker | Request (greenvalley-02)                           | runners, berserkers, big blows and undead: root break, spore blind, bark ward, Holy fist    |
| Duelist        | Striker | Wanderer                                           | guarded and charging foes: opens a guard, ripostes, disarms, finishes                       |
| Fencer         | Striker | Wanderer                                           | plate and wards: slows, lunges and swaps places, strips wards, Arcane point                 |
| Fighter        | Striker | Wanderer                                           | chargers and berserkers: scares off, staggers casts, cracks plate, blinds                   |
| Green Ninja    | Striker | Summon Circle                                      | poison and hoppers: slows, needles fliers, cures poison, poisons big foes                   |
| Lancer         | Striker | Stage guest; quest q_forge_frost                   | hazard ground and harpies: hit and run, vaults, skewers plate, storm lance                  |
| Martial Artist | Striker | Wanderer                                           | hoppers, crowds and plate: unbalances, sweeps a ring, eye jab, ki strike                    |
| Night Hunter   | Striker | Wanderer                                           | cultists and fleeing foes: festering cut, hamstring, Dark shot, step back                   |
| Odachi         | Striker | Wanderer                                           | plate and cultists: long draw, guard break, moonless cut, bleeding cut                      |
| Panda Keeper   | Striker | Wanderer                                           | infernals and poison: taunting slam, Ice snow and avalanche, clears poison                  |
| Prize Fighter  | Striker | Mercenary                                          | berserkers: calls the brute out, covers up, knocks it out                                   |
| Pugilist       | Striker | Summon Circle                                      | plate, chargers and crowds: flurry, hook through guard, cast counter, uppercut              |
| Raider         | Striker | Mercenary                                          | plants, templars and runners: mugs, torches, strips a boon, bolas                           |
| Red Ninja      | Striker | Summon Circle                                      | ice foes, fliers and chargers: burning star, vault, staggering flash, flame lance           |
| Ripper         | Striker | Stage guest                                        | brutes and cultists: flays plate, festering gut wound, hobbles, Dark payoff                 |
| Ronin          | Striker | Summon Circle; recruit on greenvalley-03           | chargers, hazards and sleep: mends, staggering draw, drifting step, unbroken stance         |
| Sellsword      | Striker | Summon Circle; recruit on desert-03; Merchant talk | backline hunters, brutes and chargers: rush, bodyguard, dirty blade, cast-breaking bolt     |
| Slasher        | Striker | Wanderer                                           | plate, lines and brutes: rending slash, row sweep, open vein, blinding brow cut             |
| Speedster      | Striker | Wanderer                                           | hazards, tempo and harpies: runs the row, blitz, decoy, static dash                         |
| Street Fighter | Striker | Wanderer                                           | berserkers and chargers: blind-side hit, low blow, sucker punch, shakedown                  |
| Striker        | Striker | Wanderer                                           | plate and Wet stages: quick opener, opening combo, Arcane mark, thunder kick                |
| Sword Master   | Striker | Request (bloom-02)                                 | infernals, plate and runners: pinning thrust, guard stance, Ice cut, spirit blade           |
| Thief          | Striker | Summon Circle                                      | templars, hazards and big-Life foes: steals, swipes boons, slips away, venom dart           |
| Vampire        | Striker | Summon Circle                                      | brutes, cultists and hazards: draining bite, dread aura, soul feast, mist form              |
| Yellow Ninja   | Striker | Wanderer                                           | hazards, crit and Wet stages: sprint, teleport, flash bomb, thunder fang                    |

The Merchant sells items for the common threats, so a missing hero never blocks a stage. The counter codes and the
per-stage check are in [ABILITY_ROSTER](../ABILITY_ROSTER.md) sections 1 to 2.3.

## Stats and growth

The stats are STR, VIT, AGI, SPD, INT, WIS and LCK. At level `L`:

1. Start from `BaseStats`.
2. For each level from 2 to `L`, add `Growth`. If that level is in `Milestones`, add its bonus too, once. Every hero
   has milestones at 5, 10, 20 and 40.
3. Round each stat down, once, at the end.
4. LCK ignores the class: `floor(12 + 0.6 x (L - 1))` (`Formulas.LuckAtLevel`).

Life is `floor(12 + 5 x VIT + L)` (`Formulas.MaxHp`). Gear, set bonuses, meals and buffs are added on top.

Worked example, Alchemist at level 5. Base WIS 39, growth 2.7, level 5 milestone 0.15:
`floor(39 + 4 x 2.7 + 0.15)` = 49. VIT is `floor(8 + 4 x 0.45 + 0.15)` = 9, so Life is 12 + 45 + 5 = 62.

### Experience

- The next level costs `50 + 10 x L x L` XP (`Formulas.XpToNext`). The cap is 99. Level 3 needs 150 XP in total,
  level 6 needs 800, level 11 needs 4350.
- A foe is worth `XpReward + 2 x its level + 0.1 x (STR + VIT) + 0.08 x (INT + WIS)`, rounded (`Formulas.XpReward`).
- Each of your heroes who was in the battle gets the battle's full XP. It is not split. Benched heroes get none.
- Catch-up: when the strongest foe is above level 24 (`CatchUpFromFoeLevel`) and the hero is below it, XP is
  multiplied by `1 + 0.5 x levels behind`, at most 4.
- A hero who levels up returns at full Life. A hero who fell and did not level returns at 1 Life.
- A hero who fell also takes a true wound: maximum Life drops 20% per wound, never below 40% (`TrueWoundRules`).
  Rest heals them.

## The four abilities and the loadout

A hero learns its four actives in the order they appear in `Abilities`, at levels **1, 3, 6 and 11**
(`Progression.ActiveUnlockLevels`). No skill points are spent. A hero who joins late knows every active its level has
reached. A newly learned active goes into its `DefaultLoadout` slot if empty, else the first empty slot. With four full
slots it waits off the bar and the level-up screen offers it in exchange for any one of them, or to keep the loadout as
it is. Nothing leaves the bar unasked: the potion may be the entry a player leans on most. Kit actives ignore the ability's stat requirements.

The battle row is five buttons. Buttons 1 to 4 are the loadout (`Progression.MaxBarSlots` = 4). All four are open
from the start. Button 5 is Focus/Guard ([chapter 4](04-battle-actions.md)).

- A slot holds a known ability or a consumable item stack. An item therefore costs an ability slot.
- Each item slot takes one owned stack into battle and is used until the stack is gone.
- The same entry cannot sit in two slots. Assigning it again moves it.
- The default is three actives and an X-Potion, so the 4th active is the first swap a player is offered.

One early lesson teaches one roster active ahead of its level, free (`Training`); the prologue's is the Barbarian's
`sunder`.

Tomes teach an ability to a hero allowed to learn it (`LearnableBy`). Most teach a passive or reactive. No active sits on
two heroes, with one story exception: `bolt` is the Operative's, and the prologue's `tome_bolt` teaches it to the Red
Mage and nobody else, because the Sleeping Stone opens to Lightning and she is with every party that reaches it.

Casting costs, recharge and the limit of 6 casts per hero per battle are in [chapter 4](04-battle-actions.md).

## Equipment

Four slots: **Head, Torso, Gloves, Boots** (`GearSlots.Active`). There is no weapon or jewelry slot.

- Gear is fixed when the battle starts.
- Weight is Light, Medium or Heavy. Heavy needs `ArmorProficiency: Heavy` (the ten Tanks) or the
  `heavy_armor_proficiency` passive.
- An armor set has four pieces, one per slot, with bonuses at 2 and 4 pieces (`armorsets.json`, 20 sets). The same
  piece does not count twice.
- A piece's stats are multiplied by its mastery, then added to the hero's level stats.
- Gloves carry the attack line: their power, strikes and on-hit effects arm the hero's blows.
- The Monk, Martial Artist, Pugilist and Street Fighter fight unarmed. Their Gloves do not supply the attack line.
  They add `2 + 0.5 x AGI` attack power instead (`Formulas.UnarmedPower`).

Durability, repair, forging and enchants are in [chapter 8](08-economy.md).

## Passives and supports

### Innate and learned passives

A class's own Passive and Reactive abilities are innate: always on, using no slot. Passives learned from Tomes and
other rewards use passive slots: 2, plus 1 at level 10 and 1 at level 20 (`PassiveLoadout`). The player picks which
are on.

### Supporting a pincer

An ally who joins a pincer from behind an attacker is a supporter. Reach is counted along a chain of adjacent allies
from the attacker, up to the supporter's `Support.Range`. A prone ally does not join. Order and timing are in
[chapter 3](03-battle-board.md). A supporter gives two things:

1. **Its class passive** (`Passives`, from `passives.json`), lent to the attacker it is chained to. It resolves
   before the blows.
2. **Its class support action** (`Support`): a strike, heal, buff, haste, crit loan, spell, status, throw, cleanse
   or push. Crit, heal, haste, cleanse and non-self buffs resolve before the blows. The rest follow them.

| Passive              | Lends the attacker                                                                |
|----------------------|-----------------------------------------------------------------------------------|
| `grant_extra_attack` | One more strike at 50% damage (at most 2).                                        |
| `cheer`              | +15 accuracy for this pincer (at most +40).                                       |
| `whetstone`          | Clears weapon-fouling statuses and gives Honed.                                   |
| `mark_weakness`      | Marked on the trapped foes.                                                       |
| `crack_armor`        | 1 plate pip knocked off the side the attacker faces.                              |
| `purify`             | Every debuff cleared.                                                             |
| `steady_nerves`      | Steadfast.                                                                        |
| `shield_ally`        | Ward.                                                                             |
| `aura_well`          | 2.5% of max Life.                                                                 |

The `AbilityCurrency` support actions heal the attacker they back: Machinist and Red Mage 3.75% of max Life, Ritualist 5%,
Tinkerer 3%, the Cleric and Red Mage duo 7.5%. They count against the charge cap
([chapter 4](04-battle-actions.md#what-restores-life)).

## Joining the party

The party holds 6 (`Progression.MaxPartySize`). Extra heroes wait in reserve. At least one hero stays in the party.

A new game has the player pick any 3 party heroes (`Summon.IsPartyHero`). Three classes are not offered: the Alchemist
(a caravan keeper), the Monster Tamer while Taming is off, and the Red Mage, whom the prologue frees into every party.
Any three can finish the prologue: if the Barbarian was not picked, the Barbarian joins at the ford camp, since only
`sunder` takes the Collector's plate. Played or skipped, the prologue leaves the same party: the three picked, the
Barbarian and the Red Mage. The default party, used when nothing is picked, is Knight,
Barbarian and Cleric. It starts with 200 gold. The demo's chapters set their own party
(`storylines/cdos-demo.json`).

A hero who joins arrives trained to its level and asks for a female or male look.

| Route         | Who                                                                                                              | How it works                                                                                                                | Arrives at          |
|---------------|------------------------------------------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------|---------------------|
| Story         | Red Mage (prologue), a Mage, Engineer, Sage and one Tank                                                                            | Dialogue beats after `greenvalley-01` (Mage) and at the start of the desert (Support), cave (Tank) and city ruins (Healer). | Roster's average XP |
| Wanderer      | 40 classes, plus unowned default-party heroes                                                                    | 25% per campaign stage, then earn Rapport and win.                                                                          | Battle level        |
| Request       | Druid Brawler, Sword Master                                                                                      | A fixed meeting. Return with the item asked for.                                                                            | Battle level        |
| Stage guest   | Dervish (`desert-02`), Drifter (`swamp-02`), Lancer (`cave-02`), Machinist (`cityruins-01`), Ripper (`bloom-01`) | Fights with you; joins if standing at victory. A fallen guest is offered again.                                             | Battle level        |
| Stage recruit | Ronin (`greenvalley-03`), Sellsword (`desert-03`)                                                                | Meet the conditions and talk. Ronin: heal it and pincer with it. Sellsword: pay 150 gold.                                   | As a guest          |
| Summon Circle | 12 classes                                                                                                       | Pick one and pay 1500 gold, or draw from a banner.                                                                          | Roster's average XP |
| Mercenary     | Courier, Doctor, Myrmidon, Prize Fighter, Raider, Ritualist                                                      | Hire for 3, 5 or 10 battles.                                                                                                | Roster's average XP |
| Other         | Sellsword, Lancer                                                                                                | Merchant talk, 300 gold; quest `q_forge_frost`.                                                                             | Roster's average XP |

**Story picks.** A beat names a hero and, for when that one is owned, a second who fits the same lines (`Else`). If both
are owned, the first free hero of the beat's role joins, by name, skipping Summon Circle, guest and keeper classes. The
Tithe Moors beat brings the Hexer, a Fen-dark witch, since the Red Mage already came at the bridge. The cave beat brings
the Knight, or the Paladin, another hold oath-keeper, when the Knight is owned.

**Wanderers.** No wanderer appears on a stage that still holds an unwon guest or recruit. The pool is the unowned
wanderers whose faction roams the region (`factions.json`), or the whole pool once the locals are owned. The wanderer
appears in the first or second wave and fights beside you. It needs 6 Rapport (`WandererTrustNeeded`): +2 when it
shares a pincer with one of your heroes, +1 each time one of them heals it. Full Rapport plus victory recruits it.
Otherwise it goes back to the pool.

**Requests.** The hero always appears at its entry. The first meeting only asks. The Druid Brawler wants
`mat_heartwood` (from `greenvalley-08`). The Sword Master wants `mat_oni_horn` (from `bloom-09`). Holding the item,
win with full Rapport.

**Summon Circle.** It opens after `lanternroad-02`. A banner pull costs 1 Summon Ticket or 100 Shards; 10 pulls cost
10 or 1000. Banner pools hold Summon Circle, wanderer and default-party classes. A duplicate is an Echo: +1 XP point
(a tenth of the next level, at least 5 XP), up to 5 per hero, then ticket fragments (2 each, 10 make a ticket). No
real-money purchase is switched on (`Features.Monetized` false). Banner detail is in [chapter 8](08-economy.md).

**Mercenaries.** The board opens with Bounties, after `lanternroad-03`, and lists 3 unowned mercenaries.

- Rate per battle: `Rate x (1 - 0.10 x term step) x (1 + haggle) x (1 - loyalty)`, rounded, at least 1. Term step is
  0, 1 or 2 for 3, 5 or 10 battles. The price is the rate times the term. Myrmidon, 5 battles: 54 x 5 = 270 gold.
- Haggle once: -20%, hold, +15%, or they walk until the next battle. Temperament sets the odds.
- With 1 battle left they offer to renew. Loyalty is 10% per renewal, at most 30%.
- When the contract ends the hero leaves, the gear returns to the bag and a benched hero fills the seat.

**Switched off.** Taming is off (`Features.Taming` false): the Monster Tamer is not offered anywhere (party pick,
Summon Circle, banners; its Featured banner leaves the rotation) and monsters do not join. Permadeath is off.

## Trust and cohesion

**Trust** is one hero's bond with the Commander (the player). **Cohesion** is the bond between two heroes. Both run
0 to 100. Tiers 0 to 5 start at 0, 10, 25, 45, 70 and 100 (`BondsConfig.TierFloors`). A bond never drops below the
floor of the highest tier it has reached. Mercenaries and tamed monsters have no bonds. New Game+ keeps them.

| Source          | Trust                                                                        | Cohesion                                                             |
|-----------------|------------------------------------------------------------------------------|----------------------------------------------------------------------|
| Joining         | Default or picked start 0, story 10, wanderer or request 15, hire or guest 5 | none                                                                 |
| Dialogue choice | -10 to +10, once per save                                                    | -10 to +10, once per save                                            |
| Won battle      | +1 to each hero who fought, even if downed                                   | per pair: +1 for a shared pincer, +1 for a helping action, at most 5 |

| Payoff         | Needs                             | Effect                                                     |
|----------------|-----------------------------------|------------------------------------------------------------|
| Edge           | Trust tier                        | +2% crit and +2% evasion per tier.                         |
| Resolve        | Trust 5                           | Once per battle a lethal blow leaves 1 Life.               |
| Bonded pincer  | Cohesion of the two ends          | +3% damage per tier.                                       |
| Long reach     | Cohesion 3                        | +1 support reach to that partner.                          |
| Strong support | Cohesion 4                        | Support effects +10%. For a passive, only accuracy scales. |
| Duo            | Cohesion 5 and a `duos.json` pair | A named action replaces the class support.                 |

The 15 Duos are every pair among the Barbarian, Cleric, Red Mage, Engineer, Knight and Sage. Trust and cohesion
scenes play at Camp ([chapter 9](09-story.md)).

## Names and identity

- A hero has no personal name. The class name is what the player reads (`Name`); the line under it is `Card`.
- The player is the Commander, a separate person who is not on the board. No hero is the fixed lead.
- Each hero draws a female portrait; 48 also have male art. The player chooses when the hero joins and can change it
  on the hero screen. A class with no male art is not asked.
- Portrait files follow `name-variant-00` (`ClassDef.PortraitFile`). The Druid Brawler still draws the `mannequin`
  placeholder.

## How to add a hero

1. Add a `classes.json` row with `Team: "Hero"`, a `Role`, a `Family`, `Acquire`, `BaseStats`, `Growth` and
   `Milestones`. Do not set Luck.
2. Give it exactly 4 Skill or Spell actives in `abilities.json` that no other hero has, in unlock order. Add any
   innate passives after them.
3. Set `DefaultLoadout`: at most 4 entries, each one of its own actives or `item:<id>`.
4. Set `Support` (range at least 1) and up to 2 `Passives`.
5. Add art, `Thumbnail` and `Figure`. Run `python tools/make_thumbs.py`.
6. Wire the route: `factions.json` (wanderer), `mercenaries.json`, `requests.json`, a `stages.json` guest or recruit,
   or a `dialogues.json` `JoinHero`.
7. Add its row to the roster table above and to [ABILITY_ROSTER](../ABILITY_ROSTER.md). Names, descriptions and
   spoken lines are authored through Prose.
8. Run `python tools/ability_roster_check.py` and `python tools/gdd_catalog.py`.

The loader rejects a hero with the wrong number of actives, a shared active, a missing role, family, `Acquire`,
thumbnail or portrait (`ClassValidator`, `FamilyValidator`).
