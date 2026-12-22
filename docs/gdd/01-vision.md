# Vision

> What the game is, who it is for, the promise, the pillars, the two products, platforms, what it is not.
>
> Part of the [game design document](../GDD.md).

## The game in one paragraph

Convergence is a portrait tactics RPG for phones. The player drags heroes across a 6 x 8 board (`BattleConfig.Cols`,
`BattleConfig.Rows`), sliding whoever is in the way, to trap foes between two heroes: a **pincer**. Moving deals no
damage; the pincer does. A timeline decides when foes act, and it stands still while the player looks. Between battles a
caravan carries the party along a road through eight regions, where heroes are recruited, equipped and grown. The
world is under the Somnolith, the thing in the sky that is coming down ([story](09-story.md)). The full game is
*Convergence: Fall of Somnolith*; its free prequel is *Convergence: Prologue*.

The promise: **position is the weapon.** Every turn asks one question: which slide closes a line?

## The player and the session

The player is on a phone, in short bursts, often interrupted. The game never needs reflexes to start a decision.

| Beat | Target |
|---|---|
| One battle | 2 to 5 minutes |
| One session | 20 to 30 minutes |
| One region, first stage to its Guardian | 60 to 90 minutes (the first region up to 100) |
| Fall of Somnolith, whole campaign | 8 to 12 hours |
| Prologue, whole | 22 to 28 minutes |

The measured form of these targets is in [BALANCE_TARGETS.md](../BALANCE_TARGETS.md) and in
[Core loop: pacing targets](02-core-loop.md#pacing-targets).

The player can stop at any point:

- Sending the app to the background opens the battle's pause menu. Nothing happens until **Resume**.
- A road fight that is under way is saved and resumes after a restart.
- A lost battle costs that fight, not the progress before it ([failure](02-core-loop.md#failure-and-recovery)).

## Design pillars (each with the test a feature must pass)

A feature that fails a test is changed or left out.

| Pillar | What it means | The test |
|---|---|---|
| Sliding is the game | 95% of play is sliding. Abilities are a few deliberate uses a battle. | With the feature in, is the usual turn still a slide, and does it give the player a new reason to care where a hero ends up? |
| Play anywhere | Short, interruptible sessions; no twitch decisions. | Can the player think as long as they like before touching a hero, put the phone down, and lose nothing? |
| Prepare or brute force | Every foe has a counter the party can prepare. Without it the fight is costly, not impossible. Gear is fixed at battle start. | Can the designer name both the counter and the brute-force way through? Does losing tell the player what to change? |
| A party worth swapping | Each hero has exactly 4 actives, 4 loadout slots and 4 gear slots. Stages ask for different heroes. | Can a player read a hero's whole build on one screen, and does some stage want this hero over another? |
| Feel over math | Play is tuned by hand in test rooms ([FEEL_LAB.md](../FEEL_LAB.md)). Targets and simulations catch drift only. | Was it judged by playing it? When a number and the feel disagree, the feel wins. |
| Everything explains itself | Every icon, stat, badge and keyword explains itself on a tap ([interface](10-interface.md)). | Can a new player tap it and learn what it does, in words from Prose? |
| One price | The player pays once, or nothing. | Does it work with no purchase, no advertisement and no waiting? |

**Why sliding comes first:** it is the one verb no other system may crowd out. Recharge, Life costs and the limit of 6
casts per hero per battle exist to protect it ([battle: time, Life and abilities](04-battle-actions.md)).

## The two products

One engine and one codebase build two apps. The values live in `Resources/Content/products.json`; the reasoning is in
[PRODUCTS.md](../PRODUCTS.md).

| Field | Convergence: Prologue | Convergence: Fall of Somnolith |
|---|---|---|
| Product id | `prologue` | `fall-of-somnolith` |
| Price (`PriceUsd`) | Free | $4.99, paid up front |
| Story (`Storyline`) | `cdos-demo`: a parallel story in the last year before the waking, six chapters in six regions | `cdos`: the campaign, eight regions, 80 stages |
| Android package and iOS bundle id | `com.mindattic.convergence.prologue` | `com.mindattic.convergence` |
| Launcher label | Prologue | Convergence |
| Purchases (`Monetized`) | off | off |

- The Prologue is a complete story of its own. It is never called a demo, trial or lite, and it shows nothing locked
  behind the purchase. Its buy page comes after the last chapter and from the title, never mid-play.
- Each Prologue chapter starts from its own preset party, gear and gold, plays one campaign stage, and opens only the
  systems that chapter names. Nothing carries from one chapter to the next
  ([Core loop](02-core-loop.md#the-whole-campaign-and-after)).
- Finishing the Prologue earns the **Pioneer Pack** in the full game. Only the fact of finishing crosses between the two
  apps, never heroes, gear or saves.
- The buy page's one button opens the platform's own store page. A platform whose listing does not exist yet shows no
  button.

The full game's campaign opens with six short fights on the Tithe Moors road that `campaign.json` calls `Prologue`.
They are not the product called *Convergence: Prologue*.

**Switched off:** Diamonds sold for money, in-app purchases, offers, the season pass and spending limits are in the code
and hidden in both products (`Features.Monetized`). They are kept, not deleted.

## Platforms and devices

| Platform | State |
|---|---|
| Android | The first release: Google Play, Android 8.0 (API 26) or later. |
| iOS | A later milestone: App Store, iOS 17 or later. |
| Windows | Development and release builds (`tools/build.ps1`). A Steam listing is not yet made. |

- Portrait only. The layout fills every shape from 9:23 to 9:16 without stretching.
- The reference phone is the iPhone 15 Pro. The phones in target are listed in
  [DEVICES.md](../devices/DEVICES.md).
- Play is by touch. All typing uses the game's own keyboard, never the system one.
- The game is solo and offline. Cloud saves are a convenience, not a requirement.
- Built with Unity 7 on a deterministic C# battle core that has no engine references
  ([technology](13-technology.md)).

## What the game never does

| Never | Why |
|---|---|
| Ask for reflexes, or run a clock while the player is only looking | Play anywhere. The timeline runs only while a hero is held. |
| Sell power, pulls or anything else for money | One price. |
| Make the player wait real time to play | Play anywhere and one price: no energy or stamina meter (see the note below). |
| Multiplayer, leaderboards | The game is a solo story. |
| Permadeath, roguelike runs | A loss costs one fight. A permadeath switch exists in code and is off. |
| Random card hands or deck-building | Loadouts are chosen on purpose. |
| Match-3 or colour matching | The board's only state is who and what stands on each tile. |
| An overworld map, a world clock, day and night, or weather simulation | Travel is a region road. Players came to battle. |
| A procedurally built campaign | Campaign stages are made by hand. Road encounters and the Crucible draw from hand-made pools. |
| A visible Commander hero | The player is the Commander. The Commander gives orders and is never a unit on the board. |
| A skill board, skill points or a shared team mana bar | Character building is 4 loadout slots and 4 gear slots. The team bar is switched off (`BattleConfig.AbilityCurrencyEnabled` is false). |
| Hard-code story or player-facing text | Every word comes from Prose. |

**Note on stamina:** the code still has a Stamina meter (`RestedPool`: 10 points, 1 per battle, 1 back every 10
minutes, or refilled for gold). The design has none. It is on the [build list](15-build-list.md).

## The series

Fall of Somnolith is the first of a series of Convergence games on one engine ([ENGINE.md](../ENGINE.md)).

- Each game is siloed. A new mechanic moves forward into the next game, never back into a shipped one.
- A shipped game takes crash, security and store-compliance fixes only.
- A sequel is new content and new writing on a pinned engine version (`Assets/Convergence/engine-version.txt`,
  tags `engine-vX.Y.Z`). The engine leaves this repository only when a second game starts.
- Each game owns its own save format.
- Engine code names no game's content; it reads names from data.
- Ideas too large for this game are kept in [SEQUEL_FEATURES.md](../SEQUEL_FEATURES.md). Nothing in that file is in
  scope here.
