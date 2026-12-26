---
layer: gdd
status: living
---
# Battle: the board

> Every rule of space: the board, sliding, pincers, chains, forced moves, armor sides, obstacles, pickups.
>
> Part of the [game design document](../GDD.md). Time, Life, abilities and damage are
> [chapter 4](04-battle-actions.md). The code is `Assets/Convergence/Core/Battle` and `Core/Rules`; numbers without
> another source are in `BattleConfig`.

The short version: the party slides one hero. Everything the hero passes through trades places with it. When the hero is
dropped, every pair of allies that has a solid line of foes between them strikes that line.

## The board

- 6 columns by 8 rows (`Cols`, `Rows`). A tile is `(x, y)`, counted from 0; `(0, 0)` is the top left.
- Adjacent means sharing an edge. Distance is Manhattan (steps along rows and columns).
- Every tile's terrain is `Normal`. Terrain has no rule.

### What can occupy a tile

| Thing | Takes the tile | Moved by a slide | Counts in a pincer line |
|---|---|---|---|
| Unit (hero, ally, foe, neutral) | yes | yes, with the exceptions below | foes fill it; allies and neutrals break it |
| Corpse, remains, egg | yes | corpses and eggs yes, remains no | fills it, as a foe |
| Power Amplifier (a movable) | yes | yes | breaks it |
| Block (`StageDef.Blocks`, a landed shard) | yes, nothing enters | no | breaks it |
| Blocking rule tile (hole, barricade, log, anchor post) | yes, nothing enters (a Floating unit hovers over a hole) | no | breaks it unless a unit stands there |
| Trap, ground mark | no | no | ignored |
| Pickup | no unit stays on it | collected or shoved | ignored |

Two rules hold after every action. No two units or movables share a tile. No unit stands on a pickup, and no tile holds
two board items (pickups and movables). Every position write checks this. The last-resort check after each command moves
an offender to a free tile (`EnforceTileInvariant`), and tests make it throw (`StrictTiles`).

### Starting places

- Heroes take, in party order, `(1,6)`, `(4,6)`, `(2,7)`, `(3,7)`, `(0,7)`, `(5,7)`, unless the setup gives a start
  tile. A taken or blocked start becomes a random free tile in rows 4 to 7, then anywhere.
- A foe takes its spawn tile if its whole footprint is free. Otherwise it takes a random free tile in rows 0 to 4, then
  anywhere. With no room at all, an opening spawn is skipped.
- Every random choice uses the battle's seeded generator, so a replay gives the same board.

## Sliding a hero

A slide is a path of single steps. The hero is held, walks the path and is dropped. It is the main action of the game.

### Who can be slid

A living hero or commanded ally whose turn is open. Not a Frozen or sleeping one, and not a tamed or domesticated
monster that acts on its own. A Frightened hero cannot end a slide beside the unit it fears.

### One step

The engine tests each step in this order. The first failure stops the walk there. The steps already taken stand.

1. The tile is next to the hero (or diagonal, see below) and on the board.
2. The hero can stand on it: no block, no blocking rule tile (a Floating hero may cross a hole).
3. The hero is not Rooted.
4. The unit there is not Rooted, and not braced by an anchoring neighbour on its own side.
5. The unit there has no standing armor wall on the side the hero comes from.
6. The unit there is not Heavy. A Floating Heavy unit swaps like any other.
7. The unit there is not large (2x2), a snake body or remains.

Then, in order:

1. The hero moves in.
2. A movable on that tile goes to the tile the hero just left.
3. A unit on that tile goes to the tile the hero just left. A sleeping unit wakes.
4. The displaced unit triggers what is on its new tile. Then the hero triggers what is on its tile.
5. If the hero fell, died or was moved by what it triggered, the walk ends.

Triggering a tile means: a hero collects a pickup, then springs a trap; then the tile's rule hooks run (any unit). A
displaced foe shoves a pickup instead of collecting it.

Passing through a row of units therefore drags them back along the path, one place each. This is how foes are put into
lines and allies are left at the ends.

### Diagonal slip

A step may be diagonal only into a tile with no unit and no movable. It never swaps. The screen takes it when the finger
moves faster than 6 tiles a second within 12 degrees of a true diagonal. Otherwise the finger's path becomes cardinal
steps: the longer axis first, then the other axis once if that step is refused. `DiagonalSlipEnabled` is on; the
`-noDiagonalSlip` command line turns it off. Foes never step diagonally.

### The drop

- A slide that changes nothing is a cancel. It costs no time and no turn. "Nothing" means the same positions, HP, traps,
  pickups and rule tiles, no effect fired, and no pincer on the board at the drop.
- A hero that walks out and back onto its start therefore still acts if a pincer stands.
- A hold that reaches the end of the window is dropped where it is ([time](04-battle-actions.md#the-timeline)). If
  nothing changed, the turn is still spent and no pincer resolves.
- After the walk the engine checks for the end of the battle. If the walk itself cleared the wave, no pincer resolves.
- Otherwise every pincer on the board resolves (below).
- Sliding does no damage by itself. Traps and ground do.

The screen previews the walk on a copy of the battle: who moves where and which pincers form. The preview does not spring
traps or run tile rules. Tapping a tile walks the shortest legal route to it (`MoveReach`; ties go north, east, south,
west).

## Pincers

A **pincer** is two ends on the same row or column with every tile strictly between them held by the other side.

- At least one tile lies between them.
- No gap, no ally and no neutral in the line.
- No prone unit in the line. A prone unit is hidden and breaks it.
- A large foe covering several line tiles counts once.

### Who can be an end

- Every hero, including one that did not move, and a Frozen or sleeping one.
- A commanded or tamed ally.
- A foe tagged `Sentient` or `Pincer`. Beasts, slimes and mindless dead never pincer.
- Never a large (2x2) unit or a prone one.

### When they are checked

| Trigger | Which pincers resolve |
|---|---|
| A hero slide, teleport, vault or place swap | every hero pincer on the board |
| A foe's turn, after it moves | only pincers that have that foe as an end; if there is one, it replaces the foe's normal attack |

A Speedster's afterimage is an extra end on its tile for the rest of the dash's action, while the tile stays empty. Its
owner strikes from there. The afterimage brings no supporters.

### Order

1. All pairs are found.
2. The first is one that has the moved hero as an end, with that hero as the first attacker. If none does, it is the pair
   nearest the drop tile.
3. Next is a pair that shares the previous pair's second end, which becomes its first attacker. Otherwise it is the pair
   nearest the previous second end.

Pairs resolve one at a time in that order. Each is one link of a **chain**. A pair whose foes are all dead by its turn is
skipped and does not count as a link.

### One pincer, step by step

1. **Prep.** Supporter passives, then supporter actions that help the attackers (crit, heal, haste, cleanse, a buff
   on someone else).
2. **Blows.** The first attacker strikes every trapped foe, in order from its end. Then the second attacker does. The
   weapon loses 1 durability per attacker.
3. **Follow-up.** The attackers' on-attack triggers (a double attack), their as-attacker triggers, then the supporters
   that hit the trapped foes, and self buffs.
4. **Pushback.** Each surviving foe that lost HP to a hero pincer is pushed back on the timeline.

Plate shoves wait until the whole chain has finished. A pincer's blows cannot be dodged, except by an `Agile` defender.
Damage, pushback size and the Life an attacker gets back are in [chapter 4](04-battle-actions.md). A boss may ward a
pincer along one axis ([chapter 6](06-enemies.md)).

Switched off: the team bar (`AbilityCurrencyEnabled`). A pincer charges no bar; kills, crits and the like in it pay Life
([chapter 4](04-battle-actions.md#what-restores-life)).

### Worked example

Heroes C at `(2,3)`, D at `(5,2)` and E at `(5,4)`. Hero K at `(5,3)`. Goblins at `(3,3)` and `(4,3)`.

1. K is slid one tile west, to `(4,3)`. The goblin there swaps to `(5,3)`.
2. C and K now hold the goblin at `(3,3)` between them. K moved, so this pair is first: K strikes, then C.
3. D and E hold the swapped goblin at `(5,3)` between them. K did not have to touch this pair. It resolves second, as
   chain link two.

## Chains, supports and combos

### Supporters

A **supporter** is a living, not prone ally linked to an attacker by an unbroken line of adjacent allies. The other
attacker is never a link. The distance along the links (1 is adjacent) must be within the supporter's own
`Support.Range`; 0 means any length. An ally out of range still passes the link on. A supporter bonded to the attacker at
cohesion tier 3 reaches 1 further (`BondedReachTier`, `BondedReachBonus`).

A support belongs to the supporter's class. A bonded duo may replace it with a duo support. The default
(`SupportDef.Default`) is a strike at 50% on each trapped foe. See the [hero catalogue](catalog/heroes.md) for each
class's support and the [passive catalogue](catalog/passives.md) for the passives that lend.

A unit linked to both attackers acts once per pincer.

In the worked example, a hero at `(2,4)` would be adjacent to C and would support the first pincer.

### The chain bonus

- A foe killed by a later link pays more experience: x(1 + 0.25 x links before it) (`ChargeChainBonus`).
- Two or more pincers from one hero move announce a Clutch.
- The combo counter adds points for links, supports and follow-ups and pays nothing.

The point table, Clutch and the bond damage bonus are in
[chapter 4](04-battle-actions.md#clutch-combo-and-other-bonuses).

### Power Amplifier

A movable crystal, cut like the jewel of a ring, that rewards standing in line with it.

- It is pushed by slides, foe steps and knockback like a unit. It is never a target or a pincer end.
- It appears at the start of a party turn when none is on the board, on a tile with no unit, trap or board item.
- When a hero pincer set has an attacker in its row or column, any distance away with no unit or block between (an afterimage's owner is judged from where it stands), one
  charge is spent and every hero blow of the whole chain is boosted.

Chance, charges and the multiplier are in
[chapter 4](04-battle-actions.md#clutch-combo-and-other-bonuses).

## Forced movement

No forced move leaves the board, ends on a unit, or ends in a block. A unit is **immovable** by these effects when it is
large, a snake body, remains or Heavy (`WontBudge`). A Rooted or braced unit is held fast.

| Effect | Rule |
|---|---|
| Swap (slide, foe walk) | The other unit takes the tile just left. |
| Knockback | Straight away from the caster, one tile at a time. Held by a standing wall on the struck side. Stops with a **crash** into a unit: `KnockbackCrashDamage` 8 + half the ability's base damage to the target, and the same to the other unit if it is not on the caster's side or neutral. Stops with a **slam** into a block or edge: `KnockbackSlamDamage` 18 + base damage. An amplifier ahead is pushed on; if it cannot move, the target takes 8. |
| Pull | Toward the caster until adjacent or the next tile is taken. No damage. |
| Place swap | Caster and target trade tiles. Both must be free to move and able to stand on the other's tile. A hero caster's swap with a ranged ability then resolves pincers. |
| Teleport | The landing must be free when it resolves, or it fizzles. A hero then resolves pincers. |
| Vault | Exactly 2 tiles in a straight line, over an adjacent living unit, onto a tile with no unit, movable or trap. A hero then resolves pincers. |
| Magnetize | Plated and `Tech` foes in the area are dragged toward the centre, nearest first, and turn their plates to face it. A held or immovable one still turns. |
| Plate break shove | See armor below. |
| Rule drag (tide, anchor, gravity) | Step by step toward, away or in a direction; a pull moves the nearest unit first. Hitting a unit deals the effect's `CollideDamage` to both. |
| Rush (raging bull) | A line charge carries the bull along its line, knocking heroes to a side tile. It stops at a hero it cannot move aside, a foe or a wall, and bashes a barricade. |
| Fall | See holes under tiles. |

- A knockback, pull, magnet or rule drag does not check for pincers. The line it leaves resolves with the next check.
- A pull, knockback, magnet or rule drag that carries a unit into an open hole drops it in.
- A shoved unit triggers the trap and ground it lands on, and shoves a pickup off.
- A slide, a foe's swap, a rush knocking a hero aside, a rule drag or a fall ends `BreaksOnMove` statuses (Sleep).
  Knockback, pull, magnet and plate shoves do not end them by moving.

### Holding still

| Status or state | Can it walk | Can it be moved |
|---|---|---|
| Rooted | no | no |
| Braced (adjacent to an ally with a `Braces` status) | yes | not by the other side |
| Heavy (class or status) | yes | no |
| Floating | yes | yes; it is never Heavy or Rooted while floating |
| Frozen, Asleep | no | yes |

Statuses and their durations are in the [status catalogue](catalog/statuses.md).

## Armor: walls, sides and pips

Some foes carry **plate walls** (`ClassDef.Plates`). Each wall sits on one side of the unit (`Front`, `Left`, `Right`,
`Back`) relative to its facing, and has a number of **pips**. Pips do not scale with level or difficulty. A wall at 0
pips is gone.

### Which side is struck

Take the line from the target's centre to the attacker's centre. The longer axis names the side. On an exact diagonal
the axis the target faces along wins. An afterimage strikes from the afterimage's tile.

### A hit on a wall

A blow from the other side that hits a standing wall, whether weapon, skill or spell:

1. It knocks off one pip per strike of the weapon or hit of the ability. A miss or dodge knocks none. An extra lent
   strike knocks one.
2. If the wall stands afterwards, or broke with no strikes to spare, the blow deals **no damage**.
3. If it broke with strikes to spare, the damage is scaled by spare / total strikes (at least 1).
4. An **unyielding** wall loses nothing to ordinary hits and takes the whole blow (a clang).

A blow on an open side lands in full. This is why the party comes from the flank.

Example: a soldier has a 3-pip front wall. A 1-strike weapon needs three blows from the front to break it, all for no
damage. A 4-strike weapon breaks it in one blow, deals a quarter of its damage and shoves the soldier.

### Other ways through

| Source | Effect on the struck side's wall |
|---|---|
| Sunder (ability `SunderPips`, or the crack-armor passive, at most 3 pips) | Removes pips before the hit. Cannot mark unyielding walls. |
| Shatter (`ShattersPlate`) | Removes the whole wall, unyielding or not, before the hit. |
| A status with `PlateChip` | Removes that many pips from the wall facing whoever applied it. |

### The shove on a break

A wall broken by Sunder, by Shatter or by a strike with strikes to spare shoves its owner one tile away from the broken
side, after the attack or chain ends. Into an empty tile it steps. Onto a unit it swaps with it, unless that unit cannot
be moved or a wall blocks the way. A large, snake, Heavy or held foe does not move.

### Walls and movement

A standing wall refuses a swap from its side: a hero slide, a foe's maneuver and a knockback all stop at it.

### Turning

A plated foe turns at the end of its own turn (and when it appears) to put the most threat on its standing walls. Each
living, not prone hero-side unit threatens 4 when touching it, otherwise 6 / (1 + distance); the unit the foe is
targeting adds 3 (`WallThreatTouching`, `WallThreatNear`, `WallThreatTarget`). Ties keep the current facing, then prefer
the front toward the target. So a taunt swings the shield, and a pincer from two sides always finds an open one unless
both are walled.

Which foes carry which walls is in the [enemy catalogue](catalog/enemies.md).

## Large, snake, flying and agile units

### Large (2x2)

- Only foes. The position is the top left tile.
- Cannot be slid, knocked back, pulled, swapped or dragged, and does not fall into holes.
- Never a pincer end. To be pincered, the whole line between two heroes is filled; the big body counts once.
- One timeline icon.
- On its turn it steps one tile at a time. Heroes and movables in the tiles it enters go to the tile it vacated on the
  same row or column. A foe or neutral in the way, or a held hero, stops the step.

### Snakes

- A head plus segments (`SnakeSegments`). Segments are placed tile by tile behind the head, trying up, left, right,
  down. Each has half the head's HP and no turn of its own.
- The body follows the head: each segment moves into the tile the one ahead left.
- No member can be slid or shoved. Each is a separate foe in a pincer line.
- Every member with a living segment behind it takes 25% damage (`ArmoredDamageShare`). The tail is the soft end. When
  it dies, the next one forward becomes the tail.

### Flying and Floating

The `Flying` tag changes only how a unit is drawn. The rule is the **Floating** status:

- Passes over floor traps (it still collects pickups) and ground marks. Tall, lit or smoke tiles still reach it.
- Hovers over holes and can cross them. It falls if the status ends over one.
- Is never Heavy or Rooted.

### Agile

A foe tagged `Agile` can dodge pincer and support blows with its Evasion (`AgilePincerEvasionFactor` 1.0). Nobody
else can dodge them.

## Tiles, traps, blocks and region rules

The [tiles and traps catalogue](catalog/tiles-and-traps.md) lists every rule, tile state, trap and pickup with its
numbers and the stages that use it. This section gives how they work.

### Blocks

Stone tiles from the stage (`StageDef.Blocks`). Nothing walks, spawns, lands or is pushed onto one. A block stops a
ranged attack's line of sight and a line charge, and breaks a pincer line.

### Traps

A floor object, visible to everyone, that bites heroes only.

- Placed by a foe with a `Trap`: on its turn, if no hero is adjacent, with the trap's `LayChance` it lays one on a free
  adjacent tile and does nothing else.
- Or left behind by a foe with a `Trail`, on the tile it steps off. Each owner keeps at most 3; the oldest goes.
- A hero that walks, is displaced or lands on one springs it: the trap is removed, deals its damage, then applies its
  status. A Floating hero passes over.

### Region rules

A campaign theme or a stage names rules (`Rules`). An ability or a death can also bring one into play. A rule has three
parts.

| Part | What it does |
|---|---|
| Tile state | A mark on a tile. It may block, be a hazard, burn out after `LifeSeconds`, hide after `VisibleSeconds`, change after `Threshold` steps of wear, or be squished by stepping on it. |
| Event | A timed effect on the timeline, shown with its tiles before it lands. |
| Hook | Effects run at a moment: battle start, wave spawn, turn start, turn end, entering a tile, death, being hit. |

- A hook may require a team, a tile state under the unit, a wave, every Nth time or a chance.
- A class may be immune to a rule, a state, an event or an ability (`RuleImmune`).
- An owned mark (a hero's firewall) may work only on the owner's foes. The Smoke Cloud and Oil Slick do; the Firewall
  burns both sides.
- A blocking state is never painted over a unit or board item, except a hole.
- An element painted onto a mark may change or clear it ([elements](04-battle-actions.md#elements)).
- A hidden mark is invisible to the other side until something reveals it or sets it off.

### The families of ground

| Family | What the player learns |
|---|---|
| Fire and firewall | Damage and Burning on entry and at turn end. |
| Ice, oil, slime trail | Slowed on entry. Ice may also freeze. |
| Cracking floor | Entering, ending a turn or being hit wears a tile; on the third it crumbles, then caves into a hole. |
| Mines | Stepping on one arms it; it blows 1.5 s later over the area around it. |
| Time bomb, shardfall, tide, anchor heave | A shown area, then the effect when its icon arrives. |
| Barricades | Block. Ending a turn next to one wears it (heroes wear a hold's, foes wear the Machinist's); it breaks on the third. |
| Burrow ambush, choir runes, slime globs | Monster marks: step on them to force out or squish, or they act. |
| Darkness, holy light, smoke | Change what is seen and hit. |

Three singers of one side standing on their own runes complete a circle: with fewer than 5 units on their side it
summons, otherwise it empowers. The runes are spent.

### Holes

A hole blocks. A unit falls when the floor opens under it, when it is forced into one, when its Floating ends over one,
or when a Heavy unit enters a cracked tile.

1. It lands on the nearest open tile, preferring one with no danger.
2. With no open tile, it fills the hole and trades places with the nearest movable unit.
3. It takes 15% of its max HP (`FallDamage`).
4. It triggers the tile it lands on.

Large units, snakes, remains, corpses, eggs and Floating units do not fall.

## Pickups and shards

### Pickups

- A fallen foe may drop one, the first time it dies (not remains or snake segments). Chance 20% + 0.4% per point of the killer's Luck, at most 40%
  (`PickupDropChance`, `PickupDropChancePerLuck`, `PickupMaxChance`). At most 3 lie on the board (`MaxPickups`).
- It lands on the death tile, or a free adjacent one.
- The kind is drawn by `Weight` from `pickups.json`: Heart Tonic 4, Quicksilver 2, Might Rune 2. The Essence Mote is in
  the file but is never drawn, because it only feeds the switched-off team bar.
- A hero that walks, is displaced, teleports or falls onto it takes it at once.
- Any other unit that enters shoves it to the tile it left, else the nearest free one. With no room it vanishes.
- It vanishes at the fourth party turn change after it drops (`PickupLifetimeActions`).

| Pickup | Effect on the collector |
|---|---|
| Heart Tonic | heals 25% of max HP |
| Quicksilver | haste 0.3, which for a hero is 2 points of party tempo for 2 turns |
| Might Rune | Empowered: x1.3 damage dealt, 3 turns counting the one it was taken in |

### Somnolith shards

A shard falls, stays as a stone for a while, and empowers heroes lined up with it. Shards fall in campaign battles, not
in the Crucible or drills.

1. **Drop.** At the start of a party turn, with fewer than 2 shards out (`ShardMaxOnBoard`), chance 0.8% in region 1 plus
   0.4% per region, up to region 8 (`ShardChanceBase`, `ShardChancePerRegion`). The target is a plain free tile in rows 2
   to 5. It is shown one turn ahead.
2. **Magic.** 10% in region 1 plus 5% per region, at most 40%. A magic shard has 3 charges, a common one 1.
3. **Landing.** At the next party turn. A unit there loses 60% of max HP (15% if large) and is shoved to the nearest
   tile it fits. A corpse, remains or egg is destroyed. If the tile cannot be cleared, the shard is lost.
4. **Standing.** It is a block. It lasts 3 party turns (`ShardLifetime`).
5. **Combo.** A hero pincer end on the shard's row or column, with only open floor between, is empowered: its blows +50%
   (magic +75%) and its supporters' strength x1.5 (magic x1.75). Each pincer spends one charge per shard. At 0 charges
   the shard shatters.

## Victory, defeat and waves

### The check

It runs after a walk, after pincers and after every action and foe turn, in this order.

1. **Defeat** if no hero or commanded ally is standing. A hero hidden in smoke still counts. A tamed or domesticated
   monster alone does not. If both sides fall together, it is defeat.
2. **Withdraw** if the stage asks for it (`Withdraw`): after a number of turns or of clangs on plate. It is a scripted
   loss. Only `prologue-bridge-a` uses it (3 clangs or 4 turns).
3. **Wave clear** if no foe is left. Burrowed foes, remains and eggs still count. Corpses and neutrals do not. A queued
   reinforcement lands at once instead of leaving the board empty.
4. After the last wave, **Victory**.

There is no other objective: no escort, no survival timer, no capture.

### Between waves

The next wave spawns at once into the same battle. Heroes keep their tiles, HP, statuses and recharge. Pickups, traps,
ground marks, the amplifier and shards stay. A new wave opens a fresh turn, and the party acts first. Some rules repaint
their tiles on a wave spawn. A battle has 1 to 5 waves; see the [stage catalogue](catalog/stages.md).

Guests and recruitable strangers may arrive with a wave ([chapter 5](05-heroes.md)).

### Reinforcements

A spawn with `DelayTicks` arrives that long after its wave starts. With no room it waits and tries again every tick. It
is dropped only if no other foe is left to make room.

### Dead things

| Left behind | Rule |
|---|---|
| Nothing | A fallen hero leaves the board. A revive item puts it on the free tile nearest the user. |
| Corpse | A body in the way. No turn. Rots at the sixth party turn change (`CorpseDecayActions`). |
| Remains (bones, gravestone) | 25% of the foe's max HP (`RemainsHpFraction`). Rises on its third turn (`RemainsTurnsToRise`) unless destroyed. |

A foe pays experience, drops and pickups only the first time it dies.

### Leaving

- **Retreat** (pause menu) ends the battle and keeps part of the takings
  ([chapter 4](04-battle-actions.md#battle-modes-and-assists)).
- An **escape item** ends the battle as `Escaped`: wounds stay and nothing is paid ([items](catalog/items.md)).
