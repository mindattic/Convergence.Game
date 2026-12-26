# Convergence: story outline (GG-T2807, re-cut for the eight regions; was GG-T2203, GG-T1319 and GG-T386)

**What this is.** The beat outline for the writer: the chapters as legs of the Long Road east, region by region, which
Ward-Engine each region holds and which Guardian keeps it, what each region reveals and which advisor reveals it, what
the Commander gains or loses, and where every crawl falls. The regions, their order, stage ids, Guardians and
mid-region bosses are [REGIONS.md](REGIONS.md) (GG-T2728); the canon is in `Data/Prose/canon/` (the premise in
`01-preamble.md`, the arc in `06-arc.md`, the regions and Ward-Engines in `07-regions.md`, the road in `08-world.md`)
and BIBLE §27.3.5, §27.3.6 and §34.2. [GDD chapter 9](gdd/09-story.md) is the story as it
ships. Where they ever disagree, chapter 9 wins and this file is fixed. It
is **not** story text: every word a player reads is written and approved in Prose (BIBLE §27.2, [PROSE.md](PROSE.md)).

**The story in one paragraph.** For ten thousand years the Somnolith has circled the world, and now it is coming down.
Halcyon laid one of its commanders down to sleep with a plan for this hour, and on the Tithe Moors a Merchant who deals
in Halcyon salvage cracks the vault and finds the Commander waking. Near the Commander, Halcyon tech wakes: the Mana
Orbs fight, old doors open, and the Ward-Engines Halcyon sank under every region can be woken. The Commander's plan is
to wake them one by one, each held by its Guardian, and bring everyone to one place at one hour; what happens there
only the Commander knows. The caravan travels east along the Long Road through eight regions, each a country with its
own people, trade and quarrels, picking up the advisors who become the Commander's war council, and the council, not
the heroes, tells what the road shows: what Halcyon did, the Commander's part in it, and that the Hierarch drinks the
surplus of the Lullaby. At the top of Halcyon's spire the Hierarch falls (`cathedral-03`), the eighth engine wakes, and
the Convergence comes: the game's one ending, its outcome never shown (GG-T2721). There is no postgame.

## 1. The rules for the arc

- **The game is battles, repairs and crafting; the story is the frame.** Beats are short. A chapter is its crawl, a
  boss introduction per Guardian and mid-region boss, one short scene when an engine wakes, and the advisor joins.
  Nothing else is required reading.
- **The road is engine to engine** (BIBLE §27.3.6). Every region holds one Ward-Engine, held by that region's Guardian,
  who is always the region's stage-10 battle; some regions also have a mid-region boss on the way (REGIONS.md). Waking
  the engine opens the road out. Every beat below hangs on a stage trigger (a first victory, a `StageStart`), never on
  travel.
- **Places are places** (GG-T2728 rules 4 and 6). No region, stage, settlement or landmark is named for the Somnolith or
  its shards, and later regions are not more about the Somnolith than early ones: it hangs in every sky alike, a
  little bigger in the east. Each region's beat is about its own people and about what Halcyon left there.
- **Only the Commander knows the plan.** The Commander says which engine is next and never says what they are for. The
  war council argues about it at every fire (the wall, the beacon, the guest: `07-regions.md`, "When the last one
  wakes"), and no text picks one, not even at the Convergence.
- **The advisors carry the story, not the heroes.** The fixed cast of caravan advisors (the vendors, collected in cast
  order: the Merchant first, then the Blacksmith; the order is GDD chapter 9's) is the war
  council, and each revelation belongs to one of them. Heroes fight, bond and bark about themselves; they do not deliver
  plot (GG-T2212). Guardians, the Captain and the Hierarch speak in their own boss introductions.
- **Talking to an advisor is optional.** The spine is in the crawls, the boss introductions and the engine-wake scene,
  which the carrying advisor speaks in one or two lines. Talk at Camp gives more, never anything the player needs.
- **The Commander learns what Halcyon did.** Their memory is in pieces except for the plan. Each region gives back a
  piece, and the pieces add up to Halcyon's choice to stop, feed and drink from the Somnolith, the Commander's own part
  in it, and why they were the one laid down.
- **Strength and target are the same thing.** Halcyon keyed its machines to its own people's Aura. That is why the orbs
  fight for this party and the engines answer; it is also why the Choir hunts the Commander from the Arkgrave on.
- **Tone: bittersweet** (GG-ARC, Decisions). **Keep it simple:** one revelation per region at most, one carrier each.

## 2. Chapters and triggers

One chapter per region boundary (REGIONS.md, "Chapters"): a chapter crawl plays once, after the **first victory** on a
region's last stage (its stage 10), on the way back to Camp (or at the next launch, BIBLE §27), and opens the next
region. Eight regions of 10 stages make 80; the game ends at Halcyon's last stage, The Choir's Cathedral III
(`cathedral-03`), with the Ending crawl, the Convergence and the credits. Both triggers come from the `cdos` storyline (Fall of Somnolith)
(STORYLINES.md 7, GG-T2932, GG-T2934), not `campaign.json`: a chapter crawl is the `Card` of the chapter it opens and
plays after the previous chapter's exit stage (`Storylines.ChapterCrawls`), and the ending plays after the last
chapter's exit, `cathedral-03` (`Story.EndingStage`).

| Slot | Title (today's, `campaign.json`) | Plays after (stage, index) | Region it opens (stages) | Engines awake after its region |
|---|---|---|---|---|
| Prologue | Tithe Day | the new campaign, after the party pick | The Tithe Moors (1-10) | 1 |
| `ch05` | Into the Reddenwood | The Tithe Moors' last, `greenvalley-10` (10) | The Reddenwood (11-20) | 2 |
| `ch01` | Over the Pass | The Reddenwood's last, `bloom-10` (20) | The Lantern Road (21-30) | 3 |
| `ch02` | The Grounded Arks | The Lantern Road's last, `lanternroad-10` (30) | The Arkgrave (31-40) | 4 |
| `ch07` | Into the Ember Reach | The Arkgrave's last, `swamp-05` (40) | The Ember Reach (41-50) | 5 |
| `ch08` | Into the Ashfells | The Ember Reach's last, `desert-05` (50) | The Ashfells (51-60) | 6 |
| `ch03` | Into the Hoarfrost | The Ashfells' last, `morrowsshadow-03` (60) | The Hoarfrost (61-70) | 7 |
| `ch04` | The Spire Stair | The Hoarfrost's last, `cave-05` (70) | Halcyon (71-80) | 8 |
| Ending | Still Here | Halcyon's last, `cathedral-03` (80) | (the Convergence; credits) | (8 of 8) |

`campaign.json` `Chapters` follows this table, in this order (re-pointed by GG-T2775). The chapter ids are kept, so
saves need no SeenCrawls migration; `ch06` is dropped (its regions, the Free Holds, the Underspire and the drowned Arks,
are folded into the Tithe Moors, Halcyon and the Arkgrave). The ids no longer run in road order, and several titles
still name the old road (see §6); titles come from Prose, so retitling needs no data change. There is no Final slot:
the three endings and the final choice are retired for the one Convergence (GG-T2721).

### 2.1 The engine road

Each region is one leg: stop to stop along the road, then the engine, held by its Guardian (stage 10). Where each
engine sleeps is in `07-regions.md`, "Ward-Engines". Mid-region bosses are fought on the way and do not hold the
engine. The advisors join in the order GDD chapter 9 gives.

| # | Region | Guardian, stage 10 (battle, class) | Mid-region bosses (battle, class) | The engine wakes and | Advisor who joins here |
|---|---|---|---|---|---|
| 1 | The Tithe Moors | the Ward-Engine itself (`prologue-ward`, `ward_engine`); then the Holdwright of the Inner Wall (`holdwright`) | the Captain (`greenvalley-03`); the Holdwright first met at the Free Holds (`greenvalley-05`) | the first waystone wakes with it; the Inner Wall's gate stands open | **the Merchant**, at the wake; **the Blacksmith**, after The Tithe Moors I; **the Innkeeper** and **the Alchemist**, after The Tithe Moors II |
| 2 | The Reddenwood | the Rooted Templar (`templar05`) | the Rooted Templar first met at `bloom-03` (stage 7) | the ground under the chapterhouse steams, and every red tree drops its leaves at once | (none) |
| 3 | The Lantern Road | the Oni of the Pass (`oni02`) | the Oni first met at the climb's peak, `lanternroad-03` (stage 8) | the shrine's lamps flare | (none) |
| 4 | The Arkgrave | the Drowner (`swamp-05`, `bloatdrowner`) | the Swamp Mistress (`swamp-03`, `swampmistress00`) | the water over the sunk Ark boils | the Enchantress (`swamp-01`) |
| 5 | The Ember Reach | the Crystal Brute (`desert-05`, `crystalbrute`), the Captain collecting | the Hollow Suit beside the Captain (`desert-03`, `mechaarmor01`) | Cinderhall's trial-fires burn white for a night | the Aurasmith (`desert-02`) |
| 6 | The Ashfells | the Demon Lord (`morrowsshadow-03`, `demonlord`) | (none yet; the per-region ticket may add one) | the delve's warm rock cools to the touch | (none) |
| 7 | The Hoarfrost | the Chain Warden (`cave-05`, `chainwarden`) | the Cyclops of the Thaw (`cave-03`, `cyclops02`); the Chronomancer at the Still (`still-03`, `chronomancer`) | the chains between the arches go slack for a breath | (none) |
| 8 | Halcyon | the Hierarch (`cathedral-03`, `hierarch`), the last battle | the Kiln Captain (`cityruins-03`, `ceramicknight06`); the Herd Boss (`cityruins-05`, `minotaur01`) | the "bellows" under the organ stop breathing for the Choir, and every engine answers at once | (none: the council is whole) |

The Tithe Moors, the Reddenwood and the Lantern Road have new stage-10 ids (`greenvalley-10`, `bloom-10`,
`lanternroad-10`) whose last wave fields the Guardian; the same class is first met at the stage named in the
mid-region column.

## 3. The beats, region by region

Each region lists its chapter, engine and Guardian, its beats, the revelation, which advisor carries it, and what the
Commander gains or loses. Guardian and boss introductions are `StageStart` beats (BIBLE §27.0); the advisors' join
beats are BIBLE §25.0.1.1, and their names, voices and meetings are the cast bible's (GG-T2209), so this file names them
by role.

### 1. Prologue: Tithe Day (the Tithe Moors, stages 1-10)
- **Engine and Guardian:** the moors' engine under the Sleeping Stone, which guards itself: its housing unfolds and
  fights, lightning-locked (`prologue-ward`). The region's stage-10 Guardian is the Holdwright of the Inner Wall, who
  keeps the only gate east through the hill holds and opens it for no one.
- **Beats** (the scripted slice, [STORY_SLICE.md](STORY_SLICE.md), played as Tithe Moors road stops): Tithe is an
  Ark-salvage town on the Ladders, the scorch-arcs where Arks fell back; the Merchant buys and sells what the
  salvagers pull out, and the Hullpickers are the rival crew (the hooks, below). The Merchant has paid three moorfolk (the Knight, the
  Barbarian, the Cleric) to crack a vault in a struck-out Ark berth. Slimes come in after the leaking Aura; a tank
  cracks, a sleeper wakes, and the party's dead orbs light. The Merchant has found the Commander and decides to keep
  them. The Captain's Tithe Collector holds a Red Mage at the toll bridge; the party loses, camps, learns Sunder and
  wins, and the Collector's white tithe wagon becomes the caravan. Only the Commander sees the glint on the Sleeping
  Stone; the housing unfolds; Bolt breaks it; the engine and the first waystone wake together. The Blacksmith, the
  Captain's forced smith, walks out after The Tithe Moors I to the people who broke his plate. The Captain gives chase
  and is beaten at The Tithe Moors III. Then the hill holds: the Free Holds walled up in a succession quarrel, the Captain's last bargain
  with them at the Free Holds, and the Holdwright at the Inner Wall. The pull the sleeper feels east is never named.
  The free product, Convergence: Prologue, is a separate story set the year before (GDD chapter 9).
- **The fallen-Ark hooks** (GG-T3791, from GG-T2856's seven ideas). All seven are kept, each cut to one small touch, so
  the first stretch sells the mystery without adding a lesson. The blocking cards are already near their budget
  ([STORY_SLICE.md](STORY_SLICE.md)), so a hook goes into a scene that exists or into optional road content. Step
  numbers are chapter 9's opening-prologue table. Words are Prose drafts (GG-T3792); road content is GG-T3793.

  | Idea | Choice | Where it lands | Why |
  |---|---|---|---|
  | 1. Salvage-town stakes | Tithe lives on Ark metal, and a family there is short for this year's tithe. The tithe stays colour, as canon has it: it is **not** paid in salvage. | `crawl:region/greenvalley`, `prologue_tithe` (step 6); ark-tin from moor gather spots | A family short is a stake anyone reads at once. A salvage levy would contradict the colour and the Still (GDD chapter 9). |
  | 2. The Ladders | Folklore before explanation: "nothing climbs the Ladders twice". | `prologue_road` (step 5), `crawl:region/greenvalley` | Shows the failed flight while the reason stays ch02's. |
  | 3. Struck-out berth manifest | A boarding manifest in the vault: one name struck out and re-stamped VAULT. The Commander: "I had a seat." | `prologue_vault_door` (step 4); paid off in ch02 | The cheapest, sharpest personal hook. It does not say what the seat was on, when or why. |
  | 4. Hullpickers | The rival salvage crew, too late for the berth: one optional meeting to fight, trade with or trick them. | a Tithe Moors road spot | A face for the salvage economy without delaying the scripted slice. |
  | 5. Ark relics and ark-tin | A ration tin, a captain's log page, a child's boarding tag, a clockwork ship's cat that still purrs; one line each. | road treasure finds; gather spots | Rewards wandering and costs no blocking card. No line dates the flight or gives its cause. |
  | 6. The pull | One touch only: a coin the Merchant drops rolls uphill toward the Somnolith. Nobody names it. | `prologue_glint` (step 10) | Once is uncanny; repeated it is a gimmick, and camp and road talk stay about ordinary life. |
  | 7. Every grounded Ark lights | Far off, one by one, and something answers. No one says what. | `prologue_stone_wakes` (step 12) and the demo's last card, `crawl:story/cdos-demo/last-card` | The same picture ends the free story and the first engine wake, so a demo player knows it on sight. The free product is The Last Year ([DEMO.md](DEMO.md)), so Tithe Day is not the demo's stop. |
- **Revelation:** none yet, only the questions: why does Halcyon's tech wake for this stranger, and why does the stranger
  already know where the next engine is?
- **Who carries it:** the Merchant, who asks the Commander "how many more?" at the woken stone and starts the tally;
  the Blacksmith, who knows what the Captain sold the holds for.
- **The Commander:** gains a crew, a caravan and the first engine. Has nothing else: no name anyone knows, no home that
  still stands, and a plan they will not explain.

### 2. ch05: Into the Reddenwood (the Reddenwood, stages 11-20)
- **Engine and Guardian:** under the oldest Road Builder bridge, where a forest order built its chapterhouse because the
  ground never froze; held by the Rooted Templar, grown through his own armour (met at `bloom-03`, the Guardian at
  stage 10).
- **Beats:** the road leaves the moors for an old red-leaved forest over Road Builder milestones and bridges.
  Woodcutters and charcoal burners, a market town, scholars of the Lettered House digging the ruins, a Reaping
  festival. Werewolves and flying monkeys in the trees; the Rooted Templars, a forest order that has guarded the
  chapterhouse so long it has taken root.
- **Revelation:** the Long Road is older than the Road Builders: they paved over Halcyon's road, and the waystones are
  its milestones.
- **Who carries it:** the Merchant, who knows Halcyon salvage marks and finds them under the Road Builders' carving.
- **The Commander:** knows the way east without a map, and does not know how.

### 3. ch01: Over the Pass (the Lantern Road, stages 21-30)
- **Engine and Guardian:** inside the shrine at the top of the pass, whose lamps have never needed oil; held by the Oni
  of the Pass, the mask that will not stay down (met at the climb's peak, `lanternroad-03`; the Guardian on the
  descent at stage 10).
- **Beats:** the pilgrim road climbs out of the forest; the Lantern Council's sword-schools toll it and settle disputes
  with a blade; the Arakawas at Sevenfold Gate. Oni, harpies and ronin on the stairs. When the shrine's engine wakes, a
  mural behind its lamps lights.
- **Revelation:** the mural shows Halcyon's commanders climbing this pass in procession, each carrying an orb that is
  lit. The Commander's Aura is whole where everyone else's is thin.
- **Who carries it:** the Alchemist, who reads the mural and notices the Commander's
  Aura.
- **The Commander:** recognises the procession without knowing why. Learns their Aura is not like anyone else's.

### 4. ch02: The Grounded Arks (the Arkgrave, stages 31-40)
- **Engine and Guardian:** in the engine room of an Ark that sank instead of grounding, under the deepest water; held by
  the Drowner, bloated on the warmth under the tide (`swamp-05`). The Swamp Mistress keeps her court in the hulls above
  it (`swamp-03`).
- **Beats:** wrecked hulls in a gold-hazed fen; the Fen-dark kin-circles hold their moot on a grounded Ark; eel and
  smoke, the dead given to the water. The Lich, an Ark's last captain who would not let his ship die. An Ark door opens
  for the Commander, the first door the crew could not force. Deeper in, the water rises over the drowned Arks and
  towns older than them.
- **Revelation:** Halcyon's Arks were thrown inland the night Halcyon fell. Halcyon tried to run.
- **Payoff:** the manifest from the vault (§3, Prologue hooks) explains the Commander's struck-out seat.
- **Who carries it:** the Enchantress (joins at The Arkgrave I), taught from Halcyon scraps, reads the Ark's manifest.
- **The Commander:** remembers boarding orders, and that they were not on a ship: they were ordered to the vault instead.
  The opened door is noticed: from here the Choir hunts the Commander, not only the caravan.

### 5. ch07: Into the Ember Reach (the Ember Reach, stages 41-50)
- **Engine and Guardian:** under a canyon floor of fused glass, where Cinderhall's trial-fires have burned for
  generations without wood; held by the Crystal Brute, more stone than beast, with the Captain still collecting
  (`desert-05`). The Hollow Suit walks beside the Captain mid-region (`desert-03`).
- **Beats:** red earth and red rivers through canyons of giant curved horns. The Ember's warrior kingdom, the
  Flame-Throne won by trial at Cinderhall, red-pepper bread, the argument over trading with the west or raiding it. The
  Captain has followed the road this far to sell the Choir's tithe-glass to Cinderhall's forges, guarded by a Halcyon
  war-frame with no one inside.
- **Revelation:** Halcyon built war-frames. The Hollow Suit was made to fight, and Halcyon armed itself against
  someone before it fell.
- **Who carries it:** the Blacksmith knows the Hollow Suit for Halcyon work and names the Ember's creed from the forges
  that buy the glass; the Aurasmith (joins at The Ember Reach IV), who has refined it, names what the Captain was selling.
- **The Commander:** remembers drilling with a frame like it. Sees the Captain fall for the last time, and gains
  nothing from it but the road.

### 6. ch08: Into the Ashfells (the Ashfells, stages 51-60)
- **Engine and Guardian:** in the deepest delve, where the miners stopped digging because the rock was warm enough to
  cook on; held by the Demon Lord, the oldest thing that has fed on any engine (`morrowsshadow-03`).
- **Beats:** black glass, lava rivers and ash falls; nothing can be seen coming through the smoke. Obsidian and sulphur
  miners in debt to the Choir's mines, and the Infernalists, the Ember's heretics, in exile among them. The Demon Lord
  at the bottom of the delve, falling at last.
- **Revelation:** this is what drinking from an engine makes of a thing: the Demon Lord was something smaller once,
  and fed on the leak until it became what it is. Halcyon sank the engines deep so that nothing would.
- **Who carries it:** the Enchantress, who reads the warning cut in Halcyon script over the delve's sealed door.
- **The Commander:** learns that Halcyon knew the engines could be drunk from, and buried them anyway. Begins to ask
  who else has been drinking.

### 7. ch03: Into the Hoarfrost (the Hoarfrost, stages 61-70)
- **Engine and Guardian:** between the blue arches, under ice that never freezes over it; held by the Chain Warden, who
  means to open it the Ember's way (`cave-05`). The Cyclops of the Thaw (`cave-03`) and the Chronomancer, keeping the
  Still's clocks (`still-03`), are fought on the way.
- **Beats:** colossal arches over pink-lit snow; the Wild's herding clans wintering with their herds, the great winter
  fair, milk-and-blood. The Watch's wraith knights lower their blades to the Commander and fight the crew anyway; their
  last captain gives the Anchors back to a commander of Halcyon. The Still is a white Choir dome in the snow: queues of
  Hollow, the Bulwark guarding the tanks.
- **Revelation:** the Still's tanks hold the tithe, more of it than the Lullaby needs, and the tank-house the Commander
  woke in on the moors was one of the Still's. The tithe running to the Still is what kept them alive through the
  sleep.
- **Who carries it:** the Merchant, who reads the Choir's tank ledgers like a price list; the Aurasmith reads the
  arches as taps.
- **The Commander:** gains the Anchors, and learns their life was paid for with other people's.

### 8. ch04: The Spire Stair (Halcyon, stages 71-80)
- **Engine and Guardian:** below the Cathedral's organ loft, which the Choir thinks is the organ's bellows; held by the
  Hierarch, who drinks from everything under that roof (`cathedral-03`). The Kiln Captain on the spire stair
  (`cityruins-03`) and the Herd Boss, who sells stolen light by the hour in the Underspire (`cityruins-05`), are
  fought on the way up.
- **Beats:** a city of people, not a ruin: the Underspire's guild-gangs and the Spire Market in the rain, street food,
  neon and old taps, under the dead towers of Halcyon. A dead archive wakes for a moment near the Commander. The Choir
  sings the tithe up into the organ; the Hierarch at Cathedral III, Undying while the Choir stands.
- **Revelation:** the archive shows the stopping, the feeding and the fall: the Aura in everyone is the Somnolith's.
  At the top of the spire the organ is the reservoir, and the Hierarch drinks the skim.
- **Who carries it:** the Enchantress reads the archive's script; the Hierarch, the only one who knows the whole truth,
  tells the rest in the boss introduction and wants the Commander as Halcyon's key.
- **The Commander:** sees their own face among the commanders who chose to feed the Lullaby. Learns what Halcyon did and
  that they helped do it.

### Ending: Still Here (the Convergence)
- **Beat:** the Hierarch falls, the organ breaks and the skim ends. The eighth engine wakes, and every engine answers at
  once. The council's voices each speak for their reading (the wall, the beacon, the guest) and for what they would
  keep; the Commander says nothing they have not said before. The Convergence comes, and the game shows that it has
  come, never what it is or what follows (GG-T2721). Credits.
- **The Commander:** has broken what their people built, kept the crew, and kept the plan to the end.

### 3.1 The road's people (GG-T3831)
A region's spine is five or six beats, and between them the road used to say nothing for up to nine battles. Seventeen
short scenes fill the gaps so that something happens about every third battle. Each plays once, after the stage's first
victory, in 60 to 120 words. **They are about the people who live there, not the plan:** a trade, a quarrel, a supper.
Some let a hint of the engine ahead show through ordinary life; none explains it, and nothing in them is required.

| Stage | Scene | What it is about |
|---|---|---|
| `greenvalley-07` | `greenvalley_two_brothers` | two brothers, one farmhouse, a wall down the kitchen table |
| `bloom-06` | `bloom_warm_ground` | a woodcutter's warm patch of ground (the engine under the bridge) |
| `bloom-08` | `bloom_muster_roll` | the Templars' muster roll: the same hand for three hundred years |
| `lanternroad-05` | `lanternroad_first_duel` | a sword-school student's first hour on the toll |
| `lanternroad-07` | `lanternroad_oil_seller` | thirty years of oil for lamps that burn without it |
| `swamp-07` | `swamp_tide_pole` | a child's tide pole, and the water rising faster (the Drowner) |
| `swamp-09` | `swamp_galley` | an Ark's galley laid for four hundred who never sat down |
| `desert-07` | `desert_red_bread` | red bread before business; the Blacksmith is fine |
| `desert-10` | `desert_quiet_raiders` | a rider who must vote on raiding a west she has never seen |
| `morrowsshadow-01` | `morrowsshadow_captains_plate` | the Blacksmith finds the Captain's plate on a stall: his arc closes |
| `morrowsshadow-04` | `morrowsshadow_air_bill` | a miner billed for air meets the Aurasmith who kept the books |
| `morrowsshadow-06` | `morrowsshadow_heretic_supper` | what the Infernalists' heresy was before it went wrong |
| `morrowsshadow-08` | `morrowsshadow_debt_book` | the Merchant buys forty families' debts, and a fire needs lighting |
| `cave-02` | `cave_counting_song` | a herder counts nine hundred; the Innkeeper counts boots |
| `cave-06` | `cave_queue` | a woman from the Still's queue, her colour coming back |
| `cityruins-01` | `cityruins_rain_tab` | a noodle seller whose family has kept the Commander's tab |
| `cityruins-07` | `cityruins_lamplighters` | street lamps that dim whenever the organ plays |

## 4. The crawl plan

| Crawl | Count | Key | Where it falls |
|---|---|---|---|
| Opening | 5 pages | `crawl:opening/<n>` (1 to 5) | after the first drill on a new campaign (STORY_SLICE); it tells the premise of BIBLE §27.3.5 in short pages: the ten-thousand-year orbit, a world on its Aura, Halcyon's stop and fall, the sleeper laid down with a plan, and the plan in one vague line. It does not name the Merchant or any engine. |
| Chapter | 7 | `crawl:chapter/<id>` | after the first victory on a region's last stage (§2), on the way back to Camp; each names the region ahead and says nothing the advisors say |
| Region entry | 8 | `crawl:region/<themeId>` (engine GG-T1478) | once, when a region first unlocks: on the way back to Camp after the first victory on the previous region's last stage (the Tithe Moors' with the prologue) |
| Ending | 1 | `crawl:ending` | after the first victory on The Choir's Cathedral III: the Convergence, then the credits |

The Prologue's hooks add no crawl (§3). `crawl:region/greenvalley` carries the salvage stakes and the Ladders, and the
opening pages stay as they are. The Ark lights at the engine wake are the scene `prologue_stone_wakes`, not a crawl; the
demo's version is in its own last card (`crawl:story/cdos-demo/last-card`, [DEMO.md](DEMO.md)).

A region-entry crawl is short: where the crew are, who lives there, why it is dangerous, and that an engine sleeps
somewhere ahead (`07-regions.md`). Every region's crawl shares its stop:

| Region (theme id) | Its crawl shares the stop with |
|---|---|
| The Tithe Moors (`greenvalley`) | the prologue |
| The Reddenwood (`bloom`) | `ch05` |
| The Lantern Road (`lanternroad`) | `ch01` |
| The Arkgrave (`swamp`) | `ch02` |
| The Ember Reach (`desert`) | `ch07` |
| The Ashfells (`morrowsshadow`) | `ch08` |
| The Hoarfrost (`cave`) | `ch03` |
| Halcyon (`cityruins`) | `ch04` |

**When two crawls fall at one stop, they chain into one scroll**: the chapter (or prologue) first under its own title,
then the region's crawl under the region's name, in one `StoryCrawlScreen` with one Skip. Two scrolls never play back to
back (BIBLE §27). The ending keeps its stop to itself and goes straight to the credits. A save that skipped ahead sees
only the latest chapter and the latest region's crawl, chained. The retired themes (`greenvalley2`, `cityruins2`,
`swamp2`, `desert2`, `cave2`, `still`, `cathedral`) have no region crawl.

## 5. What the art says (kept from GG-T386)

The art is read in one line: **white is hollowed, colour is alive.** The Choir's soldiers are white porcelain, white
power armour, white robes and ponchos; its halls are white domes of glowing cyan tanks; the people it has used up are
white too. Everyone who fights it wears colour: neon streetwear, hold steel and green cloaks, indigo and red on the
lantern road, the black and blue of the fen witches. The Ember wears red and black. The Somnolith hangs beside the
Moon in every sky, a little bigger in the east, and is never what a region's art is about.

Folded stages keep their own backdrop sets (`StageDef.Background`, a9d8fcb9): the region's theme art covers the rest.

| # | Region (theme id) | Stages | Art | Own sets for folded stages | Reading |
|---|---|---|---|---|---|
| 1 | The Tithe Moors (`greenvalley`) | 1-10 | grey storm moors, moss, standing stones, barrows; the first woods at the end | `free-holds` (walled hill-forts over gold grass) on `greenvalley-04`, `05` | home: Tithe on the Ladders, and the hill holds |
| 2 | The Reddenwood (`bloom`) | 11-20 | red-leaved forest and moss over Road Builder ruins; pines on the climb out | (none) | woodland on the old road |
| 3 | The Lantern Road (`lanternroad`) | 21-30 | stone stairs up night gorges, torii, paper lanterns | (none) | the pilgrim road over the passes |
| 4 | The Arkgrave (`swamp`) | 31-40 | wrecked ship hulls and masts in a gold-hazed marsh; flooded Arks deeper in | (none; the drowned-Ark stages use the Arkgrave art) | Halcyon's Arks, grounded and sinking |
| 5 | The Ember Reach (`desert`) | 41-50 | red earth, red rivers through canyons, giant curved horns of rock | (none) | the Ember's kingdom |
| 6 | The Ashfells (`morrowsshadow`) | 51-60 | cracked plains and floating rock recast as black glass, lava and ash | (none) | the miners' delves and the heretics' exile |
| 7 | The Hoarfrost (`cave`) | 61-70 | colossal blue stone arches over pink-lit snow, the chains below | `still` (white dome, cyan tanks, catwalks) on `still-01` to `03` | the clans' winter country and the Choir's tithe vault |
| 8 | Halcyon (`cityruins`) | 71-80 | ruined tech city, pink-red sky, towers and cables | `underspire` (neon night markets in the rain) on `cityruins-04`, `05`; `cathedral` (cyan organ of pipes, rose windows) on `cathedral-01` to `03` | a city of people under the spire; the organ is the reservoir |

Who is who, as drawn, is in canon (`05-factions.md`) and BIBLE §14.11 to §14.19; the region dangers and engines are in
`07-regions.md`.

## 6. Open points

- **Chapter titles** name the region each opens (§2, `campaign.json`); the ids stay.
- **The new revelations** for the Reddenwood (Halcyon's road under the Road Builders'), the Ember Reach (Halcyon's
  war-frames) and the Ashfells (what drinking an engine makes of a thing) are planner defaults (owner delegates design
  calls), chosen so that each region's beat is about Halcyon and its own people, not about the Somnolith. The Reddenwood's
  old reveal (the Somnolith's substance taking root), the Underspire's claimants to the empty spire and the Ember's
  march to drag the Somnolith down are cut.
- **The Demon Lord's foreshadow.** `cityruins-03` (the Kiln Captain) still has the Demon Lord arriving in its fourth
  wave, but the Demon Lord now falls earlier, at the end of the Ashfells. The Halcyon region ticket (GG-T2778) drops or
  replaces that wave.
- **Cast order.** The Merchant at the wake; the Blacksmith after The Tithe Moors I; the Innkeeper and the Alchemist
  after The Tithe Moors II; the Enchantress after The Arkgrave I; the Aurasmith after The Ember Reach IV (GDD chapter 9).
- **Reveals re-homed from heroes** (done in the seeds, GG-T2212; the Hierarch's boss introduction is a Prose draft for
  GG-T2218; still to write: the Blacksmith's line on the Ember creed in the Ember Reach, GG-T2214):
  the Lantern Road sage's mural (to the Alchemist), the Ember deserter's creed (to the Blacksmith), the Street engineer's
  arch (to the Aurasmith), the Innkeeper's tank (to the Merchant's ledgers; she may keep the line if the cast bible
  puts her on the council), the Fen-dark witch's archive (to the Enchantress), the Choir runaway's skim (to the
  Hierarch), the Free Holds knight's oath (to the Blacksmith), the Watch's last captain (kept as an event: handing over
  the Anchors explains nothing).
- **Camp join beats still speak of sleepers.** Several join scenes in BIBLE §25.0.1.1 predate the Commander; their
  rewrite belongs with the per-region beat tickets (GG-T2778) and the cast bible.
