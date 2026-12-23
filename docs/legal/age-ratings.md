# Convergence: Age-rating questionnaire answers

> **DRAFT for the owner's review and approval (GG-T3760, 2026-12-22).** Suggested answers for Google Play's IARC
> questionnaire (Play Console > App content > Content ratings) and Apple's form (App Store Connect > App Information > Age
> Rating). They cover **Convergence: Fall of Somnolith** and **Convergence: Prologue**, and the content is the same on
> Android, Windows and iPhone. A Windows store may have its own form. The rating bodies decide the final rating.

## The game, in rating terms

- **Category:** game (tactics RPG).
- **Violence:** frequent fantasy combat between stylised characters and monsters, with swords, spells, and
  some guns and explosives (Bulwark Rifleman, Siege Gunner). Heroes fight human enemies too. Defeated units fade out.
- **Blood:** mentioned in text and a few descriptions: ability names (Blood Rage, Blood Feast), a cut that runs "blood
  into its eyes", a wolf-man "streaked with blood". Some attacks use an effect named `BloodClaw`. No gore or
  dismemberment was found in a word search of the content files.
- **Fear:** dark-fantasy themes, with undead, corpses and vampires.
- **Language:** a word search found no strong profanity.
- **Alcohol and tobacco:** passing mentions (barley ale, a tavern, a tobacco tin).
- **Sexual content:** not something the code can show; see the owner's checks.
- **Purchases:** none inside the game. `Monetized` is false for both products. The full game is paid for in the store.
- **Random items:** hero summons and the lucky craft, paid for with Summon Tickets, Aura Shards or gold, all earned in
  play. None can be bought with real money, directly or indirectly. The odds are shown before the player confirms.
- **Gambling:** no real-money or casino-style games.
- **Other players:** none. No chat, no shared content, no online play. Transfer save is text the player copies.
- **Location, ads, web browsing:** none. Links open outside the game.
- **Age question and spending limit:** the code has both, but only for purchases, so neither appears today.

## Google Play (IARC) answers

| Question | Answer |
|---|---|
| Category | Game |
| Violence | Yes: fantasy violence, including against human-like characters. Not realistic or graphic. |
| Blood | Yes, mild: mentions, and possibly the claw effect (owner's check 1) |
| Fear | Mild |
| Sexuality or nudity | No (owner's check 2) |
| Language | No |
| Alcohol, tobacco, drugs | Mild mentions of alcohol and tobacco; no use shown or encouraged as far as the text search found |
| Crude humour | No |
| Gambling, real or simulated | No |
| Random items bought with real money, or with currency bought with real money | **No** |
| Digital purchases | **No** |
| Users interact or exchange content | No |
| Shares location | No |
| Unrestricted internet | No |

## Apple App Store answers

| Section / item | Answer |
|---|---|
| Parental Controls | No (the spending limit and parental gate are switched off with purchases) |
| Age Assurance | No |
| Unrestricted Web Access, User-Generated Content, Messaging and Chat, Advertising | No |
| Profanity or Crude Humor | None |
| Horror/Fear Themes | Infrequent/Mild |
| Alcohol, Tobacco, or Drug Use or References | Infrequent/Mild (the mentions above) |
| Medical or Wellness | None |
| Sexuality or Nudity | None (owner's check 2) |
| Cartoon or Fantasy Violence | Frequent/Intense |
| Realistic Violence, Graphic or Sadistic Violence | None |
| Guns or Other Weapons | Not None: some enemies are riflemen and gunners. Pick the frequency against the form's wording |
| Loot Boxes | **No**, because the random items can't be bought. Check the form's wording (owner's check 3) |
| Simulated Gambling, Contests, Gambling | None |

This draft gives no expected rating: the blood, alcohol and random-item answers differ from the earlier drafts and can
move it. The paid-random-item label, and Australia's M rating for paid random items, should not apply.

## Owner's checks

1. Look at the `BloodClaw` effect in a battle and decide whether it reads as blood.
2. Look through the character art for revealing or suggestive outfits.
3. Walk both forms against their live wording, and note any answer that differs here.

## Target audience

- **Age group to declare:** [TARGET AGE GROUP]. Use the same group here, in Play Console and in the privacy policy.
- Any group under 13 brings in Google's Families policy, with stricter rules on SDKs and data. Apple's Kids category has
  its own rules, including on links out of the app.

## If in-app purchases are switched on

These answers stop being true. Digital purchases, paid random items, Apple's Loot Boxes and Parental Controls would all
change, and the odds, the age question, the spending limit and the blocked countries (`Meta/LootBoxPolicy.cs`) would need
describing again. The earlier answers are in this file's history before GG-T3760.
