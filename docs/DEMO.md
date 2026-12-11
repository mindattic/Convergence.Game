# The demo: "Convergence: Descent of Somnolith" - The Last Year

Status: **Design**, GG-T2912 (story GG-T2911). Owner direction 2026-12-10: the free demo is a 20-30 minute vertical
slice that skips around the whole game and tells a parallel story based on the prequel novella (GG-T2731), so it raises
the value of the $4.99 full game instead of spoiling it. It ends on a per-platform buy page. The build is GG-T2913, the
words are GG-T2914 (Prose). Owner delegates design calls: each decision below says why. Every name in *italics* marked
"(proposal)" is a new Prose entity for the owner to approve (list at the end); nothing here is final lore.

**Data:** the demo is the storyline `cdos-demo` (`Resources/Content/storylines/cdos-demo.json`, GG-T2929): each segment
below is a chapter with one stage, a preset save and the systems it opens. The format it shares with the full game and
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
- **Six segments, six regions, every core system once**, each 3-6 minutes, each its own checkpoint (play-anywhere
  pillar: a bus stop is one segment).

## 2. What it must not spoil

The demo touches none of these: the Commander and the vault; the Ward-Engines and their Guardians as engine-keepers;
Halcyon's choice and the Commander's part; the Still's tanks; the skim and the organ reservoir; the Hierarch (named
only as "the Hierarch" in an Edict's seal, never shown, never speaking); what is inside the Somnolith (only people's
competing beliefs, never an answer: owner canon 1). The Somnolith's descent, the tithe and the Choir's claim that the
tithe holds it up are public in-world knowledge and are fair game. *Why:* the main game's council-carried revelations
are what the $4.99 buys; the demo sells the world, the combat and the build, not the mystery's answers.

## 3. The segments

Levels follow each region's band (REGIONS.md, about +5 a region), not today's stale `LevelOverride` values. Stages are
the hand-made ones (battles are hand-crafted, memory: sequel features), re-dressed by the demo preset; the demo picks
waves, it adds no new battle system.

| # | Region (stage) | Set piece | Novella POV and beat | Systems shown | Minutes |
|---|---|---|---|---|---|
| 1 | The Tithe Moors (`greenvalley-04`, Free Holds art) | The Edict is read at a hold gate; the Red Seal take the doubled tithe; the hold's militia refuses | *Bram Tallow* (proposal), a House Tallow sergeant sworn to whoever wins the High Seat: the day House Tallow has to pick a side, the Choir's or the hold's | **Road travel** (a short chain: a treasure dot, a story dot, one encounter dot), **battle** (5 waves vs the Red Seal), the tutorial in three popups | 4 |
| 2 | The Reddenwood (market town, then `bloom-05`) | Reaping fair in the charcoal-burners' town; an inquisitor confiscates Road Builder rubbings with old script on them | *Wenna of the Lettered House* (proposal), a scholar from Harrowmere hiding her rubbings: the Choir buys up and burns anything in old script | **Settlement and inn** (sleep for Well Rested), **shop** (settlement vendor stock), **crafting** (forge one weapon from the town's ore) | 4 |
| 3 | The Lantern Road (`lanternroad-03`, the climb's peak) | The Lantern Council splits: let the Choir's crusade through the pass toll-free, or close Sevenfold Gate | *Daisuke of the Third Lantern* (proposal), a sword-school student whose school votes to close the gate: the first schism | **Skill Hex** (a road dot pays SP; spend it on a lit node with the board guided to one ability), **Summon Circle with gold** (hire a second sword-school hero for gold), **boss** (the Oni of the Pass at the peak, as the pass's old terror, not an engine-keeper) | 5 |
| 4 | The Arkgrave (`swamp-06`, a set-piece dot) | A Choir runaway reaches a moot on a grounded Ark; the inquisitor demands her back; the kin-circles split on the guest law | *Marra Wray* (proposal), a girl of the Wray kin-circle (Isolde's kin, never Isolde): the moot that votes to keep the runaway, and what it costs | **Camp** (spend a Camp Kit on a dot, the Cook's meal, a true wound healed only later in a town: shown, explained in one card), carried HP between two short fights | 4 |
| 5 | The Ember Reach (Cinderhall trial pit, `desert-05`) | The Flame-Throne trial: the Ember decide whether to march west against the Choir; Infernalist preachers in the crowd | *Ysolt Cinderborn* (proposal), a trial-claimant who wants the throne to say no to war: she fights the pit's beast in front of two doomsday cults | **Boss battle** (the Crystal Brute as the trial beast, full 5 waves, the demo's hardest fight), late-region spells and a full orb bank | 5 |
| 6 | Halcyon (the Underspire, `cityruins-04`) | The Edict reaches the end of the road: the Choir's Bulwark purges the Spire Market's old taps; the guild-gangs fight back in the rain | *Pip Redline* (proposal), a Street courier running the Edict's last copy to the gangs: the night the city chooses | **Battle at the top of the curve** (level 37 party, endgame gear, the game's biggest set of tricks), the region road's neon art | 4 |

Plus about 2 minutes of chapter cards and the buy page: **28 minutes** as authored, about **22** for a player who skips
every card. *Why these six:* six regions out of eight keeps every segment in a different biome (the art is the
strongest sell) while staying inside 30 minutes; the Ashfells and the Hoarfrost are left out because their beats (the
Demon Lord, the Still) sit closest to the main game's revelations, and leaving two lands dark on the demo's map is a
reason to buy. *Why this system order:* it climbs the full game's own onboarding order (travel and fight, then town,
then build, then attrition, then a boss), so each segment teaches one new thing on top of what the last one taught.
*Why the boss is fifth:* the hardest fight lands at about 20 minutes, when the player knows the board, and the last
segment is a short power fantasy at level 37 that ends on a high.

### 3.1 Per-segment preset

Each segment starts from its own preset save (GG-T2913): nothing carries between segments. *Why:* a vertical slice
must show the game at six points of its curve; carry-over would force grinding or fake numbers, and presets make each
segment replayable alone from the chapter select.

| # | Party (roles, as heroes by role name) | Level | Gear | Also given |
|---|---|---|---|---|
| 1 | the Knight, the Barbarian, the Cleric | 2 | starter weapons, the Wayfarer set | 200 g, 1 potion |
| 2 | the Knight, the Barbarian, the Cleric, the Thief | 7 | Apprentice set pieces, one empty weapon slot to forge into | 600 g, the town's ore in the bag, the recipe open |
| 3 | the Ronin, the Warden, the Red Mage (the hire makes 4) | 14 | Journeyman gear, one enchant | 1,500 g (exactly one Summon), 0 SP before the find |
| 4 | the Warden, a Fen-dark witch, the Thief, the Cleric | 17 | Journeyman gear | 1 Camp Kit, Meat and one town ingredient, party at about 55% HP with one true wound |
| 5 | an Ember knight, the Barbarian, the Cleric, the Red Mage | 25 | Expert set (gems parked) | full orb bank at start, two potions |
| 6 | a Street courier, a Street fighter, the Red Mage, the Cleric | 37 | Master sets, enchanted | a full ability bar so the late kit shows |

Exact class ids, items and numbers are GG-T2913's to fill from the content as it stands when built; the rule is one
segment's band, one new system to try, and no shop trip needed to win.

### 3.2 Chapter cards that jump

Between segments a card jumps time and place: a date in the in-world calendar, the land's name, and the segment's
opening account (1-3 lines, Prose). The six cards run through one year: **Lambing Fair** (moors), **Reaping**
(Reddenwood: the fair), **first snow on the passes** (Lantern Road), **the solstice moot** (Arkgrave), **Hearthnight**
(Ember Reach: the trial), **Stoneset, the last night of the year** (Halcyon). The last card, after segment 6, reads only:
*"Far to the west, on the moors, something old opened its eyes."* and goes to the buy page. *Why:* the calendar is canon
(`08-world.md`) and shows the world has a life beyond the Somnolith; the year's end is the waking, so the demo's last
line is the full game's first scene without naming it.

Each card is skippable with one tap and shows a small map of the Long Road with the lit segment, the six played lands
and the two dark ones. A card is a checkpoint: closing the app on a card or mid-segment resumes at that segment's start
(or mid-battle, where the battle already resumes).

## 4. Flow and rules

- **Entry:** title screen "Play the demo" -> a 3-line cold open ("This is the last year before the waking...") ->
  card 1 (built, GG-T2947: `StorylineRunner.Begin` on `cdos-demo`; each later chapter plays through
  `StorylineRunner.Play`). The title also offers **The full game** (the buy page, whose **Replay a chapter** replays any
  segment) and no Start Campaign or Load. The save records the running storyline and chapter
  (`SaveData.StorylineId`/`ChapterId`), so Continue and a slot Load put the demo's gate back on the right chapter.
- **No access to the rest of the game:** Camp, the world list and other regions are closed; each segment opens only its
  own road chain and its own screens (shop, forge, Skill Hex, Summon, camp) as its system needs.
- **Fail state:** a lost battle retries the battle at full HP (no wipe-back): a demo never costs progress. *Why:* the
  attrition rules are shown in segment 4 by design, not imposed as a punishment on a first-time player.
- **Story text** is all Prose, pulled by the conduit (GG-T2914); POVs speak in barks and short scenes, never long dialogue.

### 4.1 Balance by calculation (GG-T2064)

Worked from `cdos-demo.json`'s presets, `classes.json`, `items.json`, `armorsets.json` and the formulas, with no sim or
balance run (golden rule). Model: hero stats = `Formulas.StatsAtLevel` + weapon + all five set pieces + set bonuses;
`MaxHp = 12 + 5 VIT + Lv`; foes at the stage's `LevelOverride` (= the preset level, so the 1.07^Δlevel term is 1), HP
`x EnemyHpScale 0.45 x PartyScale` (1.3 with four heroes), plate `ArmorPlate x (1 + 0.15 (Lv-1)) x` the same; a blow is
`Mitigate(STR + WeaponPower, VIT)` (foe blows also `x EnemyStrikeMultiplier 1.2 x PartyScale`); a pincer is two strikes
plus 0.5 per supporter. Neutral difficulty (row 10 = 1.0). "Blows" is the party's average strike against HP + plate.

| # | Lv | Party HP (each) | Foe blow on a hero | Hero blows to clear (pincers) | Heaviest foe (HP + plate) | Given | Verdict |
|---|---|---|---|---|---|---|---|
| 1 | 2 | 54 / 54 / 59 | 11-16, Hold Ram 20 | 71 (~28) | Hold Ram 47 + 9 | 1 Healing Potion (50), Wayfarer regen 2/turn | Fair: three ram blows fell a hero, so the potion and pincer focus matter; a party that never pincers deals nothing |
| 2 | 7 | 114-129 | 15-29 | 72 (~24) | Templars 81 + 33, every wave | 600 g, 6 ore, the sword recipe | Fair: the Thief starts unarmed (STR 22 vs 26 with the forged Iron Sword, +18% on her blows into plated Templars) |
| 3 | 14 | 96 / 181 / 161 | 14-31 (bats, wolves 24-31) | 48 (~19) | Oni of the Pass 59 (Undying) | 1,500 g, 0 SP | Fair and the point (GG-T2953): road gear (Ronin Bramblehide, Warden Militia, Red Mage Fenwalker) puts VIT at 14-31, so four bat or wolf blows drop the Ronin and six or seven the others across five waves; the three of them alone run out of HP before ~19 pincers land, so the Summon hire (a fourth body and supporter) and the Skill Hex node are what carry the first try |
| 4 | 17 | 103-124 max, start 55% (57-68) | 28-43 (frogs, slimes 40-43) | 48 (~16) | Ghost 105 | 1 Camp Kit, 2 Food, one true wound | Fair and the point: at 55% two frog blows down a hero, so skipping the Camp Kit loses; camped, four blows per hero |
| 5 | 25 | 317 / 282 / 167 / 132 | 8-57 (Scorpion, Sandmaw 56) | 80 (~27), the demo's longest | Crystal Brute 130 + 48 (twice), Mecha Armor 98 + 81 | 2 Hi-Potions (150), full orb bank | Hardest as designed; the Barbarian wears Chitinguard (STR 34, VIT 49, regen 4), the desert's own scorpion-shell heavy set, as the second front-liner beside the Dark Templar (GG-T2953); his WIS drops to 19, so charges hit him harder (up to 39-48) |
| 6 | 37 | 329-384 | 28-47, Cultist charge ~60 | 37 (~12) | Minotaur 175 + 90 | full bar, Sanguine regen 8/turn | Power fantasy as designed: ~8 foe blows per hero, regen outpaces most waves |

## 5. The buy page

One screen, reached after the last card and from the title:
- The title art, **"Convergence: Descent of Somnolith"**, and one line: *"The waking is where the full game begins."*
- What the demo skipped, in facts: **8 lands, 80 battles, the war council, the Long Road from the moors to the spire**.
- **"Buy the full game - $4.99"**, a button with the platform's own store link (Google Play first, then the App Store
  and Steam as they ship; one link per build, no web checkout). One-time price: "No ads. No in-app purchases."
- **Back to title** and **Replay a chapter**. No timer, no nag, never shown mid-segment.
- *Why:* store guidelines and player trust: one clear price, the platform's own purchase flow, and a demo that ends on
  the promise of the full road rather than a paywall pop-up.

### Delivery: one app or two, and how the Pioneer Pack finds the player

**Mobile (Google Play, App Store): one app.** Ship the demo and the full game as the same app, free to download, with
a one-time **$4.99 unlock** (a non-consumable purchase) on the buy page. This is the free-trial pattern Apple's App
Review Guidelines give for non-subscription apps (3.1.1: a free trial, then a non-consumable full unlock; 2.2: demos
and trial versions do not belong on the store as their own apps), and Google Play supports it the same way. *Why:*
the player keeps **the same install, the same save folder and the same device wallet**, so the Pioneer Pack needs no
transfer at all: the demo records the completion in the wallet, the unlock flips ownership in the same wallet, and
`PioneerPack.Due` sees both on the next launch. One store page also gathers every rating and review in one place, and
restore-purchases brings the unlock back on a new device. It is still "no in-app purchases" in spirit: one price,
bought once, nothing consumable (state it on the store page as "Free to try, $4.99 to unlock the full game").

**If the demo and full game ship as separate apps** (Steam's demo app, or a platform that requires two listings):
- **Steam (PC):** make both builds read the **same save folder** (same company and product name, so the same
  `persistentDataPath`), so the full game finds the demo's wallet with `DemoCompletedUtc` set. Steam demos are
  separate app ids by design and the folder share is the only link they need.
- **Mobile, two apps:** two apps cannot read each other's storage, so the flag must travel through **cloud save**
  (Play Games Services saved games / iCloud) under the same store login; the wallet is already per login
  (`AccountWalletStore.KeyOf`).

*Why the one-app route is the recommendation:* it is the only one where the carry-over cannot fail (no folder naming
to keep in step, no cloud round trip, no login mismatch), and it costs nothing extra to build; the separate-app routes
work but each adds one more way for a pioneer to miss the pack they were promised.

## 6. New names, proposed for Prose

All proposals, to be Prose entities with edges (GG-T2731 process step 3) once the owner approves:
*the Edict of the Fuller Tithe* (event/artefact), *the inquisitor who carries it* (person, unnamed until the novella
names one), *Bram Tallow* (House Tallow), *Wenna of the Lettered House*, *Daisuke of the Third Lantern* (Arakawa
shrine's school), *Marra Wray* (Wray kin-circle), *Ysolt Cinderborn* (Cinderhall claimant), *Pip Redline* (Redline
gang, Underspire). Existing canon used unchanged: the Red Seal, the Bulwark, the Lantern Council, Sevenfold Gate, the
kin-circles and guest law, the Flame-Throne trial, the Infernalists, the Spire Market, the calendar.

## 7. Open questions for the owner

1. **Mana Orbs before the waking.** Canon has Halcyon tech wake near the Commander, but the demo's heroes fight with
   orbs before the waking. Default: treat the orbs as a game system with no story meaning in the demo (as the bible
   already does for recruiting and the Summon Circle), never explained.
2. **The Edict as the novella's spine.** If GG-T2731's outline picks a different central event, the demo follows it;
   the segments stay, only the thread's name changes.
3. **The Oni and the Crystal Brute as non-Guardians.** The demo uses them as a pass terror and a trial beast. Default
   yes: their engine roles are never shown, so the full game's Guardian intros still land.
4. **Six lands or eight.** Default six (time box and spoiler distance); the Ashfells and Hoarfrost stay dark.
5. **Carry-over.** Decided: no heroes or gear carry over (presets); finishing the demo earns the **Pioneer Pack**
   in the full game (STORYLINES.md 5, delivery above). Was: default none (presets). A "your demo heroes are waiting" carry-over could lift conversion but does
   not fit a parallel cast.
6. **POV names and genders** above are placeholders for Prose.
