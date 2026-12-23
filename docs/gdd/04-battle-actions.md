# Battle: time, Life and abilities

> Every rule of time and resource: the timeline, Life, recharge, casting, damage, elements, statuses, Focus.
>
> Part of the [game design document](../GDD.md).

Code: `Assets/Convergence/Core/Battle` (`BattleConfig.cs`, `BattleRunner*.cs`, `BattleEngine.cs`, `TurnRules.cs`,
`LifeRules.cs`) and `Core/Rules/Formulas.cs`. Unless a constant is named otherwise, it is in `BattleConfig`. Space
(sliding, pincers, chains, supports, walls, tiles, pickups, shards, waves) is [chapter 3](03-battle-board.md).

A turn in one paragraph: the party has until the next foe reaches the left of the timeline. One hero takes one action
(a slide, a slot, Talk, or FOCUS). Then the clock runs to that foe's turn, resolving casts and events on the way, and
the party gets control again.

## The timeline

### The clock

- Battle time is whole ticks, 10 a second (`TicksPerSecond`). One clock drives turns, casts, rule events, timed statuses
  and recharge.
- The clock runs only when an action spends time or the party's turn ends. It does not run while the player looks, aims,
  reads, opens a menu or pauses. Looking is free, and nothing can be farmed by waiting.
- While a hero is held, the drawn timeline plays forward in real time. The drop sends the seconds held, and the engine
  spends them.

### The party turn

The game plays one turn mode, `TurnMode.AnyHeroEveryTurn` (`TurnModes.Default`): **one hero takes one action per party
turn**. Any able hero may take it, including the hero who took the last one. An able hero is alive, commanded and not
Immobile (Frozen, Asleep).

- The **window** is the time until the next foe icon reaches the left edge. If no foe icon can arrive, the hold has no
  limit.
- A wave opens with a window of at least `OpeningWindowSeconds` (3 s), so the party always acts first.
- An action spends time from the window:

| Action | Time spent | Smallest window it needs |
|---|---|---|
| Slide | the share of the window it was held, at least one pickup and one tile | 0.85 s (`DragPickupSeconds` 0.5 + `DragSecondsPerTile` 0.35) |
| Slot (skill, spell, item) or Talk | 1 s (`HeroActionSeconds`) | 1 s |
| FOCUS | the rest of the window | none |

- A slide held until the window ends is dropped where the hero stands.
- After the action the party turn ends. The clock runs to the next foe's turn. Unused time is lost.
- A cleared wave also ends the party turn and opens a fresh window.
- If the window is too short for any action, only FOCUS is possible. This forced Focus **rallies** the party: every foe
  icon runs one tempo step slower (`TempoStep` 1.25), stacking to `RallyMaxStacks` (5). The next hero action clears it.

A **party turn** is the unit that "turns" count in: Turns statuses on heroes, Protection, party tempo, pickups, corpses,
hero `TurnStart`/`TurnEnd` triggers and gear regeneration all tick once per party turn.

### Foe icons

A turn icon fills from 0 to `BarLength` (2000) at `BaseIpPerTick` (20) a tick, so a full load is 10 s. Speed does not
change the rate. It changes where the icon re-enters:

```
entry seconds = EntryBaseSeconds x (reference speed / Speed) ^ EntrySpeedExponent
              = 4 x (ref / Speed) ^ 0.6, kept between 2 and 6 s
ref           = 11 + 0.75 x (level - 1)
```

After it acts, a foe waits off the bar for `RecoverBaseSeconds` (1 s), plus its action's `RecoverSeconds` (at most 3 s),
plus or minus 0.25 s of seeded jitter. The difficulty row may hold it longer so its turn lands at least `MinGapSeconds`
from every other foe's (at most `MaxSpreadSeconds` extra). Then it re-enters at its entry seconds. The rate is scaled by
its statuses, the party's tempo and the difficulty's `EnemySpeed`.

The bar draws `BarSeconds` (6 s): the left edge is "acting now".

Arrivals on the same tick resolve casts first, then region hazards, then turns, then by icon id.

### Moving icons

| Effect | Rule |
|---|---|
| Pushback | The target acts later, at most `PushbackMaxSeconds` (2 s) per push, one push per target per action. A foe holding a cast has the cast slip instead. A plain hit never pushes. A raging foe is immune. |
| Pincer pushback | Every foe a hero pincer damages is pushed `PincerPushbackSeconds` (1.5 s). A Pushback supporter adds to that one push. |
| Hero haste | Heroes have no icons, so haste becomes party tempo: `max(1, round(amount / HastenUPerTempo))` points for `DefaultTempoTurns` (2) party turns. A support that gives haste in seconds uses `seconds / BarSeconds` as the amount. |
| Tempo | Foe rate is multiplied by `TempoStep ^ -net`, kept between `TempoMinMultiplier` 0.5 and `TempoMaxMultiplier` 2. Slowed on a hero is -1. |
| Foe haste | The foe's recovery is eaten first, then its icon moves up. |
| Countermarch | A foe and the furthest-off foe trade their times to act. |

## The battle row

The row under the board has five buttons: the hero's **four loadout slots**, then **FOCUS**.

- Each slot holds a skill, a spell or one item stack (`Progression.MaxBarSlots` 4). All four are open from the start.
- A hero learns its four class actives at levels 1, 3, 6 and 11 (`Progression.ActiveUnlockLevels`). See
  [chapter 5](05-heroes.md) and the [ability catalogue](catalog/abilities.md).
- An ability granted by worn gear gets its own extra slot while the piece is intact.
- The loadout and gear are fixed when the battle starts.

A slot that cannot be used is greyed and says why. The checks, in order (`BattleEngine.GetSlotStatus`): hero down;
empty or locked; granting gear broken; hero Immobile; turn already taken; window under 1 s; then for an item, no uses
left; for an ability, cast limit spent, still recharging, no legal target, Silenced, Life too low (spells),
four hero casts already in flight.

## Life, the one resource

Life (`Hp` in code) is health and mana. There is no team mana bar (`AbilityCurrencyEnabled` = false).

```
max Life = floor(12 + Vitality x 5 + level)
```

A hero at 0 Life is down. A skill that revives, or a Revival Charm, brings it back.

### What spends Life

Damage, and casting. A spell costs `LifeCost` of the caster's max Life:

```
share = the row's LifeCost, else SpellLifeBase 0.10 + SpellLifePerTier 0.05 x P
cost  = max(1, ceil(max Life x share))
```

`P` is the ability's power tier, 1 to 3 (its `AbilityCurrencyCost`; 0 reads as 1). So P1, P2 and P3 cost 15%, 20% and
25%. The cost must be **less than** current Life, so a spell never downs its caster. It is paid when the cast starts and
is never refunded.

A skill may also carry a `LifeCost` as a price on a heal (`herald_lifegift`, 12%). That one is paid after the heal and
stops at 1 Life.

### What restores Life

| Source | Amount | Limit |
|---|---|---|
| A pincer blow that does damage | `LifeOnStrike` 2% of the attacker's max Life, at least 1 | once per attacker per action; never from skills, spells or items |
| Being hit and surviving | `floor(LifeOnHitTaken 0.10 x Life lost)` | only blows with an attacker, not burns or blasts |
| FOCUS | `FocusLifeShare` 5% of max Life, to each living hero | never raises Life above `FocusLifeCeiling` 50% |
| Passive "charge" effects of N points | N / `PassiveChargeLifeDivisor` (400) of max Life: 10 points = 2.5% | the trigger's own event |
| Battle charges: kill 15, crit 10, foe cast staggered 10, Clutch 20, Power Amplifier 30, Shard Combo 50 (a supporter in it 15, a magic shard x2), a charging support | N / 400 of max Life, to the hero who earned it; a support's goes to the attacker it backs | `LifeChargeCap` 30 points, 7.5% of max Life, per hero per action |
| Battle-start gear (robes, 4-piece sets) | 10% of the wearer's max Life per 100 points | once, as the battle starts |
| Heal skills, heal spells, drains | the ability's numbers | recharge, casts per battle |
| Items | the item's `BaseHealing`, or a share of max Life (`HealMaxLifeShare`) | uses left |
| Heart Tonic pickup | 25% of max Life | the pickup |
| Regen gear and statuses | fixed Life | per party turn, or per second |

**A spell moves Life and never makes it.** All the Life returned to the caster's side while the spell resolves is capped
at what it cost (`SpellRestoreShare` 1.0). Healing magic passes the caster's Life to an ally. Later ticks of a Regen
status are outside the cap. A charge earned while a spell resolves (its crit, its kill) is inside it.

**A good action is a breath, not a refill.** The charge cap is per hero and per action, so a chain of kills, crits and
Combos gives a hero at most 7.5% (plus the 2% of the blow), and only a hero who is hurt. A pincer's own charge, a skill's
strike and idle time pay nothing: only finite or earned moments do.

Foes follow the same rules: they recharge, pay Life to cast and regain it the same ways. A foe's siphon draws
`SiphonLifeShare` 10% of a hero's max Life per orb into itself and never takes the last point.

Example. A level 1 Red Mage with no gear has Vitality 8, so 53 max Life. Fireball is P3 with `LifeCost` 0.25 and costs
`ceil(13.25)` = 14. It can be cast at 15 Life or more. A pincer blow gives back 1. FOCUS gives 3, up to 26.

## Skills

A skill resolves at once. It costs no Life. It recharges over battle time:

```
recharge = the row's RechargeSeconds,
           else SkillRechargeBase 45 + SkillRechargePerTier 30 x P, rounded to 5 s
```

So 75 s, 105 s and 135 s. Spells recharge too, with their own numbers (below).

- Every slotted skill and spell starts `SkillStartCharge` 50% charged.
- It holds one charge. A use empties it.
- Charge grows on every clock tick while the unit is alive, also while Frozen or Asleep. A downed unit's charge holds.
- **Cast ceiling:** a hero may use `HeroCastsPerBattle` (6) skills and spells per battle, counted together. Items and an
  Echo's copy do not count. Foes have no ceiling. The ceiling does not apply to the last living hero, who cannot pincer
  and must still be able to end the battle.
- Silence stops a skill being used, as it stops a spell. It keeps recharging.

With a recharge of R seconds, a battle of T seconds allows `floor((T + R/2) / R)` uses: a 75 s skill is usable twice in
180 s and three times in 240 s. This keeps abilities to a few uses in a hard fight; sliding is most of the game.

A skill's damage and healing follow the ability formulas below. Its stat is the row's `PowerStat`.

## Spells and casting

A spell needs all of: a full recharge, Life above its cost, a cast left under the ceiling, and no Silence.

```
recharge = the row's RechargeSeconds,
           else SpellRechargeBase 60 + SpellRechargePerTier 30 x P, rounded to 5 s   (90, 120, 150 s)
```

A use empties the charge and pays the Life together.

### Cast time

A spell with `CastTime` 0 resolves at once. Otherwise it goes on the timeline as its own icon:

```
cast seconds = max(base x 0.25, base x 50 / (50 + (Wisdom + Intelligence) x 0.5))
```

- The cast is the hero's action. It lands when the clock reaches it.
- At most `MaxHeroCastsInFlight` (4) hero casts may be waiting.
- A spell aimed at a unit follows that unit. If the unit has fallen, it lands on the chosen tile.
- It is cancelled if the caster falls.

### Hits on a caster

A damaging blow never cancels a cast. It delays it. For each blow, in order:

1. A hero caster may force the cast through: chance `Luck x ClutchChancePerLuck` (0.5% a point), at most 20%. The spell
   resolves at once (a Clutch).
2. The caster may shrug it off: chance `Wisdom x WisdomResistPerPoint` (1.5% a point), at most `MaxResistChance` 60%.
3. Otherwise the cast slips by
   `BaseInterruptDelaySeconds 0.6 x (1 + attacker Strength / 20) / (1 + caster Wisdom / 15)` seconds.

### Foe charges

A foe's spell is a telegraphed charge: its `CastTime`, or `DefaultChargeCastSeconds` (2.5 s), shown on the timeline with
its target or line. Cast stats do not shorten it. A Silenced or Immobile foe cannot start one. Which foe charges what is
[chapter 6](06-enemies.md).

### Echo

An Echo repeats the last skill or spell a unit used, from the echoer's tile. The echoer pays a copied spell's Life. With
nothing to repeat, or too little Life, nothing is copied.

## Items in battle

- A consumable in a slot is one **stack**. A stack has `ItemDef.Uses` uses: 3 by default, 1 for the Revival Charm and
  Smoke Bomb. Stack rules in the bag and shops are [chapter 8](08-economy.md).
- Using one takes the hero's action and one use. It has no recharge, costs no Life and ignores Silence.
- Spent uses stay spent after a win, loss or retreat. An empty stack is gone. Stacks never refill.
- Two slots may hold two stacks of the same item.
- An item's damage and healing are its own numbers. No caster stat scales them.
- A revive needs a fallen hero and a free tile. The Smoke Bomb ends the battle as an escape. A Tent cannot be used in
  battle.
- Second Wind heals its user 50% of max Life. Rally Draught heals every ally 20%, Greater Rally Draught 40%. They scale
  with the hero, where a potion heals a fixed amount on one ally.

Full list: [item catalogue](catalog/items.md).

## Focus and Guard

FOCUS is the fifth button (the code calls it Guard, `ForfeitTurnForAbilityCurrencyCommand`). It gives up the party's
turn, so all of the party is paid:

1. Every living hero gains **Protection** (damage taken x0.85 until the next party turn).
2. Every living hero draws `FocusLifeShare` of max Life, up to the `FocusLifeCeiling`.
3. The clock runs to the next foe's turn.

It is always allowed, and it is the only move in a window too short for anything else.

### Commander's orders

Orders are free: no time, no Life, no hero's turn. The party has `OrderChargesPerWave` (1) charge each wave and it does
not carry over. Drill stages offer orders only in the lesson that teaches them.

| Order | Effect |
|---|---|
| Rally | 1 tempo step against every foe for 2 party turns |
| Hold | every hero gains Protection for 1 party turn |
| Press (`order:focus`) | pincer blows on one marked foe deal +25% for 2 party turns, or until it falls |
| Regroup | two heroes swap places; refused, at no cost, if one cannot move |

### Talk

A hero beside a recruitable unit may Talk to it as its action, if the unit's conditions are met.

## Damage and healing formulas

### Weapon blows

Pincer blows, supporter strikes, melee swings, shots and counters. The attack power of a hero is its Gloves'
`BaseDamage` x mastery. An unarmed class instead adds `2 + 0.5 x Agility`, and its Gloves are armor only.

```
off = Strength + weapon power                  def = defender Vitality
raw = max(1, off - max(0, def - 0.25 x off) x 0.35, off x 0.20)
dmg = floor(raw x Physical resistance x variance x crit x 1.07^(attacker level - defender level)
            x multipliers x (1 + Honed)), at least 1
dmg = floor(dmg x damage-taken multiplier), at least 1     (0 if immune)
```

- Variance is a roll in 0.9 to 1.1, tilted by Luck between x0.99 and x1.01 and kept in that range.
- A crit is x1.6.
- Multipliers: the blow's own (bond, shard, order Press, supporter fraction), outgoing statuses and passives. Foes also
  get `EnemyStrikeMultiplier` 1.2 and the party-size scale `1 + 0.3 x (party size - 3)`.

Example. A level 1 Knight (Strength 8) with Common gloves (`BaseDamage` 4) hits a level 1 foe with Vitality 12.
`off` = 12, the defence left after penetration is 9, `raw` = 12 - 3.15 = 8.85. At variance 1.0 the blow deals 8, a
crit 14.

### Hit, crit and dodge

One roll from 0 to 100 decides all three.

- Hit chance: `80 + 0.5 x Speed + 0.2 x Luck`, kept in 5 to 95, plus 3 per level of advantage, kept again. Blinded
  halves it. A Cheer! loan adds its points after that.
- Crit chance: `8 + 0.4 x Luck`, at most 50, plus 2 per Trust tier and any lent crit (lent total at most 75). Blinded
  halves it too. The roll must already hit.
- Evasion: `0.2 x Agility + 0.1 x Luck` (at most 25), plus statuses, gear and Trust, at most 40. It turns the top of
  the hit band into a dodge. It never takes the hit chance below 5.
- **Pincer, supporter and extra blows cannot be dodged**, except by a foe tagged Agile.
- Base Luck is `floor(12 + 0.6 x (level - 1))` for every class, plus gear.

### Skills, spells and items

These never miss and ignore Vitality and Wisdom.

```
dmg = round(BaseDamage x resistance x 1.5 if Lightning on a Wet target x damage-taken multiplier), at least 1
    x caster power x outgoing statuses          (not for items)
    x tag bonus x status payoff bonus
crit: caster crit chance x SpellCritFraction 0.5 (x0.5 if Blinded), then x SpellCritMultiplier 1.6
caster power = 1 + (stat - 12) x CasterPowerPerPoint 0.035, kept in 0.7 to 1.6
```

Caster power applies to heroes. The stat is the row's `PowerStat`, else Strength for Physical and Intelligence for
other types.

Example. Fireball (`BaseDamage` 18, Fire, Intelligence) from a Red Mage with Intelligence 37: power is capped at 1.6.
On a foe with Fire x1.5 it deals `round(18 x 1.5)` = 27, then `round(27 x 1.6)` = 43.

A foe's single-target or line charge is different: it rolls a hit (and can be dodged), deals
`Intelligence` against `Wisdom` through the weapon-blow mitigation, and adds the ability's `BaseDamage`.

### Healing

A heal is `BaseHeal x (1 + (Intelligence - 12) x 0.035)`, kept in x0.7 to x1.6, at least 1. Items heal their flat
value. A share heal gives that share of the target's max Life. Life never passes the maximum.

### Order of a blow

A plated side takes the blow first ([chapter 3](03-battle-board.md)). Then, on the body:

1. A guardian within `GuardReach` (2) tiles takes a foe's blow for a Guarded ally.
2. A Power Amplifier chain multiplies hero damage on foes by 1.5.
3. An armored snake member takes `ArmoredDamageShare` 0.25.
4. Reduction passives.
5. The difficulty's `EnemyDamage`, for a foe hitting a hero.
6. An adjacent hero's ward from Gloves.
7. A lethal blow may be taken by a decoy (Substitution).
8. Sleep breaks.
9. Resolve: a hero at Trust tier 5 survives its first lethal blow at 1 Life.
10. Life is lost. Damage, attacked and low-Life triggers fire. Armor wears one point per foe hit.
11. At 0 the unit falls. Otherwise it regains hit-taken Life and any cast it holds is delayed.

## Elements

The types are Physical, Fire, Ice, Lightning, Poison, Holy, Dark and Arcane. A unit's multiplier for a type is its
class `Resistances` times its gear's. Above 1 reads **Weak**, below 1 **Resist**, 0 **Immune**. A unit with no entry
takes x1. No foe is immune to Physical and to every other element but one, so brute force is always possible.

| Interaction | Rule |
|---|---|
| Fire damage on a Frozen or Wet target | thaws Frozen and removes Wet ("steam"); the target ends with neither |
| Lightning damage on a Wet target | x1.5 (`LightningWhenWetMultiplier`) |
| A Lightning ability that damages | 30% chance to apply Blinded (`LightningBlindChance`) |
| Sleep on a Warm target | lasts 1.5 times as long, rounded up (`SleepWhenWarmMultiplier`) |
| Burning and Frozen | each removes the other |

An element applies another status only when the ability carries `ApplyBuff`. What each element does to traps and tiles
is in `elements.json` and [chapter 3](03-battle-board.md). Its `Counters` list checks content; it is not a damage
multiplier.

## Statuses

Records: [status catalogue](catalog/statuses.md) (`buffs.json`). "T" counts party turns on heroes and the bearer's own
turns on foes. "s" is seconds of battle time. Re-applying refreshes the timer unless the status stacks.

| Status | Lasts | Effect |
|---|---|---|
| Protection | 1 T | damage taken x0.85 |
| Ward | 2 T | damage taken x0.7; takes one true wound in the bearer's place, then breaks |
| Grounded | 1 T | a flier only: moves 1 tile, dodges no pincer |
| Burning | 5 s | 4 a second, stacks to 3; leaves Warm |
| Poisoned | 6 s | 3 a second |
| Frozen | 1 T | cannot act, icon stops; leaves Wet |
| Wet | 6 s | Lightning bonus |
| Warm | 3 s | longer Sleep |
| Asleep | 3 T | cannot act; ends on damage or being moved |
| Slowed | 2 T | icon rate x0.5 (foe) or -1 party tempo (hero) |
| Silenced | 2 T | no skills or spells; a foe lends no support |
| Blinded | 2 T | hit and crit x0.5 |
| Shredded | 3 T | +10% physical taken per stack, to 3; chips one armor pip |
| Marked | 2 T | damage taken x1.15; removes Protection and Ward |
| Linked | 2 T | 50% of a blow echoes to the partner (`LinkEchoFraction`) |
| Regen | 6 s | heals 4 a second |
| Taunting | 2 T | draws foes; damage taken x0.75 |
| Empowered | 3 T | damage dealt x1.3 |
| Honed | 2 T | physical damage dealt +15% |
| Corroded | until cured, stacks to 4 | physical damage dealt -12% a stack. After one turn's grace, one stack worse at the end of each of the bearer's own turns. Cleansed by a Whetstone supporter, any cleanse or a Pocket Whetstone; ends with the battle. Gear is never harmed. |
| Flame Cloak | until snuffed (foe) | whoever lands a blow on it from beside it loses 6% of their Life (never the last point) and gains Burning, once per action. Strikers with reach are safe. An Ice hit, Wet, Frozen, smoke, or standing in smoke, floodwater or ice puts it out for the battle and leaves it Wet. |
| Blurred | 2 T | Evasion +15 |
| Guarded | 2 T | a guardian takes the next blow |
| Rooted | 2 T | cannot be walked or moved; may still act |
| Frightened | 2 T | a foe spends its turn fleeing; bosses and heavy units immune |
| Raging | 3 T | damage x1.3, cannot be pushed |
| Floating | 2 T | ignores ground tiles; not heavy |
| Anchored | until next action | rooted, heavy, braced |
| Prone | until next action | hidden from charges |
| Steadfast | 2 T | braced; immune to Frightened and Asleep |

Damage over time ignores resistances and gives no Life back. A foe's Turns status gained during its own turn lasts one
turn longer, so it is not lost at once.

## Passives and reactives

A **Passive** is always on or fires on the owner's own events. A **Reactive** fires when something happens to the owner.
Both carry a `Trigger`: an event, a chance, a condition, effects, and optionally a cooldown, once per action or once per
battle. Records: [passive catalogue](catalog/passives.md).

- A unit's triggers are read in this order: class passives, learned passives, armor enchants, Gloves lifesteal. The
  same ability counts once.
- Class passives are always on. Learned passives (from Tomes and rewards) use 2 slots, a 3rd at level 10 and a 4th at
  level 20.
- A reactive never fires from inside another reactive, except to answer a lethal blow. An ability never re-triggers
  itself.
- A fallen owner fires nothing.

**Supporter passives** fire when a hero supports a pincer, in the Prep step before the blows, aimed at the attacker
(`passives.json`; every hero class lends one):

| Passive | Lends |
|---|---|
| Grant Extra Attack | one extra strike per trapped foe at 50%; at most 2 stacks |
| Cheer! | +15 accuracy; at most 40 |
| Whetstone | Honed, and removes weapon debuffs |
| Mark Weakness | Marked on every trapped foe |
| Crack Armor | knocks 1 pip off the wall facing the attacker; at most 3 |
| Purify | removes the attacker's debuffs |
| Steady Nerves | Steadfast |
| Shield Ally | Ward |
| Aura Well | 2.5% of max Life |

The class support action that grants points (`SupportEffect.AbilityCurrency`) heals the attacker the same way. Class
support actions are [chapter 3](03-battle-board.md).

## Clutch, combo and other bonuses

### Clutch

A "Clutch!" is a flash and a callout for a great moment, at most one per action: a cast forced through a hit; a crit
while Blinded; a kill by a hero at 15% Life or less; the blow that clears a wave; two or more pincers from one move; a
shove that kills with a hole or hazard; delaying a foe charge with 0.5 s or less left; surviving by Resolve. It pays its
hero 20 points of charge, 5% of max Life ([What restores Life](#what-restores-life)), and no damage.

**Clutch plays** pay experience at battle end, at most 3 a battle and each once: a kill while an ally is under 10% Life;
winning with one hero standing out of two or more; a critical hit on the last foe; blocking a blow from full Life to
zero. Each pays 10% of the hero's next level.

### Combo

The combo counts one party turn of hero pincers. It is shown and recorded and pays nothing.

| Credit | Points |
|---|---|
| Pincer / chain link | 10 / 15 |
| Support / follow-up | 8 / 10 |
| Status / kill / tile kill | 6 / 12 / 18 |
| Bonded supporter | 6 |

The same unit repeating the same effect earns half each time. A new hero, kind or effect adds 6, 4 or 3. Ranks D, C, B,
A, S, SS, SSS start at 10, 30, 60, 100, 150, 220 and 300.

### Power Amplifier

After a party turn with none on the board, one may appear on a free tile: chance `0.12 + 0.003 x party Luck`, at most
45%. It holds 1 charge, up to 3 with luck. A hero pincer attacker beside it amplifies the whole chain: every hero blow on
a foe does x1.5, and one charge is used. The attacker beside it heals 7.5% of max Life.

### Bonds and Trust

- A pincer whose two attackers are bonded does +3% per cohesion tier.
- A supporter bonded at tier 3 reaches 1 tile further; at tier 4 its support is 10% stronger.
- Each Trust tier gives +2 crit and +2 Evasion. Tier 5 gives Resolve.

Shard Combos are [chapter 3](03-battle-board.md). How Trust and cohesion grow is [chapter 5](05-heroes.md).

## Info mode

The magnifier under the board turns Info mode on. A tap on any tile then opens a description of the unit, ground objects
and terrain there. It never moves or selects, and no time passes. The magnifier turns it off.

A foe's card grows with the number of that kind defeated, counting this battle:

| Defeats | Shows |
|---|---|
| seen | name and description |
| 1 | weaknesses and resistances (element chips) |
| 2 | Speed |
| 3 | HP and stats |
| 10 | abilities and targeting |

A class marked `RevealResistances` shows its elements at once. Layout is [chapter 10](10-interface.md).

## Battle modes and assists

There is one turn mode and one resource rule set. Stage types (road, story, boss, Crucible, bounty) are chapters
[7](07-world.md) and [8](08-economy.md).

| Assist | Where | Effect |
|---|---|---|
| Difficulty 1 to 10 | Settings | table below; 10 is the designed game |
| Battle speed | Settings | animation speed x0.5 to x3; rules unchanged |
| Untimed turns | Settings | a held hero is never force-dropped |
| Drag timer | Settings, off | a slide must end within 4 s (`DragTimerSeconds`) |
| Confirm actions | Settings, on | pick a target, then confirm |
| Auto | pause menu | the bot plays |
| Retreat | pause menu | ends the battle, keeping 50% of its gold and items (`RetreatKeepFraction`); spent item uses stay spent |

| Level | Name | Foe HP | Foe damage | Foe level | Foe speed | Rewards | Min gap s | Max spread s |
|---|---|---|---|---|---|---|---|---|
| 1 | Gentle | 55% | 60% | -2 | 60% | x0.6 | 1.60 | 2.00 |
| 2 | Gentle | 60% | 65% | -2 | 65% | x0.7 | 1.55 | 1.90 |
| 3 | Easy | 65% | 70% | -1 | 70% | x0.8 | 1.50 | 1.80 |
| 4 | Easy | 70% | 75% | -1 | 75% | x0.9 | 1.45 | 1.70 |
| 5 | Moderate | 75% | 80% | -1 | 80% | x1.0 | 1.40 | 1.60 |
| 6 | Moderate | 80% | 85% | 0 | 85% | x1.1 | 1.30 | 1.45 |
| 7 | Hard | 85% | 90% | 0 | 90% | x1.2 | 1.25 | 1.35 |
| 8 | Hard | 90% | 93% | 0 | 93% | x1.3 | 1.15 | 1.20 |
| 9 | Very hard | 95% | 97% | 0 | 97% | x1.4 | 1.10 | 1.10 |
| 10 | Intended | 100% | 100% | 0 | 100% | x1.5 | 1.00 | 1.00 |

Rewards covers gold, experience and drop chance (`DifficultyTable.Rows`).

## Tuning table

All in `BattleConfig` unless a source is named. Several are also Feel Lab dials (`core.*`).

### Life and recharge

| Constant | Value |
|---|---|
| `SkillRechargeBase` / `SkillRechargePerTier` | 45 / 30 s |
| `SpellRechargeBase` / `SpellRechargePerTier` | 60 / 30 s |
| `SkillStartCharge` | 0.5 |
| `FoeChargeStart` | 1.0 |
| `HeroCastsPerBattle` | 6 (0 = no ceiling) |
| `LoneHeroTireSeconds` / `LoneHeroTireWarning` | 240 s (0 = never) / 60 s before |
| `LoneHeroFutileSeconds` | 720 s without lasting harm to a foe |
| `LoneHeroTireShare` | 0.05 of max HP, one step more each turn |
| `SpellLifeBase` / `SpellLifePerTier` | 0.10 / 0.05 of max Life |
| `LifeOnStrike` / `LifeOnHitTaken` | 0.02 / 0.10 |
| `SpellRestoreShare` | 1.0 |
| `PassiveChargeLifeDivisor` | 400 |
| `SiphonLifeShare` | 0.10 |
| `FocusLifeShare` / `FocusLifeCeiling` | 0.05 / 0.5 |
| `AbilityCurrencyEnabled` | false |

### Timeline and turns

| Constant | Value |
|---|---|
| `TicksPerSecond` / `BarLength` / `BaseIpPerTick` | 10 / 2000 / 20 |
| `BarSeconds` | 6 |
| `EntryBaseSeconds` / `EntrySpeedExponent` | 4 / 0.6 |
| `EntryMinSeconds` / `EntryMaxSeconds` | 2 / 6 |
| `RecoverBaseSeconds` / `RecoverMaxSeconds` | 1 / 3 |
| `OpeningWindowSeconds` / `HeroActionSeconds` | 3 / 1 |
| `DragPickupSeconds` / `DragSecondsPerTile` | 0.5 / 0.35 |
| `DragTimerSeconds` (optional) | 4 |
| `ActionTicks` / `MaxAdvanceTicks` | 20 / 2000 |
| `RallyMaxStacks` | 5 |
| `TempoStep` / min / max | 1.25 / 0.5 / 2 |
| `HastenUPerTempo` / `DefaultTempoTurns` | 0.15 / 2 |
| `PincerPushbackSeconds` / `PushbackMaxSeconds` | 1.5 / 2 |

### Damage, casting and statuses

| Constant | Value |
|---|---|
| `SpellCritFraction` / `SpellCritMultiplier` | 0.5 / 1.6 |
| `CasterPowerPerPoint` / min / max | 0.035 / 0.7 / 1.6 |
| `LightningWhenWetMultiplier` / `SleepWhenWarmMultiplier` | 1.5 / 1.5 |
| `LightningBlindChance` | 0.30 |
| `BuffTickInterval` | 10 ticks |
| `MaxHeroCastsInFlight` / `DefaultChargeCastSeconds` | 4 / 2.5 |
| `BaseInterruptDelaySeconds` | 0.6 |
| `InterruptStrengthScale` / `InterruptWisdomDelayScale` | 20 / 15 |
| `WisdomResistPerPoint` / `MaxResistChance` | 0.015 / 0.60 |
| `ClutchChancePerLuck` / `ClutchMaxChance` | 0.005 / 0.20 |
| `ClutchLastStandHpFraction` | 0.15 |
| `ClutchPincersInOneMove` / `ClutchLastTickSeconds` | 2 / 0.5 |
| `ArmoredDamageShare` / `LinkEchoFraction` / `GuardReach` | 0.25 / 0.5 / 2 |
| `AgilePincerEvasionFactor` | 1.0 |
| `ShieldBuffId` | `protection` |

`Formulas` constants (not in `BattleConfig`): hit shift 3 per level, damage x1.07 per level, crit x1.6, mitigation 0.35,
penetration 0.25, offence floor 0.20, Evasion 0.2 per Agility and 0.1 per Luck (cap 25, hard cap 40).

### Supports, bonds and orders

| Constant | Value |
|---|---|
| `SupporterDamageFraction` | 0.5 |
| `SupportMaxHasteSeconds` / `SupportMaxCastPower` | 3 / 1 |
| `SupportMaxCritBonus` / `SupportMaxSupportedCritPercent` | 0.5 / 75 |
| `PassiveMaxExtraStrikes` / `PassiveMaxAccuracy` / `PassiveMaxSunderPips` | 2 / 40 / 3 |
| `SupportAbilityCurrencyFactor` | 0.5 |
| `LifeChargeCap` | 30 |
| `KillCharge`, `CritCharge`, `ClutchCharge`, `StaggerCharge`, `AmplifierCharge` | 15, 10, 20, 10, 30 |
| `ShardComboAbilityCurrency` / `ShardSupporterAbilityCurrency` / magic factor | 50 / 15 / 2 |
| `PincerDamagePerCohesionTier` | 0.03 |
| `BondedReachTier` / `BondedReachBonus` | 3 / 1 |
| `BondedSupportTier` / `BondedSupportBonus` | 4 / 0.10 |
| `CritPerTrustTier` / `EvasionPerTrustTier` | 0.02 / 0.02 |
| `ResolveTier` / `ResolveHp` | 5 / 1 |
| `MaxOrders` / `OrderChargesPerWave` | 4 / 1 |
| `RallyTempo` / `RallyTurns` / `HoldTurns` | 1 / 2 / 1 |
| `FocusBonus` / `FocusTurns` | 0.25 / 2 |
| `ComboPincerPoints` and the other combo points | 10, 15, 8, 10, 6, 12, 18, 6 |
| `ComboNewContributorBonus` / `Kind` / `Effect` | 6 / 4 / 3 |
| `ComboRankThresholds` | 10, 30, 60, 100, 150, 220, 300 |

### Foes, waves and rewards

| Constant | Value |
|---|---|
| `EnemyStrikeMultiplier` / `EnemyHpScale` | 1.2 / 0.45 |
| `PartyScaleBaseHeroes` / `EnemyScalePerExtraHero` | 3 / 0.3 |
| `RetreatHpThreshold` | 0.30 |
| `EnemyPincerSetups` / `EnemyPincerSwapsHeroes` | true / true |
| `FleeCornerPenalty` / `HoldCornerPenalty` | 3 / 3 |
| `AmbushPatienceTurns` | 3 |
| `BountyLevelBonus` / `BountyHpScale` / `BountyStatScale` | 2 / 2.5 / 1.3 |
| `RemainsHpFraction` / `RemainsTurnsToRise` / `CorpseDecayActions` | 0.25 / 3 / 6 |
| `WallThreatTouching` / `Near` / `Target` | 4 / 6 / 3 |
| `CrucibleMaxWaves` / `CrucibleLevelStep` | 99 / 1 |
| `CrucibleFirstWaveEnemies` / max / waves per extra | 2 / 5 / 3 |
| `CrucibleFirstEliteWave` / waves per elite / max / level bonus | 4 / 5 / 3 / 3 |
| `CrucibleWaveGoldBase` / `PerWave` | 10 / 5 |
| `NgPlusLevelStep` / `NgPlusCoinBonus` | 10 / 0.5 |
| `CatchUpFromFoeLevel` / per level / max | 24 / 0.5 / 4 |
| `RetreatKeepFraction` | 0.5 |
| `StealDivisor` | 50 |
| `WandererTrustNeeded` / `TrustPerPincer` / `TrustPerHeal` | 6 / 2 / 1 |

### Board, pickups and shards

| Constant | Value |
|---|---|
| `Cols` / `Rows` / `DiagonalSlipEnabled` | 6 / 8 / true |
| `KnockbackCrashDamage` / `KnockbackSlamDamage` | 8 / 18 |
| `PickupDropChance` / per Luck / max | 0.2 / 0.004 / 0.4 |
| `PickupLifetimeActions` / `MaxPickups` | 4 / 3 |
| `AmplifierBaseChance` / per Luck / max | 0.12 / 0.003 / 0.45 |
| `AmplifierDamageMultiplier` / `AmplifierMaxCharge` | 1.5 / 3 |
| `AmplifierExtraChargeBaseChance` / per Luck / max | 0.2 / 0.002 / 0.5 |
| `ShardChanceBase` / per region / `ShardRegions` | 0.008 / 0.004 / 8 |
| `ShardMaxOnBoard` / `ShardMinRow` / `ShardMaxRow` / `ShardLifetime` | 2 / 2 / 5 / 3 |
| `ShardCrushDamage` / `ShardCrushBossDamage` | 0.60 / 0.15 |
| `ShardAttackBonus` / `ShardSupportBonus` / `ShardCharges` | 0.5 / 0.5 / 1 |
| `ShardMagicChanceBase` / per region / cap | 0.10 / 0.05 / 0.40 |
| `ShardMagicCharges` / attack / support bonus | 3 / 0.75 / 0.75 |
| `ShardComboValue`, `ShardAbilityCurrencyValuePer100`, `ShardChargeKeepValue`, `ShardCrushAvoidValue`, `ShardCrushShoveValue`, `ShardFoeAvoidValue` (bot weights) | 6, 4, 1.5, 40, 8, 30 |

### Gear, training and tools

| Constant | Value |
|---|---|
| `MasterworkDurabilityMultiplier` | 1.25 |
| `ShatterTargetMultiplier` / `ShatterSelfDamageFraction` | 1.5 / 0.15 (only for a weapon, which no hero equips) |
| `SpellTrainBasePrice` / `SpellTrainPricePerCost` / `MaxSpellCost` | 120 / 80 / 4 |
| `SkillTrainBasePrice` / `SkillTrainPricePerAbilityCurrency` | 200 / 100 |
| `BotForfeitTurnForAbilityCurrencyBelowScore` / `Chance` | 0.5 / 0.2 |
| `StallActionCap` / `StallRealSecondsCap` / `StallIdleSecondsCap` | 600 / 900 / 75 |

### Switched off with the team bar

These are read only with `AbilityCurrencyEnabled` true, or fill a bar nothing spends.

| Constant | Value |
|---|---|
| `AbilityCurrencyPointsPerCost` / `PartyAbilityCurrencyCapacity` | 100 / 1000 |
| `AbilityCurrencySegments` / `SegmentPoints` / `StartSegments` | 12 / 100 / 1 |
| `AbilityCostsWholeBar`, `AbilityCurrencyCostSkill` / `Spell` / `Item` | true, 0 / 0 / 0 |
| `PincerChargePerHp` / `ChargeFullnessDamping` / `MinPincerCharge` | 105 / 0.7 / 2 |
| `ChargeParticipantPenalty` / `ChargeChainBonus` (the latter also raises kill XP in a chain) | 0.5 / 0.25 |
| `StrikeCharge` | 5 |
| `WeakHitCharge` / `AbilityCurrencyKillCharge` | 50 / 15 |
| `AbilityCurrencyPincerChargeScale` / `GuardChargeScale` | 1 / 1 |
| `RegenCharge` / `RegenIntervalSeconds` | 10 / 5 |
| `ForfeitTurnForAbilityCurrencyChargePerSecond` / `MaxCharge` | 10 / 40 |
| `SecondsPerTimeBankAbilityCurrency100` / `MaxTimeBankAbilityCurrency100s` / any-hero cap | 1.25 / 3 / 1 |
| `HeroTimelineTurnSeconds` (retired turn mode) | 4 |
