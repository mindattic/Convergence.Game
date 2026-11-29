# Convergence: story outline (GG-T2203, was GG-T1319 and GG-T386)

**What this is.** The beat outline for the writer: the chapters as legs of the engine-to-engine road, which Ward-Engine
each one wakes and which Guardian holds it, what each one reveals and which advisor reveals it, what the Commander gains
or loses, and where every crawl falls. It agrees with the canon in `Data/Prose/canon/` (the premise in
`01-preamble.md`, the road table in `06-arc.md`, the regions and Ward-Engines in `07-regions.md`) and BIBLE §27.3.5 and
§27.3.6; where they ever disagree, the canon wins and this file is fixed. It is **not** story text: every word a player
reads is written and approved in Prose (BIBLE §27.2, [PROSE.md](PROSE.md)).

**The story in one paragraph.** For ten thousand years the Somnolith has circled the world, and now it is coming down.
Halcyon laid one of its commanders down to sleep with a plan for this hour, and on the Tithe Moors a Merchant who deals
in Halcyon salvage cracks the vault and finds the Commander waking. Near the Commander, Halcyon tech wakes: the Mana
Orbs fight, old doors open, and the Ward-Engines Halcyon sank under every region can be woken. The Commander's plan is
to wake them one by one, each held by its Guardian, and bring everyone to one place at one hour; what happens there
only the Commander knows. The caravan travels engine to engine, picking up the advisors who become the Commander's war
council, and the council, not the heroes, tells what the road shows: what the Somnolith is doing, what Halcyon did to
stop it, and that the Hierarch drinks the surplus of the Lullaby. The Hierarch falls, the Somnolith keeps coming, and
the postgame road runs to the last engine in Morrow's Shadow, where the player chooses how it ends.

## 1. The rules for the arc

- **The game is battles, repairs and crafting; the story is the frame.** Beats are short. A chapter is its crawl, a
  boss introduction per Guardian, one short scene when an engine wakes, and the advisor joins. Nothing else is required
  reading.
- **The road is engine to engine** (BIBLE §27.3.6). Every region holds one Ward-Engine, held by that region's Guardian,
  who is always the region's last story battle. Waking it opens the road out. The map shows the route and does nothing
  the story depends on: the player taps a node and enters the existing stage flow (`StageLauncher.Launch`), and every
  beat below hangs on a stage trigger (a first victory, a `StageStart`), never on travel.
- **Only the Commander knows the plan.** The Commander says which engine is next and never says what they are for. The
  war council argues about it at every fire (the wall, the beacon, the guest: `07-regions.md`, "When the last one
  wakes"), and no text picks one.
- **The advisors carry the story, not the heroes.** The fixed cast of caravan advisors (the vendors, collected in cast
  order: the Merchant first, then the Blacksmith; the rest of the order is the cast bible's, GG-T2209) is the war
  council, and each revelation belongs to one of them. Heroes fight, bond and bark about themselves; they do not deliver
  plot (GG-T2212 re-homes the lines that still do). Guardians and the Hierarch speak in their own boss introductions.
- **Talking to an advisor is optional.** The spine is in the crawls, the boss introductions and the engine-wake scene,
  which the carrying advisor speaks in one or two lines. Talk at Camp gives more, never anything the player needs.
- **The Commander learns what Halcyon did.** Their memory is in pieces except for the plan. Each chapter gives back a
  piece, and the pieces add up to Halcyon's choice to stop, feed and drink from the Somnolith, the Commander's own part
  in it, and why they were the one laid down.
- **Strength and target are the same thing.** Halcyon keyed its machines to its own people's mana. That is why the orbs
  fight for this party and the engines answer; it is also why the Choir hunts the Commander from the Arkgrave on, and
  why every claimant after the Hierarch wants them.
- **Tone: bittersweet** (GG-ARC, Decisions). **Keep it simple:** one revelation per region at most, one carrier each.

## 2. Chapters and triggers

Chapters follow region boundaries: each one opens one or more whole regions and wakes their engines. A chapter crawl
plays once, after the **first victory** on the last stage before its regions, on the way back to Camp (or at the next
launch, BIBLE §27). The main campaign ends at The Choir's Cathedral III with the ending crawl (trigger unchanged:
`Ending.Stage` = `cathedral-03`). The postgame runs to Morrow's Shadow and the player's chosen ending.

| Slot | Title | Plays after (stage, index) | Regions it opens (stages) | Engines it wakes |
|---|---|---|---|---|
| Prologue | Tithe Day | the new campaign, after the party pick | The Tithe Moors (1-3) | 1 |
| `ch01` | Over the Pass | The Tithe Moors III, `greenvalley-03` (3) | The Lantern Road (4-6), the Shardfall (7-9) | 2 |
| `ch02` | The Grounded Arks | The Shardfall III, `desert-03` (9) | The Arkgrave (10-12) | 1 |
| `ch03` | Where the Beams Go | The Arkgrave III, `swamp-03` (12) | The Anchor Wastes (13-15), the Still (16-18) | 2 |
| `ch04` | The Spire Stair | The Still III, `still-03` (18) | Halcyon (19-21), the Choir's Cathedral (22-24) | 2 |
| Ending | Still Here | The Choir's Cathedral III, `cathedral-03` (24) | (credits; the postgame opens) | (8 of 15 awake) |
| `ch05` | What Came Down | the ending, `cathedral-03` (24): the next arrival at Camp after the credits | The Bloom (25-27) | 1 |
| `ch06` | Claimants to the Spire | The Bloom III, `bloom-03` (27) | The Free Holds (28-29), the Underspire (30-31), the Drowned Arks (32-33) | 3 |
| `ch07` | The March on the Anchors | The Drowned Arks II, `swamp-05` (33) | Deep Shardfall (34-35), Under the Anchors (36-37) | 2 |
| `ch08` | Morrow Holds | Under the Anchors II, `cave-05` (37) | Morrow's Shadow (38-40) | 1, the last |
| Final | (one per ending) | Morrow's Shadow III, `morrowsshadow-03` (40) | (the chosen ending; credits) | (15 of 15) |

`campaign.json` `Chapters` follows this table (GG-T1480). The ids, titles and triggers are unchanged by the GG-T2203
re-cut, so saves need no SeenCrawls migration and no data changes. `ch05` sits on the Ending's stage and plays on the
next arrival at Camp (or the next stage launch) after the credits. The Final slot has no data yet: it waits on the
ending choice.

### 2.1 The engine road

Each region is one leg: waystone to waystone, then the engine, held by its Guardian (the region's last story battle).
Where each engine sleeps is in `07-regions.md`, "Ward-Engines". The advisors join in cast order; the Merchant and the
Blacksmith are the owner's (GG-T2198); the rest are today's join stages, provisional until the cast bible (GG-T2209)
sets the order.

| Region | Guardian (battle, class) | The engine wakes and | Advisor who joins here |
|---|---|---|---|
| The Tithe Moors | the Ward-Engine itself (`prologue-ward`, `ward_engine`) | the first waystone wakes with it; the road out also waits on the Captain (`greenvalley-03`) | **the Merchant**, at the wake; **the Blacksmith**, after the Captain falls (`greenvalley-03`) |
| The Lantern Road | the Oni of the Pass (`lanternroad-03`, `oni02`) | the shrine's lamps flare | the Alchemist (`lanternroad-01`, provisional) |
| The Shardfall | the Hollow Suit, beside the Captain (`desert-03`, `mechaarmor01`) | the glass plain warms | the Manasmith (`desert-02`, provisional) |
| The Arkgrave | the Swamp Mistress (`swamp-03`, `swampmistress00`) | the largest Ark's engine room lights | the Enchantress (`swamp-01`, provisional) |
| The Anchor Wastes | the Cyclops of the Thaw (`cave-03`, `cyclops02`) | the ice between the arches steams | (cast bible) |
| The Still | the Chronomancer (`still-03`, `chronomancer`) | the tanks run hot for a moment | (cast bible) |
| Halcyon | the Kiln Captain (`cityruins-03`, `ceramicknight06`) | the dead city's lights flicker once | (cast bible) |
| The Choir's Cathedral | the Hierarch (`cathedral-03`, `hierarch`) | the "bellows" under the organ stop breathing for the Choir | (cast bible) |
| The Bloom | the Rooted Templar (`bloom-03`, `templar05`) | the growth flowers all at once | (cast bible) |
| The Free Holds | the Holdwright of the Inner Wall (`greenvalley-05`, `holdwright`) | the oldest keep's cold lifts | (cast bible) |
| The Underspire | the Herd Boss (`cityruins-05`, `minotaur01`) | the Street's stolen light goes out, then comes back clean | (cast bible) |
| The Drowned Arks | the Drowner (`swamp-05`, `bloatdrowner`) | the water over the sunk Ark boils | (cast bible) |
| Deep Shardfall | the Crystal Brute, the Captain collecting (`desert-05`, `crystalbrute`) | the falling shards slow | (cast bible) |
| Under the Anchors | the Chain Warden (`cave-05`, `chainwarden`) | the chains go slack for a breath | (cast bible) |
| Morrow's Shadow | the Demon Lord (`morrowsshadow-03`, `demonlord`) | every engine answers at once | (none: the council is whole) |

## 3. The beats, chapter by chapter

Each chapter lists its engines and Guardians, its beats, the revelation, which advisor carries it, and what the
Commander gains or loses. Guardian introductions are the existing `StageStart` beats (BIBLE §27.0); the advisors' join
beats are BIBLE §25.0.1.1, and their names, voices and meetings are the cast bible's (GG-T2209), so this file names them
by role.

### Prologue: Tithe Day (the Tithe Moors)
- **Engine and Guardian:** the moors' engine under the Sleeping Stone, which guards itself: its housing unfolds and
  fights, lightning-locked (`prologue-ward`).
- **Beats** (the scripted slice, [STORY_SLICE.md](STORY_SLICE.md)): the Merchant, who buys and sells Halcyon salvage, has
  paid three moorfolk (the Knight, the Barbarian, the Cleric) to crack a vault on the moor. Slimes come in after the
  leaking mana; a tank cracks, a sleeper wakes, and the party's dead orbs light. The Merchant has found the Commander and
  decides to keep them. In the hamlet of Tithe the Captain's Tithe Collector holds a Red Mage at the toll bridge; the
  party loses, camps, learns Sunder and wins, and the Collector's white tithe wagon becomes the caravan. Only the
  Commander sees the glint on the Sleeping Stone; the engine's housing unfolds; Bolt breaks it; the engine and the first
  waystone wake together. Then the moors: the Captain gives chase and is beaten at The Tithe Moors III, and the
  Blacksmith, the Captain's forced smith, who forged the plate the party broke, walks out to the people who broke it.
- **Revelation:** none yet, only the questions: why does Halcyon's tech wake for this stranger, and why does the stranger
  already know where the next engine is?
- **Who carries it:** the Merchant, who asks the Commander "how many more?" at the woken stone and starts the tally.
- **The Commander:** gains a crew, a caravan and the first engine. Has nothing else: no name anyone knows, no home that
  still stands, and a plan they will not explain.

### ch01: Over the Pass (the Lantern Road, the Shardfall)
- **Engines and Guardians:** the shrine at the top of the pass, held by the Oni of the Pass (`lanternroad-03`); under the
  glass plain, held by the Hollow Suit beside the Captain (`desert-03`).
- **Beats:** the pilgrim road climbs out of the moors; oni and Steppin Razors on the pass. When the shrine's engine wakes,
  a mural behind its lamps lights. Over the pass the road drops into red country: horns of fallen shell, the Choir's dig
  guarded by the Captain and a Halcyon war-frame with no one inside, Ember zealots drinking the red rivers.
- **Revelation:** the oldest art shows the Moon alone, with no Somnolith; then the shell is falling, and some of what fell
  is the Somnolith's body. The Choir mines it; the Ember want the rest of it down.
- **Who carries it:** the Alchemist (joins at the shrine) reads the mural and notices the Commander's mana is whole where
  everyone else's is thin; the Blacksmith knows the Hollow Suit for Halcyon work and the shard-glass for something that
  is not stone, and names the Ember's creed from the forges that buy it.
- **The Commander:** recognises the sky on the mural without knowing why. Learns their mana is not like anyone else's.

### ch02: The Grounded Arks (the Arkgrave)
- **Engine and Guardian:** the engine room of the largest Ark, held by the Swamp Mistress, who keeps her court in its heat
  (`swamp-03`).
- **Beats:** wrecked hulls in a gold-hazed fen; the Lich, an Ark's last captain who would not let his ship die. An Ark
  door opens for the Commander, the first door the crew could not force.
- **Revelation:** Halcyon's Arks, thrown inland by the tides the night Halcyon fell. Halcyon tried to run.
- **Who carries it:** the Enchantress (joins at The Arkgrave I), taught from Halcyon scraps, reads the Ark's manifest.
- **The Commander:** remembers boarding orders, and that they were not on a ship: they were ordered to the vault instead.
  The opened door is noticed: from here the Choir hunts the Commander, not only the caravan.

### ch03: Where the Beams Go (the Anchor Wastes, the Still)
- **Engines and Guardians:** between the arches, held by the Cyclops of the Thaw (`cave-03`); under the Still's tank
  floors, held by the Chronomancer (`still-03`).
- **Beats:** colossal arches over pink-lit snow; the Watch's wraith knights lower their blades to the Commander and fight
  the crew anyway. Then the Still: queues of Hollow, the Bulwark guarding the tanks, the Chronomancer keeping its clocks.
- **Revelation:** the arches are taps, not supports; the draw is the pull. The Still's tanks hold the tithe, more of it
  than the Lullaby needs, and the tank-house the Commander woke in on the moors was one of the Still's.
- **Who carries it:** the Manasmith, who reads the woken arch; the Merchant, who reads the Choir's tank ledgers like a
  price list.
- **The Commander:** learns that the tithe running to the Still is what kept them alive through the sleep. Their life was
  paid for with other people's.

### ch04: The Spire Stair (Halcyon, the Choir's Cathedral)
- **Engines and Guardians:** at the foot of the spire stair, held by the Kiln Captain (`cityruins-03`); below the organ
  loft, held by the Hierarch (`cathedral-03`), who thinks it is the organ's bellows.
- **Beats:** the dead city under a pink sky; a dead archive wakes for a moment near the Commander. The Kiln Captain on the
  stair, with the Demon Lord's surprise arrival in its fourth wave as a foreshadow. The Choir sings the tithe up into the
  organ; the Hierarch at Cathedral III, Undying while the Choir stands.
- **Revelation:** the archive shows the stopping, the feeding and the fall: the mana in everyone is the Somnolith's. At
  the top of the spire the organ is the reservoir, and the Hierarch drinks the skim.
- **Who carries it:** the Enchantress reads the archive's script; the Hierarch, the only one who knows the whole truth,
  tells the rest in the boss introduction and wants the Commander as Halcyon's key.
- **The Commander:** sees their own face among the commanders who chose to feed the Lullaby. Learns what Halcyon did and
  that they helped do it.

### Ending: Still Here
- **Beat:** the Hierarch falls, the organ breaks and the skim ends. Eight engines are awake. The Somnolith does not fall
  (the Anchors still hold), but it hangs as low as ever and is still coming. The council asks outright what the engines
  are for, and the Commander says only "seven more". Credits; the postgame opens.
- **The Commander:** has broken what their people built, and kept the crew.

### ch05: What Came Down (the Bloom)
- **Engine and Guardian:** at the root of the growth, held by the Rooted Templar (`bloom-03`).
- **Beats:** red blossom over the Choir's broken white pillars; Redline harvesting it, the Red Seal's last wardens burning
  it, moss-golems guarding it.
- **Revelation:** where the Somnolith's substance took root, things grow. It is not only death.
- **Who carries it:** the Alchemist, whose best ingredients have always come from here.
- **The Commander:** finds something of the Somnolith that is not hungry, and the first place where their being alive
  costs no one.

### ch06: Claimants to the Spire (the Free Holds, the Underspire, the Drowned Arks)
- **Engines and Guardians:** inside the oldest keep, held by the Holdwright of the Inner Wall (`greenvalley-05`); at the
  bottom of the drains, held by the Herd Boss, who sells its light by the hour (`cityruins-05`); in an Ark that sank,
  held by the Drowner (`swamp-05`).
- **Beats:** the holds walled up and trading in the Bloom, and the Captain's last stand at the Free Holds; neon markets on
  a breaking floor and three claimants to the empty spire; the Arkgrave flooding.
- **Revelation:** everyone wants the empty spire. The Underspire's taps are driven into its engine, and the Captain is
  still collecting.
- **Who carries it:** the Blacksmith, who knows what the Captain sold the holds for; the Merchant, who hears every
  claimant ask the price of the Commander.
- **The Commander:** learns they are now the prize. Every claimant wants the key the Choir wanted.

### ch07: The March on the Anchors (Deep Shardfall, Under the Anchors)
- **Engines and Guardians:** in the settling crater, held by the Crystal Brute with the Captain still collecting
  (`desert-05`); beneath the last Anchors, held by the Chain Warden, who means to open it the Ember's way (`cave-05`).
- **Beats:** shard strikes on the old dig; the Ember host marching; under the arches, chain wardens and anchor hulks
  hauling the chains. The Watch's last captain gives the Anchors back to a commander of Halcyon.
- **Revelation:** the Ember march on the Anchors to open every tap and drag the Somnolith down.
- **Who carries it:** the Manasmith, who has refined shard for the Ember and knows what they mean to do with it.
- **The Commander:** gains the Anchors. Only Halcyon's mana can open or close them, so every ending now runs through the
  Commander.

### ch08: Morrow Holds (Morrow's Shadow)
- **Engine and Guardian:** the last engine, at the end of the road, held by the Demon Lord, the oldest thing that has fed
  on any engine (`morrowsshadow-03`).
- **Beats:** the Somnolith fills the sky, its crystals close enough to count, the Moon a small, steady disc beside it;
  floating rock over cracked plains; the Demon Lord at Morrow's Shadow III, falling under the Somnolith he called.
- **Revelation:** this is the place and the hour. Every engine is awake, the Anchors hold, and the choice is the player's.
- **Who carries it:** the whole war council, each speaking for their reading of the engines and for what they would keep.
- **The Commander:** has every piece they will get, and chooses.

### Final: the chosen ending
After the first victory on Morrow's Shadow III the player picks one ending (GG-ARC, Endings), each with its own crawl:
**keep it asleep** (the Lullaby without the skim), **cut the lines** (close every tap; the Somnolith drifts out and
everyone's mana dims), or **let it come** (stop the Lullaby; what follows stays a mystery). The plan's own words, stop it,
greet it or let it come, stay as vague at the end as at the start (§6). Every ending costs everyone, and the Commander
is the last of Halcyon's people to decide for the world.

## 4. The crawl plan

| Crawl | Count | Key | Where it falls |
|---|---|---|---|
| Opening | 5 pages | `crawl:opening/<n>` (1 to 5) | after the first drill on a new campaign (STORY_SLICE); it tells the premise of BIBLE §27.3.5 in five short pages: the ten-thousand-year orbit, a world on its mana, Halcyon's stop and fall, the sleeper laid down with a plan, and the plan in one vague line. It does not name the Merchant or any engine. |
| Chapter | 8 | `crawl:chapter/<id>` | after the first victory named in §2, on the way back to Camp; each names the engines ahead and says nothing the advisors say |
| Region entry | 15 | `crawl:region/<themeId>` (engine GG-T1478) | once, when a region first unlocks: on the way back to Camp after the first victory on the previous region's last stage (the Tithe Moors' with the prologue) |
| Ending | 1 | `crawl:ending` | after the first victory on The Choir's Cathedral III, then the credits |
| Final choice | 3 | one per ending | after the first victory on Morrow's Shadow III and the player's pick |

A region-entry crawl is short: where the crew are, what the sky shows, why it is dangerous, and that an engine sleeps
somewhere ahead (`07-regions.md`). The regions and the stop each one's crawl shares:

| Region | Its crawl shares the stop with |
|---|---|
| The Tithe Moors | the prologue |
| The Lantern Road | `ch01` |
| The Shardfall | (alone, after The Lantern Road III) |
| The Arkgrave | `ch02` |
| The Anchor Wastes | `ch03` |
| The Still | (alone, after The Anchor Wastes III) |
| Halcyon | `ch04` |
| The Choir's Cathedral | (alone, after Halcyon III) |
| The Bloom | `ch05` (after the ending) |
| The Free Holds | `ch06` |
| The Underspire | (alone, after The Free Holds II) |
| The Drowned Arks | (alone, after The Underspire II) |
| Deep Shardfall | `ch07` |
| Under the Anchors | (alone, after Deep Shardfall II) |
| Morrow's Shadow | `ch08` |

**When two crawls fall at one stop, they chain into one scroll**: the chapter (or prologue) first under its own title,
then the region's crawl under the region's name, in one `StoryCrawlScreen` with one Skip. Two scrolls never play back to
back (BIBLE §27). The ending is the exception: it keeps its stop to itself and goes straight to the credits, so `ch05`
and the Bloom's crawl wait for the next arrival at Camp. A save that skipped ahead sees only the latest chapter and the
latest region's crawl, chained.

## 5. What the art says (kept from GG-T386)

The art is read in one line: **white is hollowed, colour is alive.** The Choir's soldiers are white porcelain, white
power armour, white robes and ponchos; its halls are white domes of glowing cyan tanks; the people it has used up are
white too. Everyone who fights it wears colour: neon streetwear, hold steel and green cloaks, indigo and red on the
lantern road, the black and blue of the fen witches. The Ember wears red and black. Where the white has fallen, red
blossom grows over its pillars. The Somnolith beside the Moon grows region by region until it fills the sky.

| # | Region (theme id) | Stages | Art | Reading |
|---|---|---|---|---|
| 1 | The Tithe Moors (`greenvalley`) | 1-3 | grey storm moors, moss, standing stones | home: the holds and the hamlet of Tithe, where the tithe is taken |
| 2 | The Lantern Road (`lanternroad`) | 4-6 | stone stairs up night gorges, torii, paper lanterns | the pilgrim road out of the moors |
| 3 | The Shardfall (`desert`) | 7-9 | red earth, rivers of red, giant curved horns rising from the ground | where the shell came down; the Ember's land |
| 4 | The Arkgrave (`swamp`) | 10-12 | wrecked ship hulls and masts in a gold-hazed marsh | Halcyon's Arks, grounded |
| 5 | The Anchor Wastes (`cave`) | 13-15 | colossal blue stone arches over pink-lit snow | the Anchors, Halcyon's taps |
| 6 | The Still (`still`) | 16-18 | white dome, cyan tanks, the sky in the oculus, catwalks | the Choir's tithe vault, which kept the Commander's tank alive |
| 7 | Halcyon (`cityruins`) | 19-21 | ruined tech city, pink-red sky, towers and cables | Halcyon's dead city under the spire |
| 8 | The Choir's Cathedral (`cathedral`) | 22-24 | cyan organ of pipes, rose windows | the top of the spire; the organ is the reservoir |
| 9 | The Bloom (`bloom`) | 25-27 | red blossom and moss over broken white pillars | where the Somnolith's substance took root |
| 10 | The Free Holds (`greenvalley2`) | 28-29 | walled hill-forts over gold grass | the holds, walled up and trading |
| 11 | The Underspire (`cityruins2`) | 30-31 | neon night markets in the rain, the white spire behind cables | the Street's home under the spire |
| 12 | The Drowned Arks (`swamp2`) | 32-33 | Arkgrave art | the Arkgrave flooding |
| 13 | Deep Shardfall (`desert2`) | 34-35 | Shardfall art | the shell breaking, shards still falling |
| 14 | Under the Anchors (`cave2`) | 36-37 | Anchor Wastes art | beneath the arches, the chains |
| 15 | Morrow's Shadow (`morrowsshadow`) | 38-40 | the Somnolith filling the sky over cracked plains, floating rock | the last engine, where the Anchors hold last |

Who is who, as drawn, is in canon (`05-factions.md`) and BIBLE §14.11 to §14.19; the region dangers and engines are in
`07-regions.md`.

## 6. Open points

- **The endings and the plan's three words.** The plan says stop it, greet it or let it come (BIBLE §27.3.5); the
  canon endings are keep it asleep, cut the lines and let it come. Default, awaiting owner: the endings stay as they
  are, and the final scene lets each council member's reading (wall, beacon, guest) speak for one of them, so the plan
  is never explained.
- **The cast order past the Blacksmith** and the Innkeeper's place (council member or keeper only) are the cast bible's
  (GG-T2209). The advisor joins in §2.1 marked provisional follow today's data; regions marked "(cast bible)" get an
  advisor only if the cast bible adds one. The Merchant's join moves from The Tithe Moors I
  (`greenvalley_road_merchant`) to the prologue's wake; the scene and unlock tasks make that change.
- **Reveals re-homed from heroes in this re-cut** (done in the seeds, GG-T2212; the Hierarch's boss introduction is a
  Prose draft for GG-T2218; still to write: the Blacksmith's line on the Ember creed in the Shardfall, GG-T2214): the Lantern Road sage's mural (to the
  Alchemist), the Ember deserter's creed (to the Blacksmith) and march (to the Manasmith), the Fen-dark among the
  wrecks (cut), the Street engineer's arch (to the Manasmith), the Innkeeper's tank (to the Merchant's ledgers; she may
  keep the line if the cast bible puts her on the council), the Fen-dark witch's archive (to the Enchantress), the Choir
  runaway's skim (to the Hierarch), the Herald and the Wild's Bloom (to the Alchemist), the Free Holds knight's oath (to
  the Blacksmith), the Street runner's taps (folded into the Underspire's engine), the Watch's last captain (kept as an
  event: handing over the Anchors explains nothing).
- **Camp join beats still speak of sleepers.** Several join scenes in BIBLE §25.0.1.1 predate the Commander; their
  rewrite belongs with the region beat tasks (GG-T1503 main regions, GG-T1507 postgame) and the cast bible.
