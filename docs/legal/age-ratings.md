# Convergence: Age-rating questionnaire answers

> **GG-T694 (2026-11-23):** the working title dropped "Gaiden"; this document now says GridGame throughout.
>
> **Amended 2026-11-29 (GG-T2254):** the game is named in the Convergence series (GG-T2195); the codename GridGame is retired.

> **Amended 2026-12-17 (GG-T3085):** this document covers both apps: **Convergence: Fall of Somnolith** (the full game,
> US$4.99 up front, Android package and iOS bundle id `com.mindattic.convergence`) and **Convergence: Prologue** (the
> free demo, `com.mindattic.convergence.prologue`). Both are built from the same code; the Prologue's content is a subset of the full game's.
> In-app purchases are switched off in both at launch (GG-T3055): the Mana Shard and purchase passages describe the
> game with that switch on, and apply only once it is.
> For the Prologue, and for the full game while the switch is off, answer the in-app purchase, digital purchase and
> random-item (loot box) questions **no**; the summons are then paid only in gold and earned tickets.

> **Amended 2026-12-08 (GG-T2449):** the Summon slice (banners, x10 pulls, Summon Tickets, the starter pack) and the spending controls (age band, monthly limit, parental gate) are now covered below, and the Apple section follows Apple's 2025 age-rating form. The owner still has to walk that form in App Store Connect and confirm the recorded answers.

> **DRAFT for the owner's review (GG-T472, 2026-11-20; refreshed GG-T1540, 2026-11-27).** Suggested answers for Google Play's IARC questionnaire
> (Play Console > App content > Content ratings) and Apple's age-rating questions (App Store Connect > App
> Information > Age Rating). They describe the game as built at the commit that adds this file; re-check after any
> story, art or monetisation change. The rating authorities decide the final rating from your answers.

## The game, in rating terms

- **Category:** Game (tactics RPG: Terra Battle-style pincer combat on a grid, a speed timeline, a camp hub).
- **Violence:** fantasy combat between stylised anime characters and monsters: sword/spell attacks, damage numbers,
  particle effects, defeated units fade out. No blood, gore, dismemberment, torture or realistic weapons. Humans
  fight humans as well as creatures (faction enemies). [Owner: confirm no blood/gore VFX or story text was added.]
- **Language:** no profanity. [Confirm the story text authored in Prose stays clean.]
- **Sexual content / nudity:** none. Character art is anime-style; [owner: confirm no outfit art is suggestive].
- **Fear/horror:** mild dark-fantasy themes (ruins, undead/monster enemies), no jump scares.
- **Drugs/alcohol/tobacco:** potions are magical items; [confirm no alcohol or tobacco references in item text].
- **Gambling:** no real-money gambling and no simulated casino games. **But see randomised paid items below.**
- **User interaction:** none: no chat, no user-generated content shared with others, no online play. The optional cloud save (Google Play Games, iCloud) and the copyable Transfer save code move only the player's own save; no other player sees it.
- **Location sharing / personal info:** none.
- **Digital purchases:** yes: Mana Shards (consumable in-app purchases, US$1 to US$25) and the one-time Starter pack (300 Shards, 5 Summon Tickets, a profile frame; `StoreCatalog` `starter_pack`, limit one per account).
- **Spending controls:** the game asks an age band (Under 13, 13 to 17, 18 or older) before the first purchase and applies a monthly spending limit (default US$20 for under-13s, US$50 for 13 to 17, none for adults; the player can change it in Settings > Spending limit). Under-13s also meet a parental gate before each purchase (`AccountWallet` `SpendLimits`, `DiamondStoreScreen` `SpendGate`).
- **Ads:** none.

## Google Play (IARC) answers

| Question | Answer |
|---|---|
| Category | Game |
| Violence | Yes: fantasy violence, characters not realistic, no blood. Violence against human-like characters: yes (fantasy). Realistic/graphic: no. |
| Fear | Mild (dark-fantasy settings, monsters) |
| Sexuality / nudity | No |
| Language | No |
| Controlled substances | No [confirm] |
| Crude humour | No |
| Gambling: real money | No |
| Gambling: simulated | No |
| **Randomised items purchasable with real money or in-game currency bought with real money (loot boxes)** | **Yes**: banner summons (`Meta/Gacha.cs`) bring a random hero from the Standard banner or a featured banner (a featured banner answers `FeaturedShare` 0.5 of its pulls with its featured heroes, the rest as a Standard pull). One pull costs 100 Mana Shards or 1 Summon Ticket; a x10 pull is ten of those at once. Summon Tickets are earned in play (spare-Echo fragments, wins, the first Summon Circle visit) and also bought: the Starter pack sells 5 with 300 Shards. A lucky craft (50 Shards) raises a random Masterwork chance. Shards can be bought with real money (and also earned / exchanged for gold). Odds are shown before every purchase (see below), and paid pulls are refused in blocked countries (`Meta/LootBoxPolicy.cs`: Belgium and the Netherlands by default). |
| Users interact / exchange content | No (cloud save and the Transfer save code are the player's own data) |
| Shares location | No |
| Digital purchases | Yes |
| Unrestricted internet | No |

Expected outcome: roughly **PEGI 7 / ESRB Everyone 10+ / USK 6**, with the "In-Game Purchases (Includes Random
Items)" descriptor because of the summon. **Australia:** IARC rates games with paid random items **M** there (from 22 September 2024), so expect M in the Australian result whatever the other bands; this is the loot-box rule, not a content issue, and it is accepted.

## Apple App Store answers

Apple replaced the age-rating form in 2025: the bands are now **4+, 9+, 13+, 16+ and 18+**, and it adds questions on
in-app controls, capabilities and age assurance. These answers follow the new form's sections. **[Owner: re-walk the form in App Store Connect > App Information > Age Rating, check each answer below against the live wording, and note any difference here. Keep the expected 9+ only if the form still gives it.]**

| Section / item | Answer |
|---|---|
| **In-App Controls: Parental Controls** | **Yes**: the game has a parental gate before every purchase for under-13s and a per-month spending limit (Settings > Spending limit) set from the age band asked before the first purchase. |
| **In-App Controls: Age Assurance** | **No** verified age assurance: the age band is self-declared, with no ID or facial check. [Confirm against the form's wording.] |
| **Capabilities: Unrestricted Web Access** | No |
| **Capabilities: User-Generated Content / Messaging and Chat** | No (cloud save and the Transfer save code are the player's own data) |
| **Capabilities: Advertising** | No (no ads) |
| Mature Themes: Profanity or Crude Humor | None |
| Mature Themes: Horror/Fear Themes | Infrequent/Mild |
| Mature Themes: Alcohol, Tobacco, or Drug Use or References | None [confirm] |
| Medical or Wellness: Medical/Treatment Information, Health or Wellness Topics | None |
| Sexuality or Nudity: Mature/Suggestive Themes, Sexual Content or Nudity, Graphic Sexual Content and Nudity | None |
| Violence: Cartoon or Fantasy Violence | **Frequent/Intense** (combat is the core loop, and Apple's scale counts frequency; this answer still rates 9+) |
| Violence: Realistic Violence, Prolonged Graphic or Sadistic Realistic Violence, Guns or Other Weapons | None (stylised swords and spells only) |
| Chance-Based Activities: Loot Boxes | **Yes**: banner summons (Standard and featured, x1 and x10) priced in Shards or Summon Tickets, with Tickets also sold in the Starter pack; odds shown on the Summon screen, in the Rates list and in every pull confirm; blocked in Belgium and the Netherlands. |
| Chance-Based Activities: Simulated Gambling, Contests, Gambling | None |

Expected outcome: **9+** (cartoon/fantasy violence). The loot-box answer adds a notice but doesn't by itself raise
the age band; the parental-controls answer does not change the band. If the live form puts frequent fantasy violence
or loot boxes in 13+, record that here and update the target audience below.
## Odds disclosure (done, GG-T503)

Both stores require games that sell randomised items for real money, or for currency bought with real money, to
**disclose the odds before purchase** (App Store Review Guideline 3.1.1; Google Play Payments policy, "Loot boxes").
The game now shows them, computed by the same code that makes the roll (BIBLE §25.18.1):

- **Banner summons:** the Standard banner draws one hero from the wanderer pool, each **equally likely**; a featured banner answers its featured share (`FeaturedShare`, 0.5) with its featured heroes and the rest as a Standard pull. The Summon screen (`App/Screens/Summon/SummonScreen.cs`) shows the odds line under the banner, a **Rates** list gives every hero's chance, and the purchase confirm (for one pull or ten, in Shards or Summon Tickets) repeats the odds. A Summon Ticket is one pull on a banner that accepts them; Tickets bought in the Starter pack carry the same odds.
- **Lucky craft:** the Blacksmith's lucky-craft window shows the Masterwork chance without and with the Shards (base
  chance + `Crafting.LuckyChanceBonus` 40 points, capped at `Crafting.LuckyMaxChance` 75%), and the purchase confirm
  repeats both percentages.

So the "loot box" answers above can add: odds are disclosed in-game before every purchase.

## Target audience (Play Console) and kids categories

Recommended: target **13+** (or 13-15, 16-17, 18+) and **do not** opt into the Families programme or Apple's Kids
category. Choosing an under-13 audience brings Families policy (stricter ads/SDK/data rules, checks on Unity IAP's
diagnostics) and would make the loot-box-style summon a harder review. If you do want under-13s, decide that first;
these answers would change.
