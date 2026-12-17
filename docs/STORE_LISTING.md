# Store listing copy (GG-T489, launch update GG-T1523, 2026-11-27; two listings GG-T3085, 2026-12-17)

Launch copy for the Google Play and App Store listings of both products (section 0), from the GG-T1256 slices (Commander story, front door and onboarding, Summon) and the demo design in [DEMO.md](DEMO.md). It describes only systems that ship: the **KEEP** rows of
[RELEASE_SCOPE.md](RELEASE_SCOPE.md) "Verdicts". Hidden or disabled systems are never mentioned: the Enchantress, taming,
the menu-theme/font presets and the Inn respec row. Story lines stay inside the Commander premise of
[STORY_OUTLINE.md](STORY_OUTLINE.md) and BIBLE 25.11.2.2 (GG-T1305) and are marked *(pending the story pass)*, because every player-facing story
word is still being written in Prose (BIBLE §27.2). Region and faction names are current game data, and the writer may
rename them. Monetized surfaces (Mana Shards, Shard packs, the Shard Store) are off at launch (GG-T3055) and are not
mentioned. No other game is named or imitated anywhere in the copy.

Character counts were measured with Python `len()` on the exact strings below. Re-measure after any edit.

## 0. Two products (GG-T3057, GG-T3085)

The game ships as **two apps built from one codebase** (owner, 2026-12-15), each with its own store record and listing:

| | Convergence: Fall of Somnolith | Convergence: Prologue |
|---|---|---|
| What it is | The full game | The free demo: six short chapters set in the last year before the waking ([DEMO.md](DEMO.md)) |
| Store name (max 30) | `Convergence: Fall of Somnolith` (30) | `Convergence: Prologue` (21) |
| Price | **US$4.99, paid up front** (Play price and App Store price point $4.99; other countries take the store's own equivalent) | **Free** |
| In-app purchases | None at launch (the switch is off, GG-T3055) | None |
| Android package / iOS bundle id | `com.mindattic.convergence` | `com.mindattic.convergence.prologue` |
| Storyline | `cdos` | `cdos-demo` |
| Listing | sections 1 to 8 below | section 9 below |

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
(see [RELEASE_BUILD.md](RELEASE_BUILD.md) "Product name"). No copy in sections 2 to 7 contains the name, so nothing
else needs rewording. The owner should still run a trademark search (USPTO/EUIPO) and an exact-name search in both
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

Measured 2026-11-27: 30, 29, 29. If the name is Pincer Moon, the third repeats it; prefer the first.

## 3. Short description (Google Play, max 80)

- **`Lead a crew as the Commander: drag heroes into pincers and beat the timeline.`** (77) ← recommended
- `Position is your only weapon: drag, flank and pincer foes on a live timeline.` (77)

## 4. Promotional text (App Store, max 170, editable without review)

`Trap foes between two heroes, push their turns back on the timeline and break rule-bending bosses. 40 stages, 69
heroes, endless horde mode. No ads, no in-app purchases.` (169, as one line)

## 5. Full description (max 4000)

> Paste as plain text. Lines in *(italics)* are notes for us and are not part of the copy.

```
POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit. Every drop asks one question: does this finish the line?

LEARN IT IN A FEW MINUTES

Make a profile, name your Commander and play a handful of short drill stages that teach the grid one step at a time. Skip them any time and pick up where you left off.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Every turn and every spell rides a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy reaches the front. Pincers push your foes' turns back. Hits on a caster can break a charging spell before it lands. Speed decides who acts first, and you decide what to do with it.

ONE SHARED POOL OF MANA

The whole party casts from one visible pool of mana. Pincers, critical hits and staggered enemy casts refill it. Spend it on fire, ice, lightning, poison, holy, dark and arcane magic, exploit weaknesses, and keep a healer's orbs in reserve when the next wave is a big one.

BOSSES THAT BREAK THE RULES

Each region of the main campaign ends in a boss that breaks one rule of battle. One takes a second turn when nobody stands beside it, one gets back up after it falls, and another shrugs off pincers from the side. Learn how each one is beaten before it beats you.

YOU ARE THE COMMANDER
(pending the story pass)

You wake from the dead: a person of the Halcyon, who never lifts a blade. You lead the heroes who fight, and where you stand, forgotten Halcyon tech and the Mana Orbs wake. Two moons hang over every land: the old, familiar Moon, and beside it a misshapen second moon that grows larger the further the road goes. A white order owns the world's light. March from the storm moors, up the lantern road and through the red Ember Reach, toward a white spire. A new chapter of the story opens every five stages.

GATHER A CREW OF 69 HEROES

Recruit fighters from six factions: neon street crews, hill-fort knights, lantern-road swordsmen, fen witches and healers, a deserter in red and black, and the wild things of the world itself. Every hero who joins gets a meeting scene with you. Choose your words, earn their trust and watch the bonds between your heroes grow as you fight side by side. Summon heroes at the Summon Circle, or hire mercenaries on contract. Every hero has a class, talents to spend skill points in, and abilities to learn.

MAKE CAMP

Between battles, the caravan's camp is your base:
- Merchant: buy, sell, and gamble on the bargain shelf
- Blacksmith: repair, forge, upgrade and salvage gear, and chase masterwork rolls
- Alchemist: brew potions from what you loot
- Inn: rest the party between expeditions
- Caravan: build up the forge and alchemy wagons to unlock better materials
- Armour sets, weapon durability, a bestiary and a quest journal

MORE TO PLAY

- 40 hand-built stages across 15 regions, each a five-wave battle, with a full postgame after the credits
- Replay any cleared stage to hunt experience, loot and heroes
- The Crucible: one team, endless waves that keep getting harder, gold banked every wave
- Bounty board: hunt marked, tougher named foes from the clues on their posters
- 33 side quests, from the first stage to the postgame
- New Game+
- A difficulty dial from 1 to 10

PLAY YOUR WAY

Portrait mode, one hand, in short sessions. Adjustable battle speed, an optional drag timer, a colour-blind mode, reduced motion and skippable cut-ins. No account and no ads. Plays offline.

ONE PRICE, THE WHOLE GAME

Pay once and everything is yours to earn by playing. No in-app purchases.
```

*(3,757 characters. Re-check before submitting that the boss rule examples (TwinTurn, Undying, AxisWard) are still in stage content, and that the story block matches the Prose-approved text once the story pass lands; drop the marker line then.)*

## 6. Feature bullets (for screenshots, the website or press)

1. Pincer combat: flank foes between two heroes, and moving never deals damage.
2. A live speed timeline: push enemy turns and spells back.
3. One shared mana pool and eight elements of weakness and resistance.
4. Bosses that break the rules of battle.
5. 69 recruitable heroes from six factions: wanderers, summons, mercenaries.
6. A full camp: merchant, blacksmith, alchemist, inn, caravan upgrades.
7. 40 stages, a postgame, New Game+.
8. The Crucible: an endless horde mode.
9. Bounty hunts and 33 side quests.
10. Offline, portrait, one hand, no ads, no in-app purchases.

## 7. Keywords (App Store, 100 characters, comma-separated, no spaces)

`tactics,rpg,strategy,grid,timeline,turn,heroes,fantasy,offline,party,squad,summon,story,commander` (97)

Apple already indexes the name and subtitle, so `pincer` was dropped from the keywords (it is in the subtitle), and `tactical` and `anime` were dropped to fit 100. If the name changes, drop any word it now contains. Google Play has no
keyword field. The same terms should appear naturally in the full description, which they do.

**Category:** Games › Role Playing (primary), Strategy (secondary). Google Play takes one category: Role Playing, with the
tags Strategy and Turn-based.

## 7a. What's new (launch; Play 500, App Store 4000)

```
Meet the Commander: a new opening, a first-run profile and short drill stages that teach the grid, then straight into the story. Heroes now join in their own meeting scenes and grow to trust you and each other. Summon heroes at the Summon Circle.
```

(246 characters.)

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

## 7c. Limits re-measured (GG-T1523, Python `len()`, 2026-11-27; GG-T3085, 2026-12-17)

| Field | Limit | Used |
|---|---|---|
| App name | 30 | 30 (Convergence: Fall of Somnolith, GG-T3057) |
| Subtitle (App Store) | 30 | 30 |
| Short description (Play) | 80 | 77 |
| Promotional text (App Store) | 170 | 169 |
| Full description | 4000 | 3,757 |
| Keywords (App Store) | 100 | 97 |
| What's new (Play) | 500 | 246 |

## 8. Content-rating and monetisation notes

These match the drafts in [legal/age-ratings.md](legal/age-ratings.md) and
[legal/play-data-safety.md](legal/play-data-safety.md), and those files win where they differ.

- **Price: US$4.99, paid up front** (GG-T3057). Play: a paid app at $4.99 (Play Console > Monetize > App pricing);
  App Store: the $4.99 price point. A paid app needs the Play payments profile (GG-T1524) and Apple's Paid Apps
  agreement (GG-T1536). The free Prologue (section 9) is the way to try it.
- **In-app purchases: none at launch.** Mana Shards (the premium currency), the Shard packs (`diamonds_100` to
  `diamonds_2500`, flat 100 Shards per $1.00), the Starter pack and the Shard summon stay in the code behind one
  per-product switch that is **off** in both products (GG-T3055; owner 2026-12-15: kept, never deleted). Until it is
  on, answer the consoles' in-app purchase and "includes random items" questions **no**, and create no IAP products.
  If the switch is ever turned on, re-walk the age-rating, Data safety and App Privacy answers first (the purchase
  answers in docs/legal describe the switched-on game) and add an IAP line here.
- **Ads: none.** There is no ad SDK and no advertising id.
- **Online and data:** no account, no chat, no user-generated content and no online play. The only network traffic is
  the optional cloud save (Google Play Games, iCloud) and, for the full game, the store's own purchase of the app.
- **Violence:** stylised fantasy combat with no blood or gore. Expected rating around PEGI 7 / ESRB E10+ / Apple 9+.
- **Energy:** the Rested pool (10 points; each stage launch spends 1, and 1 point comes back every 10 minutes) can be
  refilled with gold. If the description mentions energy, describe it plainly.

# Convergence: Prologue (the free demo)

The Prologue is its own short story, not a cut of the main one ([DEMO.md](DEMO.md) section 1): six chapters in six
lands on the last day before the Choir's decree reaches each one, about 25 minutes in all, ending on the buy page for
the full game. Its copy must not spoil what DEMO.md section 2 protects (the Commander never appears or is named). The
decree's own name and the six point-of-view characters are Prose proposals, so the copy names neither.

## 9. Prologue listing

**Name:** `Convergence: Prologue` (21). **Price:** free, no in-app purchases, no ads. **Category:** as the full game
(Role Playing, Strategy). **Contact, URLs, legal pages:** the same as 7b; the privacy policy and terms cover both apps.

### 9.1 Subtitle (App Store, max 30)

- **`Six lands before the waking`** (27) ← recommended
- `Pincer tactics in six tales` (27)

Store rules keep prices out of names and subtitles, so neither says "free".

### 9.2 Short description (Google Play, max 80)

- **`Six lands, six short chapters: pincer tactics on a timeline that waits for you.`** (79) ← recommended

### 9.3 Promotional text (App Store, max 170)

`The last year before the waking, told in six short chapters across six lands. Every core system of Convergence in
about 25 minutes. No ads, no purchases.` (153, as one line)

### 9.4 Full description (max 4000)

> Paste as plain text. Lines in *(italics)* are notes for us and are not part of the copy.

```
THE LAST YEAR BEFORE THE WAKING
(pending the story pass)

The second moon hangs lower every season, and the white Choir says only a heavier tithe will hold it up. This year it demands more, and its decree travels east along the Long Road, read aloud in every land it reaches. Follow it through six lands in six short chapters, each seen by someone who lives there, each answering the decree in their own way.

THE WHOLE GAME IN HALF AN HOUR

Six chapters, about 25 minutes in all. Each chapter takes a few minutes and is its own checkpoint, so you can play one at a bus stop. Every chapter opens one more part of the game:
- Travel a region's road and fight a five-wave battle
- Rest at an inn, shop, and forge a weapon in a market town
- Spend skill points on the Skill Hex and hire a hero at the Summon Circle
- Make camp in the wilds and carry your wounds between fights
- Face a boss in a trial pit, the hardest fight of the demo
- Finish at the top of the curve with a level 37 party

POSITION IS YOUR ONLY WEAPON

Moving never deals damage. Drag a hero across the grid one tile at a time and slide anyone in your way aside. Then close the trap: when two of your heroes flank an unbroken line of enemies, everyone on that line takes the hit.

A TIMELINE THAT WAITS FOR YOU, UNTIL YOU MOVE

Every turn and every spell rides a single timeline. The clock stands still while you look. Pick up a hero and it runs in real time until the next enemy reaches the front. Pincers push your foes' turns back.

NOTHING TO LOSE

A lost battle restarts at full health, so the demo never takes your progress away. Replay any chapter once you reach the end. No ads, no purchases, no account. Plays offline, in portrait, with one hand.

THEN THE FULL GAME

When the decree reaches the end of the road, Convergence: Fall of Somnolith begins: the whole Long Road, from the moors to the spire, for one price and no in-app purchases.
```

*(1,916 characters. The story block follows DEMO.md and stays marked until the Prose pass approves it; the system list
follows DEMO.md section 3's segment table, so re-check it if a segment changes.)*

### 9.5 Keywords (App Store, 100, comma-separated, no spaces)

`tactics,rpg,strategy,grid,timeline,pincer,heroes,fantasy,offline,party,demo,story,turn` (86)

The name and subtitle are indexed already, so no keyword repeats them.

### 9.6 What's new (launch)

```
The first release of Convergence: Prologue: six short chapters, six lands, and the road to the full game.
```

(105 characters.)

### 9.7 Limits measured (GG-T3085, Python `len()`, 2026-12-17)

| Field | Limit | Used |
|---|---|---|
| App name | 30 | 21 |
| Subtitle (App Store) | 30 | 27 |
| Short description (Play) | 80 | 79 |
| Promotional text (App Store) | 170 | 153 |
| Full description | 4000 | 1,916 |
| Keywords (App Store) | 100 | 86 |
| What's new (Play) | 500 | 105 |

### 9.8 Content rating

The same game content as the full game, a subset of it, so the same answers in
[legal/age-ratings.md](legal/age-ratings.md) apply with in-app purchases and random items answered **no**: the
Prologue sells nothing. The Summon Circle hire in chapter 3 is paid in gold. Expected rating: as the full game.
