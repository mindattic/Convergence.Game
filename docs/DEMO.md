# The demo: "Convergence: Prologue" - The Last Year

Status: **Built** (GG-T2913; words GG-T2914 in Prose). The plot, chapter by chapter, is the design chapter
[09-story.md](gdd/09-story.md#plot-of-the-prologue-beat-by-beat); the loop and failure rule are
[02-core-loop.md](gdd/02-core-loop.md). Those chapters win over this page. Owner direction 2026-12-10 (GG-T2912, story
GG-T2911): the free demo is a 20-30 minute vertical slice that skips around the whole game and tells a parallel story
based on the prequel novella (GG-T2731), so it raises the value of the $4.99 full game instead of spoiling it. It ends
on a per-platform buy page. Owner delegates design calls: each decision below says why.

**Data:** the demo is the storyline `cdos-demo` (`Resources/Content/storylines/cdos-demo.json`, GG-T2929): each segment
below is a chapter with one stage (`Start` = `Exit`), a preset save and the systems it opens. The format it shares with the full game and
sequels is [STORYLINES.md](STORYLINES.md).

## 1. What the demo is

- **A parallel story, not a cut of the main one.** The full game follows the Commander east after the waking. The demo
  is set in **the last year before the waking**, the novella's time: the Somnolith is visibly lower, the Choir blames
  the people and demands more, and every land on the Long Road answers in its own way. The Commander never appears and
  is never mentioned. *Why:* a demo that replays the opening sells the first hour; one that shows a different slice of
  the same world sells the whole map, and it cannot spoil a reveal it never touches.
- **One thread through six lands: the Edict.** The Choir issues *the Edict of the Fuller Tithe* (proposal): the tithe
  doubled, and a Choir inquisitor sent east along the Long Road to read it aloud in every land. Each segment is one land
  the day the Edict arrives, seen by someone who lives there. The Edict travels with the trading caravan (canon: it
  works the road west to east), so the caravan is the one constant on screen. *Why:* one object moving east gives six
  unrelated places a spine in a sentence, and it is exactly the novella's brief (harsher tithes, purges, schisms).
- **Many voices.** Each segment opens with a short *account* in the novella's testimony form (owner canon 6): a Choir
  chronicle, a merchant letter, a soldiers' song, a cult tract. They disagree. *Why:* it is the novella's own device,
  costs one card per segment, and those accounts are reused as codex entries and NPC talk in the full game.
- **Six segments, six regions**, each one battle from its own preset (play-anywhere pillar: a bus stop is one segment).

## 2. What it must not spoil

The demo touches none of these: the Commander and the vault; the Ward-Engines and their Guardians as engine-keepers;
Halcyon's choice and the Commander's part; the Still's tanks; the skim and the organ reservoir; the Hierarch (named
only as "the Hierarch" in an Edict's seal, never shown, never speaking); what is inside the Somnolith (only people's
competing beliefs, never an answer: owner canon 1). The Somnolith's descent, the tithe and the Choir's claim that the
tithe holds it up are public in-world knowledge and are fair game. *Why:* the main game's council-carried revelations
are what the $4.99 buys; the demo sells the world, the combat and the build, not the mystery's answers.

## 3. The segments

A chapter plays its card, then launches its stage (`StorylineRunner.Play`, `StageLauncher.Screen`): any crawl or story
beat still due, then the five-wave battle. Winning the stage starts the next chapter. There is no road walk, shop visit
or camp between card and battle: `Opens` only says which screens are unlocked if the player leaves the battle flow
(anything else is refused, `Demo.Refuses`).

| # | Chapter id | Region | Stage | `Opens` |
|---|---|---|---|---|
| 1 | `ch1-moors` | The Tithe Moors | `greenvalley-04` (The Tithe Moors IV) | Road, Battle |
| 2 | `ch2-reddenwood` | The Reddenwood | `bloom-05` (The Reddenwood IV) | Road, Battle, Settlement, Inn, Shop, Forge |
| 3 | `ch3-lanternroad` | The Lantern Road | `lanternroad-03` (The Lantern Road VIII) | Road, Battle, Summon |
| 4 | `ch4-arkgrave` | The Arkgrave | `swamp-06` (The Arkgrave III) | Road, Battle, Camp |
| 5 | `ch5-emberreach` | The Ember Reach | `desert-05` (The Ember Reach X) | Road, Battle |
| 6 | `ch6-halcyon` | Halcyon | `cityruins-04` (Halcyon IV) | Road, Battle |

The last wave of `lanternroad-03` holds an Oni that rises again (`Undying`); the last wave of `desert-05` holds a
Crystal Brute with `GravityStamp`.

### 3.1 Per-segment preset

Each segment starts from its own preset save (GG-T2941, `StorylineRunner.BuildSave`): nothing carries between
segments. *Why:* a vertical slice must show the game at six points of its curve; carry-over would force grinding or fake
numbers, and presets make each segment replayable alone. The tutorial, drills and onboarding count as done.

| # | Party | Level | Armor sets | Also given |
|---|---|---|---|---|
| 1 | Knight, Barbarian, Cleric | 4 | Wayfarer's | 200 gold, 1 Healing Potion |
| 2 | Knight, Barbarian, Cleric, Thief | 9 | Gutterscrap | 600 gold, 6 iron ore, the Iron Sword recipe |
| 3 | Ronin, Warden, Red Mage, Cleric, Knight | 16 | Bonewarden | 1500 gold |
| 4 | Warden, Hexer, Thief, Cleric | 19 | Oni-Kin | 1 Camp Kit, 2 Food, party at 55% HP, one true wound on the Warden |
| 5 | Dark Templar, Barbarian, Cleric, Red Mage | 27 | Templar's, Chitinguard, Wispweave | 2 Hi-Potions |
| 6 | Courier, Street Fighter, Red Mage, Cleric | 37 | Sanguine, enchanted | a full ability bar |

Levels and chapter 3's party were raised on 2026-12-23 (GG-T3783). *Why:* simulated players won chapter 3 with
three heroes and no healer in 15 of 4,241 tries, and won chapters 1, 2 and 4 on only 39, 59 and 27% of first tries. On 100
fresh seeds the first try now wins 97, 95, 94, 84, 100 and 98% of the time, chapter by chapter.

Chapter 5 went from level 25 to 27 the same day, and two of its stage's four Crystal Brutes became Infernalists: the
median fight fell from 176 turns to 138. It is still never lost (40 of 40), above BALANCE_TARGETS.md's 55 to 75%.

The Iron Sword recipe does nothing: the weapon slot is retired, so the Forge does not list it.

Chapter 5's preset also sets `FullAbilityCurrency`. It does nothing now: the team bar is off
([04-battle-actions.md](gdd/04-battle-actions.md#life-the-one-resource)).

### 3.2 Chapter cards that jump

Between segments a card (`crawl:story/cdos-demo/<chapter id>`) jumps time and place. The six cards run through one year:
**Lambing Fair** (moors), **Reaping** (Reddenwood), **first snow on the passes** (Lantern Road), **the solstice moot**
(Arkgrave), **Hearthnight** (Ember Reach), **Stoneset, the last night of the year** (Halcyon). The last card
(`last-card`) reads *"Far to the west, on the moors, something old opened its eyes."* and goes to the buy page. *Why:*
the calendar is canon and shows the world has a life beyond the Somnolith; the year's end is the waking, so that line is
the full game's first scene without naming it.

**The cliffhanger** (GG-T3791, not yet written: GG-T3792): after that line, across the land, the grounded Arks light one
by one and something answers. The card does not date the lights, name their cause or say what answers, so section 2
holds. The full game shows the same sight when the first engine wakes
([09-story.md](gdd/09-story.md#the-opening-prologue)). *Why:* it ends the free story on an open question, and a demo
player knows the sight when it comes.

## 4. Flow and rules

- **Entry:** title screen **Play** row: the cold open, then card 1 (`StorylineRunner.Begin` on `cdos-demo`). The title
  also has the full game row (the buy page) and no Start Campaign or Load. The save records the running storyline and
  chapter (`SaveData.StorylineId`/`ChapterId`), so Continue puts the demo's gate back on the right chapter. A run started
  from the title, or a chapter replayed, starts over the run Continue shows, asking first unless that run is finished
  (GG-T3777). Otherwise it takes the first empty slot; with every slot taken, a finished run's, and it asks before
  replacing any other save. The hub counts chapters cleared out of six.
- **What comes next** is one rule, `StoryRoute` (Meta, GG-T3770). A win on the chapter's stage plays the next chapter, or
  the ending after the sixth: **Continue** is the results screen's main button and there is no **Next**. Continue on the
  title goes on from a chapter already won; a chapter still to win opens the hub, whose main button is that battle. A won
  chapter offers no **Replay** on its results, and a save whose chapter no longer exists plays the first one not yet won
  (GG-T3780).
- **No access to the rest of the game:** the world list, other regions, Crucible, caravan and bounties never open; each
  segment opens only the systems listed above and fights only its own stage (`StageLauncher.Launch` refuses any other).
- **Fail state:** a battle not won costs nothing and pays nothing
  ([02-core-loop.md](gdd/02-core-loop.md#failure-and-recovery)): the save is left alone (`Storylines.HasPreset`), and Retry
  fights it with the party as it set out, hires and forged gear kept. A road battle won in a chapter leaves no wounds
  either (GG-T3783): most chapters have nowhere to rest, so they would make every Retry harder. Retreat promises no share, and a rest never locks
  the road ahead again (`Progression.Relock`, GG-T3780).
- **Full-game scenes** up to the chapter's stage count as told in its preset save, so none of them plays here.
- **Story text** is all Prose, pulled by the conduit (GG-T2914).

## 5. The buy page

`DemoBuyScreen`, reached after the last card and from the title:
- The full game's title and two Prose lines (`crawl:story/cdos-demo/buy`).
- What the demo skipped: lands, battles, the council and the road.
- A buy button with the price from `products.json` ($4.99), opening the platform's own store page. Where no store link
  is set (iOS and Steam today) it says the game is coming soon instead.
- **Replay a chapter**, which plays any segment from its preset.
- *Why:* store guidelines and player trust: one clear price, the platform's own purchase flow, and no paywall pop-up.

### Delivery: two apps, and how the Pioneer Pack finds the player

**Two apps, decided (owner 2026-12-15): see [PRODUCTS.md](PRODUCTS.md).** The demo ships as its own free app,
**Convergence: Prologue** (`com.mindattic.convergence.prologue`), and the full game as **Convergence: Fall of
Somnolith** (`com.mindattic.convergence`), paid **$4.99 up front**. PRODUCTS.md holds every per-product value (names,
ids, launcher labels, data folder, storyline, store link, `Monetized` false in both), the Apple guideline 2.2 note and
how the Pioneer Pack is meant to cross between the two apps (one Play Games Services project with both apps linked on
Android, a shared iCloud key-value store on iOS, the sibling data folder on Windows). The code today records the
finished demo in the account wallet, and on Windows the full game reads the Prologue's wallet in the sibling data folder
(GG-T3726). The phone crossing is not built. *Why this replaced the earlier one-app
recommendation:* a single app with a $4.99 unlock is an in-app purchase, and the owner's rule is no in-app purchases at
all; paid up front needs no billing, unlock or restore flow.

## 6. Names

The names the Prologue introduces (Bram Tallow, Wenna of the Lettered House, Daisuke of the Third Lantern, Marra Wray,
Ysolt Cinderborn, Pip Redline, the Edict of the Fuller Tithe) are in
[09-story.md](gdd/09-story.md#plot-of-the-prologue-beat-by-beat). Prose owns their words.

## 7. Open questions for the owner

1. **The Edict as the novella's spine.** If GG-T2731's outline picks a different central event, the demo follows it;
   the segments stay, only the thread's name changes.
2. **The Oni and the Crystal Brute as non-Guardians.** The demo uses them as a pass terror and a trial beast. Default
   yes: their engine roles are never shown, so the full game's Guardian intros still land.
3. **Six lands or eight.** Default six (time box and spoiler distance); the Ashfells and Hoarfrost stay dark.
