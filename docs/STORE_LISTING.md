# Store listing copy (GG-T489; two listings GG-T3085; matched to the shipping game GG-T3759, 2026-12-22)

Launch copy for both products (section 0): the Google Play and App Store listings, and a Windows version of each
(section 10) that names no store, because none has been chosen. It describes only what a player of that product can reach.
Every factual claim was checked on 2026-12-22 (GG-T3759) against `Resources/Content`, `Meta/Features.cs` and
`products.json`; section 12 lists the facts and where each one comes from, so re-check that table when content changes.

Never mention what is switched off: real-money purchases, taming and the Monster Tamer, Stamina, the shared ability bar
(there is no mana), weapon and jewelry gear. There is no postgame: the campaign has one ending, then New Game+. The
Enchantress is on. Never call the Prologue a demo, trial or lite in its copy ([PRODUCTS.md](PRODUCTS.md) section 3). No
other game is named or imitated anywhere in the copy.

Everything inside a code block or backticks is ready to paste and holds no notes. The story lines in it still need the
owner's approval; they are listed in section 11.

Character counts were measured with Python `len()` on the exact strings below. Re-measure after any edit.

## 0. Two products (GG-T3057, GG-T3085)

The game ships as **two apps built from one codebase** (owner, 2026-12-15), each with its own store record and listing:

| | Convergence: Fall of Somnolith | Convergence: Prologue |
|---|---|---|
| What it is | The full game | A free standalone prequel: six short chapters set in the last year before the waking ([DEMO.md](DEMO.md)) |
| Store name (max 30) | `Convergence: Fall of Somnolith` (30) | `Convergence: Prologue` (21) |
| Price | **US$4.99, paid up front** (Play price and App Store price point $4.99; other countries take the store's own equivalent) | **Free** |
| In-app purchases | None at launch (the switch is off, GG-T3055) | None |
| Android package / iOS bundle id | `com.mindattic.convergence` | `com.mindattic.convergence.prologue` |
| Storyline | `cdos` | `cdos-demo` |
| Listing | sections 1 to 8, Windows 10.1 | section 9, Windows 10.2 |

The package and bundle ids, launcher labels and the store link from the Prologue's buy page to the full game are
decided in docs/PRODUCTS.md (GG-T3077) and set per build by the product config (GG-T3078); the full game keeps
`com.mindattic.convergence` because the docs, tools and cloud-save setup already use it. Apple's guideline 2.2 frowns
on demos listed as their own apps: the Prologue's review notes should present it as a complete short story with its
own ending, which it is (GG-T3077 records the risk). Both listings share the developer name, the legal pages and the
contact details in 7b.

# Convergence: Fall of Somnolith (the full game)

## 1. App name

**The name is chosen (owner, 2026-12-15, GG-T3057): `Convergence: Fall of Somnolith`** (30 characters, exactly the
store limit). "Convergence" is the series name, "Fall of Somnolith" this entry's subtitle; it replaces the 2026-12-10
title (GG-T2907) and the 2026-11-29 one (GG-T2195). Enter the full title in the store name field on both stores; the
phone's home-screen label is the short form **Convergence** (11). "GridGame" was the internal codename, now retired:
`productName` is Convergence too (GG-T2249); company `MindAttic` is unchanged and the package is
`com.mindattic.convergence` (was `com.mindattic.gridgame` until GG-T2250); neither is shown to players in the store
(see [RELEASE_BUILD.md](RELEASE_BUILD.md) "Product name"). The copy uses the name
only in 7a, 9.4, 9.6 and 10.2. The owner should still run a trademark search (USPTO/EUIPO) and an exact-name search in both
store consoles for both names before submitting. A web search is not a clearance.

The candidates considered before the series name was chosen (kept for the record):

| Candidate | Length | Conflict check (web search, 2026-11-20) | Notes |
|---|---|---|---|
| **GridGame Gaiden** (former working title) | 15 | No app or game with this exact name found. Close names exist: a "Grid Game" roguelike deckbuilder on Steam (listed for 2026) and a "Grid Game Arcade" puzzle app on iOS | Risk of confusion on the "Grid Game" prefix. "Gaiden" (a side story) is a common word in game titles and reads as a sequel to something players can't find |
| **Pincer Moon** | 11 | No exact match found. The nearest is "Pincer", a 2010 tabletop dice game | Names the core verb and the moon that is over every region. Short and easy to search |
| **Tithe Runners** | 13 | No exact match found | Fits the premise (runaways from the tithe). *Pending the story pass*: "tithe" may be renamed in Prose |
| **Under Morrow** | 12 | No exact match. A "Morrow" survival RPG on Steam and an "Overmorrow" listing exist | It was the retired story's title. Morrow is still current data (Morrow's Shadow), but the name is *pending the story pass* |
| **Pincer Moon: Tactics** | 20 | As Pincer Moon | Spells out the genre where the store shows only the name |

The earlier recommendation was **Pincer Moon**; the owner chose the Convergence series name instead.

## 2. Subtitle (App Store, max 30)

- **`Flank, pincer, outpace the foe`** (30) ← recommended
- `Tactics on a ticking timeline` (29)
- `Pincer tactics under the moon` (29)

Measured: 30, 29, 29. If the name is Pincer Moon, the third repeats it; prefer the first.

## 3. Short description (Google Play, max 80)

- **`Lead a crew as the Commander: drag heroes into pincers and beat the timeline.`** (77) ← recommended
- `Position is your only weapon: drag, flank and pincer foes on a live timeline.` (77)

## 4. Promotional text (App Store, max 170, editable without review)

`Trap foes between two heroes, push their turns back on the timeline and beat bosses that break the rules. 80 stages, 68 heroes. No ads, no in-app purchases.` (156)

## 5. Full description (max 4000)

Paste as plain text.

```
POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit. Every drop asks one question: does this finish the line?

LEARN IT IN 6 SHORT FIGHTS

Name your Commander, pick 3 heroes and play an opening of 6 short fights that teach the grid as the story starts. Or skip them and begin at camp.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Enemy turns and charging spells ride a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy's turn. A pincer pushes the enemies it hurts back down the timeline, and hits on a caster delay the spell.

SPELLS COST LIFE

Casting has a price. A spell costs the caster part of their own Life, and a pincer that lands gives a little back. Each hero has 4 slots for abilities and items, so choose before the battle starts. Foes have their own weaknesses, to Fire, Ice, Lightning, Holy or Dark.

BOSSES THAT BREAK THE RULES

Every region ends in a boss battle, and some bosses break a rule. One takes a second turn when nobody stands beside it, one gets back up while its allies still stand, and one shrugs off pincers from the side. Learn how each one is beaten before it beats you.

YOU ARE THE COMMANDER

For ten thousand years the Somnolith has circled the world, and now it is coming down. Halcyon, the empire that once stopped it in the sky, laid one of its commanders down to sleep until it came back. That commander is you. You wake on a grey moor, and Halcyon's dead machines wake near you. You lead the heroes who fight and never lift a blade yourself. The road runs east, from the storm moors to the white spire of Halcyon, and the Choir, the church that takes its tithe from every hold, hunts you along the way.

GATHER A CREW OF 68 HEROES

Recruit from 6 peoples: the couriers and fighters of the Street, the knights of the Free Holds, the ronin and ninja of the Lantern Road, the witches and healers of the Fen-dark, a red-and-black templar of the Ember, and the wild children of the herding clans. Some join through the story, some you win over in battle, some you hire for a few fights, and some you call at the Summon Circle with gold or Summon Tickets earned in play. Every hero has 4 class abilities of their own. Fight side by side and talk at camp to build trust and bonds.

MAKE CAMP

Between battles, the caravan's camp is your base:
- Merchant: buy, sell, and pick over a shelf of worn armor at a discount
- Blacksmith: forge, repair and salvage armor, with a chance of a masterwork
- Alchemist: brew potions from what you loot
- Enchantress: bind an enchantment into a piece of armor
- Rest: heal the party and eat a meal that helps for the next 3 battles
- Caravan: upgrade the wagons to make rarer gear and patch wounds after a win
- Armor sets with bonuses, a bestiary, a codex and a quest journal

MORE TO PLAY

- 80 hand-made stages in 8 regions, each stage a battle of 5 waves
- Roads between stages, with treasure, ambushes and set-piece battles
- 40 side quests
- 12 bounties: hunt named, tougher foes from the clues on their posters
- The Crucible: 1 team against up to 99 waves that keep getting harder, with gold for every wave
- Replay any cleared stage for experience and loot
- New Game+: keep your heroes, gear and gold and face stronger foes
- A difficulty dial from 1 to 10

PLAY YOUR WAY

Portrait mode, one hand, in short sessions. Adjustable battle speed, untimed turns, larger text, a colorblind palette and reduced motion. No account and no ads. Plays offline.

ONE PRICE, THE WHOLE GAME

Pay once and everything is yours to earn by playing. No in-app purchases.
```

*(3,802 characters. Before submitting, check that the boss rule examples (`TwinTurn`, `Undying`, `AxisWard`) are still in
stages.json. The heading and paragraph under YOU ARE THE COMMANDER are story lines, section 11.)*

## 6. Feature bullets (for screenshots, the website or press)

1. Pincer combat: flank foes between two heroes. Moving never deals damage.
2. A timeline that waits while you look: push enemy turns and spells back.
3. Spells cost the caster's own Life.
4. Bosses that break the rules of battle.
5. 68 heroes from 6 peoples: met in the story, won over in battle, hired or summoned.
6. A full camp: Merchant, Blacksmith, Alchemist, Enchantress and caravan upgrades.
7. 80 stages in 8 regions, then New Game+.
8. The Crucible: up to 99 waves, each harder than the last.
9. 12 bounties and 40 side quests.
10. Offline, no ads, no in-app purchases. On phones: portrait, one hand.

## 7. Keywords (App Store, 100 characters, comma-separated, no spaces)

`tactics,rpg,strategy,grid,timeline,turn,heroes,fantasy,offline,party,squad,summon,story,commander` (97)

Apple already indexes the name and subtitle, so `pincer` was dropped from the keywords (it is in the subtitle), and `tactical` and `anime` were dropped to fit 100. If the name changes, drop any word it now contains. Google Play has no
keyword field. The same terms should appear naturally in the full description, which they do.

**Category:** Games › Role Playing (primary), Strategy (secondary). Google Play takes one category: Role Playing, with the
tags Strategy and Turn-based.

## 7a. What's new (launch; Play 500, App Store 4000)

```
The first release of Convergence: Fall of Somnolith. Wake as the Commander, gather your crew and take the road east: 80 stages in 8 regions, 68 heroes, 40 side quests and the Crucible.
```

(184 characters.)

## 7b. Contact and URLs

The emails are owner inputs (GG-T1541), tracked with the publishing checklist (GG-T1476); use the same addresses in
[legal/privacy-policy.md](legal/privacy-policy.md), [legal/terms.md](legal/terms.md) and
[legal/support.md](legal/support.md), which still read `[privacy contact email]`, `[support email]` and `[URL]`. The
three page URLs are the game's own (`Assets/Convergence/Meta/StoreLinks.cs`, GG-T1542) but do not load until the owner
picks the host (docs/release/StoreReadiness.md, "Legal pages hosting"); fetch each before entering it.

| Field | Where used | Value |
|---|---|---|
| Developer name | Play, App Store | MindAttic |
| Support email | Play (required), App Store | *owner to supply* |
| Privacy contact email | privacy policy, Play data safety | *owner to supply* |
| Privacy policy URL | Play (required), App Store (required) | `https://mindattic.github.io/Convergence.Game/legal/#privacy` (placeholder until hosted) |
| Support URL | App Store (required) | `https://mindattic.github.io/Convergence.Game/legal/#support` (placeholder until hosted) |
| Marketing URL | App Store (optional) | *owner to supply* |
| Terms URL | App Store EULA field (optional) | `https://mindattic.github.io/Convergence.Game/legal/#terms` (placeholder until hosted) |

## 7c. Limits measured (GG-T3759, Python `len()`, 2026-12-22)

| Field | Limit | Used |
|---|---|---|
| App name | 30 | 30 (Convergence: Fall of Somnolith, GG-T3057) |
| Subtitle (App Store) | 30 | 30 |
| Short description (Play) | 80 | 77 |
| Promotional text (App Store) | 170 | 156 |
| Full description | 4000 | 3,802 |
| Keywords (App Store) | 100 | 97 |
| What's new (Play) | 500 | 184 |

## 8. Content-rating and monetisation notes

These match the drafts in [legal/age-ratings.md](legal/age-ratings.md) and
[legal/play-data-safety.md](legal/play-data-safety.md), and those files win where they differ.

- **Price: US$4.99, paid up front** (GG-T3057). Play: a paid app at $4.99 (Play Console > Monetize > App pricing);
  App Store: the $4.99 price point. A paid app needs the Play payments profile (GG-T1524) and Apple's Paid Apps
  agreement (GG-T1536). The free Prologue (section 9) is the way to try it.
- **In-app purchases: none at launch.** Aura Shards (the premium currency), the Shard packs (`diamonds_100` to
  `diamonds_2500`, flat 100 Shards per $1.00), the Starter pack and the Shard summon stay in the code behind one
  per-product switch that is **off** in both products (GG-T3055; owner 2026-12-15: kept, never deleted). Until it is
  on, answer the consoles' in-app purchase and "includes random items" questions **no**, and create no IAP products.
  If the switch is ever turned on, re-walk the age-rating, Data safety and App Privacy answers first (the purchase
  answers in docs/legal describe the switched-on game) and add an IAP line here.
- **Ads: none.** There is no ad SDK and no advertising id.
- **Online and data:** no account, no chat, no user-generated content and no online play. The only network traffic is
  the optional cloud save (Google Play Games, iCloud) and, for the full game, the store's own purchase of the app.
- **Violence:** stylised fantasy combat with no blood or gore. Expected rating around PEGI 7 / ESRB E10+ / Apple 9+.
- **Energy: none.** The Stamina meter is switched off in both products (`Features.Stamina`), so no battle is ever gated
  by a wait. Do not mention energy.

# Convergence: Prologue (the free prequel)

The Prologue is its own short story, not a cut of the main one ([DEMO.md](DEMO.md) section 1): six chapters in six lands,
each set on the day the Choir's order reaches that land, ending on the page for the full game. Its copy must not spoil
what DEMO.md section 2 protects (the Commander never appears or is named), and it names neither the order's own title
nor the point-of-view characters.

What it may promise: six cards and six battles, each from a ready-made party. A player who wins never passes through a
shop, inn, forge, Summon Circle or camp ([DEMO.md](DEMO.md) section 3), so the copy does not offer them. No play time is
given: 22 to 28 minutes is the design target ([BALANCE_TARGETS.md](BALANCE_TARGETS.md)), not a measurement.

## 9. Prologue listing

**Name:** `Convergence: Prologue` (21). **Price:** free, no in-app purchases, no ads. **Category:** as the full game
(Role Playing, Strategy). **Contact, URLs, legal pages:** the same as 7b; the privacy policy and terms cover both apps.

### 9.1 Subtitle (App Store, max 30)

- **`Six lands before the waking`** (27) ← recommended
- `Pincer tactics in six tales` (27)

Store rules keep prices out of names and subtitles, so neither says "free". Measured: 27, 27.

### 9.2 Short description (Google Play, max 80)

- **`Six lands, six short chapters: pincer tactics on a timeline that waits for you.`** (79) ← recommended

### 9.3 Promotional text (App Store, max 170)

`The last year before the waking, told in six short chapters across six lands. Each is one battle with a party ready to play. No ads, no purchases.` (146)

### 9.4 Full description (max 4000)

Paste as plain text.

```
THE LAST YEAR BEFORE THE WAKING

The Somnolith hangs lower in the sky than anyone's grandmother remembers. The Choir says a thin tithe lets it fall, so the Choir doubles the tithe and sends an inquisitor east along the Long Road to read the order aloud in every land. Follow it through six lands in six short chapters, and see what each land did when it arrived.

6 CHAPTERS, 6 BATTLES

Each chapter is one battle of 5 waves, with its own party, level and armor ready to play. Nothing carries over, so there is nothing to grind. You lead 11 different heroes in all:
- The Tithe Moors: 3 heroes at level 2, among the barricades of a hold that will not open its gate
- The Reddenwood: 4 heroes against Templars and tree golems in a red forest
- The Lantern Road: 3 heroes against an oni that gets back up while its allies still stand
- The Arkgrave: 4 heroes who start wounded, in a fen full of ghosts and hags
- The Ember Reach: 4 heroes in a trial pit, against a crystal brute that drags them toward it
- Halcyon: 4 heroes at level 37, on a city floor that cracks under their feet

POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Enemy turns and charging spells ride a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy's turn. A pincer pushes the enemies it hurts back down the timeline, and hits on a caster delay the spell.

A LOSS COSTS NOTHING

Lose a battle and you can try it again at once, with the party as it set out. When you reach the end, replay any chapter you like. No ads, no purchases, no account. Plays offline, in portrait, with one hand.

THEN THE WHOLE ROAD

The Prologue is a story of its own, with its own ending. The road goes on in Convergence: Fall of Somnolith, sold separately: 80 stages in 8 regions, for one price and with no in-app purchases.
```

*(2,096 characters. The chapter list follows `storylines/cdos-demo.json` and the waves of its six stages, so re-check it
if a chapter changes. The story lines are in section 11.)*

### 9.5 Keywords (App Store, 100, comma-separated, no spaces)

`tactics,rpg,strategy,grid,timeline,pincer,heroes,fantasy,offline,party,prequel,story,turn` (89)

The name and subtitle are indexed already, so no keyword repeats them.

### 9.6 What's new (launch)

```
The first release of Convergence: Prologue: six short chapters, six lands, and the last year before the waking.
```

(111 characters.)

### 9.7 Limits measured (GG-T3759, Python `len()`, 2026-12-22)

| Field | Limit | Used |
|---|---|---|
| App name | 30 | 21 |
| Subtitle (App Store) | 30 | 27 |
| Short description (Play) | 80 | 79 |
| Promotional text (App Store) | 170 | 146 |
| Full description | 4000 | 2,096 |
| Keywords (App Store) | 100 | 89 |
| What's new (Play) | 500 | 111 |

### 9.8 Content rating

The same game content as the full game, a subset of it, so the same answers in
[legal/age-ratings.md](legal/age-ratings.md) apply with in-app purchases and random items answered **no**: the
Prologue sells nothing. Expected rating: as the full game.

# Windows versions

## 10. Windows listings

For whichever Windows store is picked; none has been chosen, so none is named. The working limits here are **300**
characters for the short description and **4,000** for the long one. Check both against the chosen store's own fields
before pasting. Names, prices, category, contact and ratings are as in sections 0, 7, 7b and 8. *What's new* can reuse 7a
and 9.6.

The Windows build is the phone game in a portrait window. It has no controller support and no cloud save, so do not tick
either feature on a store form. Losing focus does not pause it.

### 10.1 Convergence: Fall of Somnolith

**Short description** (208 of 300)

```
A tactics RPG where position is your only weapon. Drag heroes with the mouse, trap foes between two of them and push enemy turns back on a timeline that waits while you think. 80 stages, 68 heroes, one price.
```

**Long description** (3,979 of 4,000)

```
POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit. Every drop asks one question: does this finish the line?

LEARN IT IN 6 SHORT FIGHTS

Name your Commander, pick 3 heroes and play an opening of 6 short fights that teach the grid as the story starts. Or skip them and begin at camp.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Enemy turns and charging spells ride a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy's turn. A pincer pushes the enemies it hurts back down the timeline, and hits on a caster delay the spell.

SPELLS COST LIFE

Casting has a price. A spell costs the caster part of their own Life, and a pincer that lands gives a little back. Each hero has 4 slots for abilities and items, so choose before the battle starts. Foes have their own weaknesses, to Fire, Ice, Lightning, Holy or Dark.

BOSSES THAT BREAK THE RULES

Every region ends in a boss battle, and some bosses break a rule. One takes a second turn when nobody stands beside it, one gets back up while its allies still stand, and one shrugs off pincers from the side. Learn how each one is beaten before it beats you.

YOU ARE THE COMMANDER

For ten thousand years the Somnolith has circled the world, and now it is coming down. Halcyon, the empire that once stopped it in the sky, laid one of its commanders down to sleep until it came back. That commander is you. You wake on a grey moor, and Halcyon's dead machines wake near you. You lead the heroes who fight and never lift a blade yourself. The road runs east, from the storm moors to the white spire of Halcyon, and the Choir, the church that takes its tithe from every hold, hunts you along the way.

GATHER A CREW OF 68 HEROES

Recruit from 6 peoples: the couriers and fighters of the Street, the knights of the Free Holds, the ronin and ninja of the Lantern Road, the witches and healers of the Fen-dark, a red-and-black templar of the Ember, and the wild children of the herding clans. Some join through the story, some you win over in battle, some you hire for a few fights, and some you call at the Summon Circle with gold or Summon Tickets earned in play. Every hero has 4 class abilities of their own. Fight side by side and talk at camp to build trust and bonds.

MAKE CAMP

Between battles, the caravan's camp is your base:
- Merchant: buy, sell, and pick over a shelf of worn armor at a discount
- Blacksmith: forge, repair and salvage armor, with a chance of a masterwork
- Alchemist: brew potions from what you loot
- Enchantress: bind an enchantment into a piece of armor
- Rest: heal the party and eat a meal that helps for the next 3 battles
- Caravan: upgrade the wagons to make rarer gear and patch wounds after a win
- Armor sets with bonuses, a bestiary, a codex and a quest journal

MORE TO PLAY

- 80 hand-made stages in 8 regions, each stage a battle of 5 waves
- Roads between stages, with treasure, ambushes and set-piece battles
- 40 side quests
- 12 bounties: hunt named, tougher foes from the clues on their posters
- The Crucible: 1 team against up to 99 waves that keep getting harder, with gold for every wave
- Replay any cleared stage for experience and loot
- New Game+: keep your heroes, gear and gold and face stronger foes
- A difficulty dial from 1 to 10

PLAY WITH MOUSE AND KEYBOARD

Drag heroes with the mouse. Point at an ability to read it, click to aim it. Esc goes back, or pauses a battle, and names are typed on the keyboard. The layout is portrait, in a window or full screen. Adjustable battle speed, untimed turns, larger text, a colorblind palette and reduced motion. No game account and no ads. Plays offline.

ONE PRICE, THE WHOLE GAME

Pay once and everything is yours to earn by playing. No in-app purchases.
```

### 10.2 Convergence: Prologue

**Short description** (213 of 300)

```
The last year before the waking, in six short chapters. Drag heroes with the mouse, trap foes between two of them and push enemy turns back on a timeline that waits while you think. Free, with no in-app purchases.
```

**Long description** (2,312 of 4,000)

```
THE LAST YEAR BEFORE THE WAKING

The Somnolith hangs lower in the sky than anyone's grandmother remembers. The Choir says a thin tithe lets it fall, so the Choir doubles the tithe and sends an inquisitor east along the Long Road to read the order aloud in every land. Follow it through six lands in six short chapters, and see what each land did when it arrived.

6 CHAPTERS, 6 BATTLES

Each chapter is one battle of 5 waves, with its own party, level and armor ready to play. Nothing carries over, so there is nothing to grind. You lead 11 different heroes in all:
- The Tithe Moors: 3 heroes at level 2, among the barricades of a hold that will not open its gate
- The Reddenwood: 4 heroes against Templars and tree golems in a red forest
- The Lantern Road: 3 heroes against an oni that gets back up while its allies still stand
- The Arkgrave: 4 heroes who start wounded, in a fen full of ghosts and hags
- The Ember Reach: 4 heroes in a trial pit, against a crystal brute that drags them toward it
- Halcyon: 4 heroes at level 37, on a city floor that cracks under their feet

POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Enemy turns and charging spells ride a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy's turn. A pincer pushes the enemies it hurts back down the timeline, and hits on a caster delay the spell.

A LOSS COSTS NOTHING

Lose a battle and you can try it again at once, with the party as it set out. When you reach the end, replay any chapter you like. No ads, no in-app purchases, no game account. Plays offline.

PLAY WITH MOUSE AND KEYBOARD

Drag heroes with the mouse. Point at an ability to read it, click to aim it. Esc goes back, or pauses a battle, and names are typed on the keyboard. The layout is portrait, in a window or full screen.

THEN THE WHOLE ROAD

The Prologue is a story of its own, with its own ending. The road goes on in Convergence: Fall of Somnolith, sold separately: 80 stages in 8 regions, for one price and with no in-app purchases.
```

### 10.3 System requirements (blank: not measured)

The repo has no measured Windows requirements. The records in `docs/perf/records/` come from a development build on one
PC, run as a stand-in for a phone, so they are not a minimum specification. Fill this in from a release build on real
machines, for each product.

| Field | Minimum | Recommended |
|---|---|---|
| Operating system | **[TO MEASURE]** | **[TO MEASURE]** |
| Processor | **[TO MEASURE]** | **[TO MEASURE]** |
| Memory | **[TO MEASURE]** | **[TO MEASURE]** |
| Graphics | **[TO MEASURE]** | **[TO MEASURE]** |
| Storage | **[TO MEASURE]** | **[TO MEASURE]** |

# Checks

## 11. Story lines that need the owner's approval

These lines are in the paste blocks above, unmarked. They follow the shipped opening crawl, the Prologue's cold open and
[gdd/09-story.md](gdd/09-story.md), but the owner has not approved them as store copy. Region, faction and people names in
the rest of the copy are current game data and change with it.

| # | Where | Line |
|---|---|---|
| 1 | Fall of Somnolith, 5 and 10.1 | YOU ARE THE COMMANDER |
| 2 | Fall of Somnolith, 5 and 10.1 | For ten thousand years the Somnolith has circled the world, and now it is coming down. |
| 3 | Fall of Somnolith, 5 and 10.1 | Halcyon, the empire that once stopped it in the sky, laid one of its commanders down to sleep until it came back. |
| 4 | Fall of Somnolith, 5 and 10.1 | That commander is you. |
| 5 | Fall of Somnolith, 5 and 10.1 | You wake on a grey moor, and Halcyon's dead machines wake near you. |
| 6 | Fall of Somnolith, 5 and 10.1 | You lead the heroes who fight and never lift a blade yourself. |
| 7 | Fall of Somnolith, 5 and 10.1 | The road runs east, from the storm moors to the white spire of Halcyon, and the Choir, the church that takes its tithe from every hold, hunts you along the way. |
| 8 | Fall of Somnolith, 5 and 10.1 | Recruit from 6 peoples: the couriers and fighters of the Street, the knights of the Free Holds, the ronin and ninja of the Lantern Road, the witches and healers of the Fen-dark, a red-and-black templar of the Ember, and the wild children of the herding clans. |
| 9 | Fall of Somnolith, 3 | Lead a crew as the Commander: drag heroes into pincers and beat the timeline. |
| 10 | Fall of Somnolith, 7a | Wake as the Commander, gather your crew and take the road east |
| 11 | Prologue, 9.4 and 10.2 | THE LAST YEAR BEFORE THE WAKING |
| 12 | Prologue, 9.4 and 10.2 | The Somnolith hangs lower in the sky than anyone's grandmother remembers. |
| 13 | Prologue, 9.4 and 10.2 | The Choir says a thin tithe lets it fall, so the Choir doubles the tithe and sends an inquisitor east along the Long Road to read the order aloud in every land. |
| 14 | Prologue, 9.4 and 10.2 | Follow it through six lands in six short chapters, and see what each land did when it arrived. |
| 15 | Prologue, 9.4 and 10.2 | among the barricades of a hold that will not open its gate |
| 16 | Prologue, 9.4 and 10.2 | in a trial pit |
| 17 | Prologue, 9.1 | Six lands before the waking |
| 18 | Prologue, 9.3 | The last year before the waking, told in six short chapters across six lands. |
| 19 | Prologue, 9.6 | the last year before the waking |
| 20 | Prologue, 10.2 | The last year before the waking, in six short chapters. |

## 12. Facts behind the copy (checked 2026-12-22)

Paths are under `Assets/Convergence/`; content files are under `Resources/Content/`.

| Claim | Source |
|---|---|
| 80 stages, 8 regions, 5 waves each | `campaign.json` Themes: 8, each with 10 Stage entries; every one of the 80 has 5 waves in `stages.json` |
| Every region ends in a boss battle; some break a rule | the tenth stage of each region; `RuleBreak` on spawns in `stages.json`. Not every region's last boss has one, so the copy says "some" |
| 68 heroes | `classes.json` has 70 with `Team` Hero. `Summon.IsPartyHero` leaves out the Alchemist (camp keeper, never fights) and the Monster Tamer (`Features.Taming` is off). 6 of the 68 are the mercenaries |
| 6 peoples | `factions.json`: the Street, the Free Holds, the Lantern Road, the Fen-dark, the Ember (1 hero), the Wild |
| 4 class abilities, 4 slots | `Progression.ActiveUnlockLevels`, `Progression.MaxBarSlots` |
| Opening of 6 short fights, can be skipped | `campaign.json` Prologue: 6 ids |
| 40 side quests, 12 bounties | `quests.json`, `bounties.json` |
| Crucible up to 99 waves | `BattleConfig.CrucibleMaxWaves`; it is not endless |
| Spells cost Life, no shared mana | `BattleConfig.AbilityCurrencyEnabled` false, `SpellLifeBase`, `LifeOnStrike` |
| Hits delay a spell, never cancel it | [gdd/04-battle-actions.md](gdd/04-battle-actions.md), "Hits on a caster" |
| Enchantress, Crucible, bounties and caravan on; taming, Stamina and purchases off | `Meta/Features.cs` |
| Meal helps for 3 battles | `Meals.FedBattles` |
| No postgame | [REGIONS.md](REGIONS.md) rule 6 |
| $4.99 and free, no purchases | `products.json`: `PriceUsd`, `Monetized` false in both |
| Prologue: 6 chapters, 1 battle each, 11 heroes, levels 2 to 37 | `storylines/cdos-demo.json`; foes and rules from the six stages it names |
| Prologue: a loss costs nothing | `BattleFactory` settles nothing for a chapter with a preset (`Storylines.HasPreset`) |
| Windows: Esc, typing, window mode, resolution | `GameApp.HardwareBack`, `App/UI/Kit/InputBox.cs`, Settings > Display, `App/Battle/BattleScreen.Hud.cs` (hover) |
| Weaknesses to Fire, Ice, Lightning, Holy and Dark | `Resistances` above 1 on the foes of the 80 stages; none is weak to Poison or Arcane, so the copy leaves those out |
