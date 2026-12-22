---
layer: gdd
status: living
---
# Convergence: game design document

> The recipe for the whole game. If it is in the game it is described here, and if it is described here it is in the game
> or on the [build list](gdd/15-build-list.md). Epic GG-T3697 (owner, 2026-12-21).

<!-- MA:ARCH(GG-T3698 < GG-T3697) Complete game design document
  Purpose:   one place that states the game as it is meant to be today, so any part can be built from it alone.
  Shape:     this index + 15 authored chapters (docs/gdd/NN-*.md) + catalogues generated from content (docs/gdd/catalog/).
  Flow:      owner decision -> chapter edited in the same commit as the code -> gap, if any, on the build list with a ticket.
  Contracts: a chapter states the current rule once, with no history; dated history stays in BIBLE.md and AMENDMENTS.md.
             A number that lives in data or code is quoted with its source name. Counts come from the catalogues.
  Files:     docs/GDD.md, docs/gdd/*.md, docs/gdd/catalog/*.md, tools/gdd_catalog.py.
-->

## How to read it

- **Players' rules** are chapters 1 to 8. **Story** is 9. **Look and sound** are 10 to 12. **Making it** is 13 to 15.
- The catalogues list every record the game ships, written from the content files by `python tools/gdd_catalog.py`.
  Nobody edits them by hand.
- [BIBLE.md](BIBLE.md) keeps the laws, the dated decisions and the reasoning. When the bible's history and a chapter
  disagree, the chapter is the current rule.

## Which source wins

When sources disagree, the higher one in this list is the current design:

1. The newest dated owner decision ([RESOURCE_REWORK](design/RESOURCE_REWORK.md), the standing goal in `.agent/goal.md`,
   dated owner notes in the bible).
2. The shipped code and content (`Assets/Convergence/Core`, `Meta`, `App`, `Resources/Content`).
3. The rest of [BIBLE.md](BIBLE.md), then the other documents in `docs/`.

A rule the owner decided and the code does not yet follow is written as decided, and listed in the build list.

## Chapters

| # | Chapter | What it settles |
|---|---|---|
| 1 | [Vision](gdd/01-vision.md) | What the game is, who it is for, the promise, the pillars, the two products, platforms, what it is not. |
| 2 | [Core loop](gdd/02-core-loop.md) | The loops inside each other, from one slide to the whole campaign, with the exact steps, rewards and stopping points. |
| 3 | [Battle: the board](gdd/03-battle-board.md) | Every rule of space: the board, sliding, pincers, chains, forced moves, armor sides, obstacles, pickups. |
| 4 | [Battle: time, Life and abilities](gdd/04-battle-actions.md) | Every rule of time and resource: the timeline, Life, recharge, casting, damage, elements, statuses, Focus. |
| 5 | [Heroes and progression](gdd/05-heroes.md) | How a hero is built, grows, is equipped, joins and bonds. |
| 6 | [Enemies and bosses](gdd/06-enemies.md) | How a foe is built and thinks, every family, every boss, and the counter each one asks for. |
| 7 | [World, regions and stages](gdd/07-world.md) | Every region in order, its road, stages, rules, camps and settlements, and how a stage is authored. |
| 8 | [Economy, items and the caravan](gdd/08-economy.md) | Every currency, source and sink, item type, vendor, craft and side activity. |
| 9 | [Story and lore](gdd/09-story.md) | The world, its history, the cast, the plot beat by beat, both products' endings, the tone. |
| 10 | [Interface](gdd/10-interface.md) | Every screen, its one job, its states and its way out; the battle HUD; onboarding; accessibility. |
| 11 | [Art and ability effects](gdd/11-art-and-effects.md) | The look, the asset types and their specs, and the grammar that turns an ability into its own 3D effect. |
| 12 | [Audio](gdd/12-audio.md) | Music, sound effects, mixing, and what each moment plays. |
| 13 | [Technology](gdd/13-technology.md) | The architecture, the data, saves, tools, telemetry, tests and performance budgets. |
| 14 | [Production and release](gdd/14-release.md) | How the game gets from here to the stores: builds, products, legal, owner steps, signoff. |
| 15 | [Build list](gdd/15-build-list.md) | Every gap between these chapters and the game as it stands. |

## Catalogues

<!-- MA:PLAN(GG-T3703 < GG-T3698): tools/gdd_catalog.py fills this table with each catalogue and its record count. -->

## Changing the design

1. Change the chapter, in the same commit as the code or content it describes.
2. Run `python tools/gdd_catalog.py` when content changed.
3. If the code can't follow yet, add a row to the build list with its ticket.
