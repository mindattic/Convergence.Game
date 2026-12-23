# Core loop

> The loops inside each other, from one slide to the whole campaign, with the exact steps, rewards and stopping points.
>
> Part of the [game design document](../GDD.md).

The loops, inside out:

1. **Turn:** one hero action, then the foes' clock.
2. **Battle:** turns until one side is gone.
3. **Stage:** story, a battle of 5 waves, results.
4. **Region:** a road of 10 stages ending at a Guardian.
5. **Caravan:** between stages, spend what the road paid.
6. **Campaign:** 8 regions, an ending, then New Game+.

## One turn

The game plays one turn mode, `AnyHeroEveryTurn` (`TurnModes.Default`): the party gets **one action**, by any able hero,
then the clock runs to the next foe's turn.

1. **Look.** The timeline is stopped. The player may think, open sheets and use Info mode (the magnifier) for free.
2. **Choose one action:**

| Action | How | Time it takes on the timeline |
|---|---|---|
| Slide | Drag a hero one tile at a time; whoever is in the way slides into the tile just left. | The time the hero was held, never less than the shortest drag |
| Loadout slot | Buttons 1 to 4: an ability, a spell or an item stack. | 1 s (`BattleConfig.HeroActionSeconds`) |
| Focus | Button 5. Every living hero gains Protection and draws 5% of max Life, up to half of max (`FocusLifeShare`, `FocusLifeCeiling`). | The rest of the turn |
| Talk | Where a unit on the board can be talked to. | 1 s |

3. **Held clock.** Picking up a hero starts the timeline in real time. The hero can be held until the next foe's icon
   reaches the left edge. Then the hero drops where it is and the turn ends.
4. **Resolve.** After a slide, every pincer the new position completes strikes ([battle: the board](03-battle-board.md)).
5. **Foes.** The clock runs to the next foe turn and that foe acts. Unused time is lost. Then the player looks again.

Rules that matter:

- A drag that ends with nothing changed is refused and costs nothing.
- If the time left is too short for any drag or ability, only Focus is offered. A forced Focus slows foe icons one step
  (`RallyTempo`), stacking up to 5 times (`RallyMaxStacks`), so a gap always opens. Any hero action resets it.
- The Commander's order is a free action: no time, no hero's turn. One order per wave
  (`BattleConfig.OrderChargesPerWave`).
- A pincer pushes each foe it hits 1.5 s back on the timeline (`PincerPushbackSeconds`).

Example: a foe's icon is 4 s from the edge. The player studies the board for a minute; the icon does not move. The player
picks up the Knight, drags it three tiles in 2 s, and drops it opposite the Barbarian with a wolf between them. The
pincer strikes and pushes the wolf back. The clock then runs on until the next foe's icon arrives, which may now be a
different foe's.

The full rules of time, damage, Life and recharge are in [battle: time, Life and abilities](04-battle-actions.md).

## One battle

**Setup.** The party (up to 6 heroes, `Progression.MaxPartySize`) takes the board. Gear, the four loadout slots and item
stacks are fixed here for the whole battle. Skills and spells start half charged (`SkillStartCharge` 0.5).

**Waves.** A campaign stage has 5 waves (`ThemeDef.StageWaves`). It is one battle: Life, charges, item uses and statuses
carry from wave to wave. A cleared wave pays its clear coins and the next one spawns, with a fresh turn.

**Ending.** A battle ends in one of these ways:

| Ending | When |
|---|---|
| Victory | No foe and no queued reinforcement is left in the last wave. |
| Defeat | No hero is left standing. A tamed or wandering ally alone does not keep the fight going. |
| Retreat | The player chooses **Retreat** in the pause menu and confirms. |
| Escape | An effect takes the party out of the fight. |
| Withdrawal | A scripted stage ends itself after a set number of turns or armor hits. It costs and pays nothing. |

**Limits.** A hero has at most 6 skill and spell casts a battle (`HeroCastsPerBattle`). A hero who is the last one
standing is not bound by it, because a lone hero cannot pincer.

A lone hero that goes 240 seconds of battle time (`LoneHeroTireSeconds`, about 45 turns against one foe) without harming
any foe tires. The game warns 60 seconds before. Then each turn costs 5% of max HP (`LoneHeroTireShare`), then 10%, then
15%, until the hero harms a foe or falls. Any damage to a foe, any armor pip knocked off, a foe's ward spent, a new wave
or a second hero on the board starts the count again. Harm that a foe keeps healing back holds it off only so long: after
720 seconds (`LoneHeroFutileSeconds`) in which no foe fell, lost armor or reached a new lowest HP, the hero tires too. A fight neither side can win therefore always ends. Drills and
scripted withdrawal stages are exempt.

The pause menu also offers Resume, auto battle, the battle log and Settings.

## One stage

A stage is one campaign battle on a region's road. Stages open in list order; a stage opens when every stage before it in
the region has been passed.

1. **Start** the stage from the road. Launching it takes the caravan out of camp.
2. **Story first.** A region or chapter crawl that is due plays, then any pending dialogue. Each plays once per save.
3. **Battle**, 5 waves.
4. **Results.** Then one of: **Continue** (or **To Camp**), **Next** (the next story beat or stage), **Retry** after a
   loss, **Replay** after a win for its drops.

A win pays, in this order of importance to the player:

| Reward | Rule |
|---|---|
| Gold and items | What the foes dropped, plus clear coins. Items past a stack's cap are sold. |
| XP | The full battle XP to every hero who fought. A hero far below the foes earns more (catch-up XP). |
| Meat | Road fights only: meat from the kills comes home as Food for meals, up to 4 per hero in a hunting chain (`CarryPerHero`). |
| Aetherite Dust | 1 per victory, plus 4 on a stage's first clear. |
| Camp Kit | 1 for entering a region, 1 on every 5th stage of a region at first clear, and a 1 in 8 chance on a replay (`CampKits`). At most 3 held. |
| Bonds, quests, bounties, tickets | Progress from what happened in the fight. |
| Unlocks | The next entry on the road; a region's last stage opens the next region. |

Heroes keep their wounds after a win. A hero who fell stands up at 1 Life and takes a **true wound**: max Life is cut by
20% per wound, to no lower than 40% (`TrueWoundRules`). A level-up refills Life.

Drop tables, XP and gold sinks are in [heroes](05-heroes.md) and [economy](08-economy.md).

## One region

A region is a road from top to bottom: 10 stages, its settlements, and story beats, ending at its Guardian. The eight
regions, their stages and their levels are in the [region catalogue](catalog/regions.md). Each region spans 5 levels,
from 1-5 on the Tithe Moors to 36-40 in Halcyon.

**Walking.** Between two stages lies a chain of 3 to 6 small spaces (`RegionRoad.MinDots`, `MaxDots`). The party moves
one space at a time. Walking back is always open. Walking forward past a stage needs that stage passed.

| A space | Gives |
|---|---|
| Treasure | Gold and an item, once |
| Gather | 1 or 2 of a region material; again after 4 more arrivals on this road |
| Grind | 20 XP to each party hero; again after 4 more arrivals |
| Side quest | A meeting or a request, once |
| Set piece | A fixed battle that must be won to go on; winning makes it a checkpoint |
| Story | A dialogue, cutscene or crawl |
| Quiet | A place to explore once, camp or pass by |

**Ambushes.** Some spaces can spring a one-wave fight: 25% on such a wild space, 15% on a won stage's space, 4% where the
party has already beaten foes since its last rest, and none on the first arrival after a wipe (`RegionRoad.AmbushChance`,
`StageAmbushChance`, `QuelledAmbushChance`). After winning one, **Keep hunting** fights another wave on the spot for
+10% XP per link, up to +50%.

**Settlements** are rest stops and shops of their own. **Camps** are places the party makes with a Camp Kit. Both are
covered in [world, regions and stages](07-world.md).

## The caravan between stages

The caravan is the home screen between battles. It is where the road's takings become a stronger party.

| Do | Where |
|---|---|
| Continue the journey | Journey (the region road) |
| Choose the party, loadouts and gear | Heroes |
| Use, sort and sell what was found | Items |
| Eat, sleep and heal | Rest, or the Inn |
| Recruit | Summon Circle, Mercenaries |
| Buy, forge, brew, refine, enchant, upgrade | Merchant, Blacksmith, Alchemist, Aetherist, Enchantress, Caravan |
| Take on extra work | Quests, Bounties, the Crucible |
| Read | Talk, Codex, Bestiary |

- Stations open as the story brings their keepers. Vendors and crafting wait for camp; on the road they are shut.
- **A camp** placed on the road spends 1 Camp Kit. Resting again at a camp already made, or at a settlement, is free. A
  rest heals every hero, up to the max Life that true wounds leave, and becomes the region's checkpoint. Entries after it
  lock again except the next one; XP, gold, items, recruits and first clears are kept.
- **A settlement** rest also heals every true wound and, where there is an inn, leaves the party Well Rested.
- Coming back to the caravan after a battle is not a camp: with no camp, settlement or road checkpoint where the party
  stands, a rest there sets up camp and spends 1 Camp Kit (`Checkpoints.RestIsFree`).
- **Meals** feed the party for 3 battles. After 6 battles without one, every hero has -2 to six stats until the next
  meal (`Meals`).

Prices, recipes and vendors are in [economy](08-economy.md). Screens are in [interface](10-interface.md).

## The whole campaign and after

**Fall of Somnolith.**

1. The opening crawl, then six short fights on the Tithe Moors road that teach the game.
2. Eight regions in order, 80 stages. Clearing a region's last stage opens the next.
3. The ending rolls when the final stage (`cathedral-03`) is won for the first time.

A first playthrough ends near level 40 (target 38 to 42).

**After the ending:**

- **New Game+.** Restart the campaign keeping heroes, gear and gold. Stages and story lock again; foes gain 10 levels per
  cycle (`NgPlusLevelStep`) and pay 50% more gold per cycle (`NgPlusCoinBonus`).
- **The Crucible.** Endless waves against foes already met, one team, rising each wave. A wipe or retreat there keeps
  everything earned. It opens during the campaign.
- **Bounties and quests** left unfinished, and replays of any cleared stage.

**The Prologue** is six chapters played in order. Each starts from its own preset party, shows a card, plays one stage
and opens only the systems that chapter lists (`storylines/cdos-demo.json`). Then the closing card and the buy page. A
chapter can be replayed from there. The save records the running chapter. After a win the results' main button always goes
on to the next chapter or the ending, and no chapter launches a campaign stage but its own.

## Failure and recovery

The rule: **a loss costs that fight, not what came before it.**

| Outcome | Life | Gold and loot | XP | The party |
|---|---|---|---|---|
| Defeat | As it was when the fight began | None | From the foes felled | On a stage, steps back one space. From a road fight, steps back one space and cannot be ambushed on the next arrival. |
| Retreat | Wounds kept, no hero below 25% (`CampKits.RetreatFloor`) | Half, rounded down (`RetreatKeepFraction` 0.5) | From the foes felled | From a road fight, steps back one space. |
| Escape | As retreat | None | None | From a road fight, steps back one space. |
| Withdrawal | Full | None | None | The stage counts as played. |

- Every hero down at the end takes a true wound, on any outcome except a withdrawal.
- Item uses spent in a battle stay spent. A Well Rested stage is used up whatever the result.
- A defeat locks nothing again and does not send the party back to a camp. **Retry** fights the stage again at once.
- No dead end: retreating needs no item, the Life floor holds without a Camp Kit, and any cleared stage can be replayed
  for XP and materials.
- **Prologue product:** a battle not won costs nothing and pays nothing: no true wound, no item use, no Life lost. The
  chapter is retried with the party as it set out.

## Pacing targets

The full set, with how each is measured, is [BALANCE_TARGETS.md](../BALANCE_TARGETS.md). Targets are for difficulty 10
(`DifficultyTable.Default`), the designed game; levels 1 to 9 only soften it.

| What | Target |
|---|---|
| Stage battle | 2 to 5 minutes, median about 3.5 |
| Casts per hero, tough battle | 2 to 4, never more than 6 |
| Casts per hero, short road fight | 0 or 1 |
| Region | 60 to 90 minutes; the first up to 100; none over 1.5 times the median |
| Campaign | 8 to 12 hours |
| First-try win rate, a region's stages 1 to 4 | 85% to 95% |
| First-try win rate, stages 5 to 9 | 75% to 90% |
| First-try win rate, mid-region boss | 60% to 80% |
| First-try win rate, Guardian | 50% to 70% |
| Replays needed to keep level | at most 1 per region, 8 in the campaign |
| Party level arriving at a region | the region's first level, within 1 |
| Prologue chapter | 3 to 6 minutes |
