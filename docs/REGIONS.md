# The regions: eight biomes, one road

Status: **Adopted design**, owner direction 2026-12-09 (GG-T2728; this table is task GG-T2774). It replaces the
15-region list (9 main + 6 postgame) of STORY_OUTLINE and BIBLE §34.2. Later tasks build it: campaign.json
(GG-T2775), the story docs and BIBLE §34 (GG-T2776), the Prose names (GG-T2777) and the per-region tickets
(GG-T2778).

## The rules this table follows

1. **A region is a biome.** Eight regions, eight different biomes; no two share one. The biome drives backdrop,
   enemies, materials, settlements, food and music.
2. **One journey that flows.** The caravan goes east along the Long Road (`08-world.md`). Each region's last two
   stages already show the next biome (backdrop plates, one or two of the next region's enemies, its materials); the
   next region's first two stages still carry a little of the last. The scrolling backdrop (GG-T2612/GG-T2613) blends
   across the boundary.
3. **Exactly 10 battle stages per region, each 5 hand-crafted waves.** Story beats and settlements sit between them.
   Camp milestones after stages 5 and 10, plus the free camp on entering a region (BIBLE §34.3).
4. **Places are places.** No region, stage, settlement or landmark is named for the Somnolith or its shards, and later
   regions are not more about the Somnolith than early ones. It hangs in every region's sky alike (bigger as the
   road goes east, as the main story's tension rises); each place has its own people, trade and quarrels.
5. **No weak regions.** Each has its own look, culture, enemy mix, Guardian, settlement and story beat. Where two old
   regions repeated each other, the stronger art, enemies and beats of both went into one.
6. **One ending.** No postgame: the six postgame regions are folded in, and the last region ends in the Convergence
   (GG-T2721).
7. **Level band:** about +5 levels over each region's 10 stages; the game ends near level 40.
   Every campaign stage in stages.json carries an explicit `LevelOverride` = region start + (list position / 2), so a
   region climbs its band two stages per level, e.g. 1,1,2,2,3,3,4,4,5,5 (GG-T2915); `Progression.RecommendedLevel(index)` is not used.
8. **Stage ids are stable** (ids are not names). Every existing stage id is kept and placed in a region below, out of
   numeric order where needed; new stages continue each theme's numbering. Names come from Prose (GG-T2716).

**How a region is walked (GG-T2825).** The stages below are the big stops of the region's travel road: a scrolling list of
spaces with 3 to 6 small spaces (treasure, gather, grind, side quest, a set-piece battle, ambushes) between one stage or
settlement and the next. The road adds no stage and no level; it is generated from the region id. Its per-biome place
icons (`RegionRoad.TerrainsOf`) follow each region's terrain below. Rules: [BIBLE section 34.10](BIBLE.md#3410-the-travel-road).

## The table

| # | Biome | Region (theme id) | Levels | Folded in | Stage ids, in list order (new ids in *italics*) |
|---|---|---|---|---|---|
| 1 | Moorland | **The Tithe Moors** (`greenvalley`) | 1-5 | The Free Holds (`greenvalley2`) | greenvalley-01, 02, 03, 04, 05, *06, 07, 08, 09, 10* |
| 2 | Forest | **The Reddenwood** (`bloom`), was the Bloom | 6-10 | (none) | bloom-01, 02, *04, 05, 06, 07*, 03, *08, 09, 10* |
| 3 | Mountains | **The Lantern Road** (`lanternroad`) | 11-15 | (none) | lanternroad-01, 02, *04, 05, 06, 07, 08*, 03, *09, 10* |
| 4 | Fen and river | **The Arkgrave** (`swamp`) | 16-20 | The Drowned Arks (`swamp2`) | swamp-01, 02, *06, 07*, 03, *08, 09*, 04, *10*, 05 |
| 5 | Desert and canyon | **The Ember Reach** (`desert`), was the Shardfall | 21-25 | Deep Shardfall (`desert2`) | desert-01, 02, *06, 07*, 03, *08, 09*, 04, *10*, 05 |
| 6 | Volcanic | **The Ashfells** (`morrowsshadow`), was Morrow's Shadow | 26-30 | (none) | morrowsshadow-01, 02, *04, 05, 06, 07, 08, 09, 10*, 03 |
| 7 | Tundra | **The Hoarfrost** (`cave`), was the Anchor Wastes | 31-35 | Under the Anchors (`cave2`), the Still (`still`) | cave-01, 02, 03, still-01, 02, 03, *cave-06*, cave-04, *cave-07*, cave-05 |
| 8 | City | **Halcyon** (`cityruins`) | 36-40 | The Underspire (`cityruins2`), the Choir's Cathedral (`cathedral`) | cityruins-01, 02, 03, 04, 05, *06, 07*, cathedral-01, 02, 03 |

40 existing stage ids are kept (all of them) and 40 new ones are added: 80 stages in all. The seven folded theme ids
(`greenvalley2`, `cityruins2`, `swamp2`, `desert2`, `cave2`, `still`, `cathedral`) retire as themes; their stage ids
live on in the region named above. Region names in bold were adopted in GG-T2777 (see Renames); the theme ids stay.

**Why this order.** It is the Long Road east as `08-world.md` draws it (west: moors and holds; middle: gorge, river
and fen; east: red desert, cold wastes, Halcyon). The Bloom moves from last to second because, as a red-blossom forest
over Road Builder ruins, it is the natural woodland between the moors and the passes, and it stops being "where the
Somnolith took root". Morrow's Shadow moves from the end of the road into the middle of the east, as volcanic
country between the desert and the snow. The road ends in a city of people, not in a wasteland under the Somnolith.

**Why eight.** Eight biomes cover the art the game already has (every region keeps its best backdrop) with no two
alike. Coast and jungle were considered and left out: no art exists for them and the road does not touch the northern
sea; the Grey Isles and the Sunward Kingdoms stay off-map (`08-world.md`).

## Region by region

### 1. The Tithe Moors: moorland (levels 1-5)
- **From / to:** the start (the vault at the moors' western edge) / the Reddenwood.
- **Look:** grey storm moors, moss, standing stones, barrows; then the Free Holds' walled hill-forts over gold grass.
- **Culture:** sheep country and the hill holds: Choir tithe lands, cairn burials, mutton and barley ale, the Free
  Holds' succession quarrel (House Marrow, Drennick, Tallow).
- **Enemies:** wolves, bats, slimes, goblin thugs, barrow undead, the Choir's soldiers and the Captain.
- **Guardian (stage 10):** the Holdwright of the Inner Wall (`holdwright`, from `greenvalley-05`'s band); the
  Captain stays the story battle at `greenvalley-03`. The prologue's Ward-Engine fight is unchanged.
- **Settlements:** Tithe (village, the Ashbys' inn); Harrowmere (the High Seat's lake fortress, after stage 5).
- **Transition out:** stages 8-10 reach the first woods; birch and red-leafed thicket on the backdrop, the first
  tree golem.

### 2. The Reddenwood: forest (levels 6-10), was the Bloom
- **From / to:** the Tithe Moors / the Lantern Road.
- **Look:** the Bloom's red blossom and moss over broken white pillars, recast as an old red-leaved forest grown over
  Road Builder ruins (milestones, bridges). The blossom is the forest's own, not the Somnolith's.
- **Culture:** woodcutters, charcoal burners and the Road Builders' ruins; scholars of the Lettered House dig here;
  forest festivals at Reaping.
- **Enemies:** tree golems, werewolves, flying monkeys, phantoms and the Rooted Templars of a forest order.
- **Guardian (stage 10):** the Rooted Templar (`templar05`, from `bloom-03`, which becomes the mid-region boss at
  stage 7; on stage 10 he fights beside the Heartwood Colossus, `heartwoodcolossus`).
- **Settlement:** Blackwick, the charcoal-burners' market town (after stage 5; *wick* is an old word for a village, black for the charcoal).
- **Transition:** stages 1-2 still have moor clearings and wolves; stages 8-10 climb, pines replace the red trees and
  the first harpies and stone stairs appear.

### 3. The Lantern Road: mountains (levels 11-15)
- **From / to:** the Reddenwood / the Arkgrave.
- **Look:** stone stairs up night gorges, torii, paper lanterns, the high passes.
- **Culture:** the Lantern Council's sword-schools and shrines; tolls; rice and pickles; ash kept in lanterns; the
  Arakawas at Sevenfold Gate.
- **Enemies:** oni, harpies, mountain trolls, minotaurs, cyclopes, the sword-school ronin.
- **Guardian (stage 10):** the Oni of the Pass (`oni02`, from `lanternroad-03`, which moves to stage 8 as the climb's
  peak; stage 10 is the descent's Guardian battle).
- **Settlement:** Sevenfold Gate, the pass town (after stage 5).
- **Transition:** stages 1-2 still in red-leaved foothills; stages 9-10 come down the far side into mist, reeds and
  the river; the first frogs and marsh shamblers.

### 4. The Arkgrave: fen and river (levels 16-20)
- **From / to:** the Lantern Road / the Ember Reach.
- **Look:** wrecked Halcyon ship hulls and masts in a gold-hazed marsh; deeper in, the flooded Arks (the old Drowned
  Arks art and enemies) and sunken towns older than the Arks.
- **Culture:** the Fen-dark kin-circles and their moot-grounds on grounded Arks; eel and smoke; the dead given to the
  water; who may take a runaway in.
- **Enemies:** frogs, marsh shamblers, lurkers, hags, ghosts, slimes, the fen witches.
- **Guardians:** the Swamp Mistress (`swampmistress00`, `swamp-03`) mid-region; the Drowner (`bloatdrowner`,
  `swamp-05`) is the stage-10 Guardian.
- **Settlement:** Keelmoot, the Fen-dark moot-ground on a grounded Ark's keel (after stage 5).
- **Transition:** stages 1-2 still have gorge rock and a lantern shrine; stages 8-10 the fen drains into salt flats
  and red mud; the first scorpions.

### 5. The Ember Reach: desert and canyon (levels 21-25), was the Shardfall
- **From / to:** the Arkgrave / the Ashfells.
- **Look:** red earth, red rivers through canyons, the giant curved horns of rock (a fallen shell's ribs are one
  landmark among the canyons, not the region's name).
- **Culture:** the Ember's warrior kingdom; the Flame-Throne won by trial at Cinderhall; red-pepper bread; whether to
  trade with the west or raid it.
- **Enemies:** sand maws, scorpions, skelepedes, steppin' razors, the Hollow Suit (mech armour), crystal brutes.
- **Guardians:** the Hollow Suit beside the Captain (`mechaarmor01`, `desert-03`) mid-region; the Crystal Brute
  (`crystalbrute`, `desert-05`) is the stage-10 Guardian.
- **Settlement:** Cinderhall, by the red rivers.
- **Transition:** stages 1-2 still have reeds and frogs on the river; stages 8-10 the canyons blacken, the ground
  steams, the first hellspawn.

### 6. The Ashfells: volcanic (levels 26-30), was Morrow's Shadow
- **From / to:** the Ember Reach / the Hoarfrost.
- **Look:** Morrow's Shadow's cracked plains and floating rock, recast as a volcanic highland: black glass, lava
  rivers, ash falls, fumaroles. Its `morrows-dark` rule becomes ash-smoke (foes beyond two tiles hidden).
- **Culture:** obsidian and sulphur miners (the Halders' kin, in debt to the Choir's mines); the Infernalists, the
  Ember's heretics, live here in exile.
- **Enemies:** hellspawn, infernalists, reapers, wraith knights, void sentinels, cultists.
- **Guardian (stage 10):** the Demon Lord (`demonlord`, `morrowsshadow-03`, moved to the region's last slot).
- **Settlement:** Glassdelve, the miners' delve town cut into the black glass (after stage 5).
- **Transition:** stages 1-2 still red canyon and scorpions; stages 9-10 snow on the high flanks, steam off ice; the
  first yetis.

### 7. The Hoarfrost: tundra (levels 31-35), was the Anchor Wastes
- **From / to:** the Ashfells / Halcyon.
- **Look:** colossal blue stone arches over pink-lit snow (the Anchors are Halcyon's ruins, one landmark, not the
  region's name); below them the chains (Under the Anchors); the Still is a white Choir dome in the snow.
- **Culture:** the Wild's herding clans wintering with their herds; the great winter fair; milk-and-blood; the Choir's
  tithe vault at the Still.
- **Enemies:** yetis, ice maulers, cyclopes, werewolves, the Ember's chain wardens and anchor hulks; the Still's
  Choir guards.
- **Guardians:** the Cyclops of the Thaw (`cyclops02`, `cave-03`) and the Chronomancer (`chronomancer`, `still-03`)
  mid-region; the Chain Warden (`chainwarden`, `cave-05`) is the stage-10 Guardian.
- **Settlement:** Whitefold, the clans' winter fair camp, where the Hearthnight fair is held (after stage 5).
- **Transition:** stages 1-2 still have fumaroles and ash on the snow; stages 9-10 the thaw, rain, and the first lit
  towers of Halcyon; the first tech gremlins.

### 8. Halcyon: city (levels 36-40), the end of the road
- **From / to:** the Hoarfrost / the Convergence (the one ending, GG-T2721).
- **Look:** the dead tech city under a pink-red sky, towers and cables; the Underspire's neon night markets in the
  rain; up the white spire to the Choir's Cathedral (cyan organ of pipes, rose windows).
- **Culture:** the Underspire's guild-gangs and the Spire Market; street food, neon and old taps; the Choir's seat at
  the top of the spire.
- **Enemies:** cyber zombies, gangers, tech gremlins, mannequins, heavy troopers, purple prototypes, ceramic knights,
  minotaurs (the Herd), Choir templars and cultists.
- **Guardians:** the Kiln Captain (`ceramicknight06`, `cityruins-03`) and the Herd Boss (`minotaur01`, `cityruins-05`)
  mid-region; the Hierarch (`hierarch`, `cathedral-03`) is the last battle, after which the Convergence plays.
- **Settlement:** the Spire Market in the Underspire.
- **Transition in:** stages 1-2 still have snow in the streets and yetis in the outskirts.

## Renames (GG-T2777)

Status: **adopted** means the stage and chapter names (GG-T2777), seed texts (GG-T2895) and docs, tests and dialogue
trees (GG-T2995, GG-T2996) use the new name; the Prose-applied texts carrying it are **drafted** in Prose as batch
GG-T2777 and wait on the owner's approval (the chapter crawl bodies are GG-T2994). Theme, backdrop-set and music ids
(`desert`, `shardfall`, `anchor-wastes`, `morrows-shadow`, `shardfall-00`, `anchor-pulse-00`) stay as ids.

| Was | Becomes | Why | Status |
|---|---|---|---|
| The Shardfall | **The Ember Reach** | named for the Somnolith's shards; the Ember's homeland is its identity | adopted; Prose-applied texts drafted |
| Deep Shardfall | folded into the Ember Reach | named for the shards | adopted ("the deep Ember Reach") |
| The Anchor Wastes | **The Hoarfrost** | named for Halcyon's Somnolith anchors; the cold is its identity | adopted; Prose-applied texts drafted |
| Under the Anchors | folded into the Hoarfrost | named for the anchors | adopted (stage names); the Anchors stay a landmark |
| Morrow's Shadow | **The Ashfells** | named for the Somnolith's shadow; the volcanoes are its identity | adopted; Prose-applied texts drafted (rule Morrow's Dark: GG-T2994) |
| The Bloom | **The Reddenwood** | "where the Somnolith's substance took root"; now a forest in its own right | adopted; "Bloom-touched" stays |
| The Drowned Arks | folded into the Arkgrave | a repeat of the Arkgrave | adopted; the drowned Arks stay a landmark in the Arkgrave |
| The Free Holds | folded into the Tithe Moors | the hill holds are the moors' own country | adopted (stage names); the Free Holds stay a landmark |
| The Underspire | folded into Halcyon | the city's under-streets | adopted (stage names); the Underspire stays a landmark |
| The Still, the Choir's Cathedral | folded into the Hoarfrost and Halcyon as landmarks | interiors, not biomes | adopted (stage names); both stay landmarks |

Kept as they are: the Tithe Moors, the Lantern Road, the Arkgrave (Halcyon's grounded ships, not the Somnolith) and
Halcyon (the old empire's city). Every stage, settlement and landmark name is checked against the same rule in
GG-T2777; any that names the Somnolith or its shards is renamed there.

## Chapters

One chapter per region boundary: a chapter crawl plays after each of regions 1-7's last stage and opens the next
region (seven crawls; the `Chapters` list re-points in GG-T2775). After region 8's last stage (`cathedral-03`) comes
the Convergence.
