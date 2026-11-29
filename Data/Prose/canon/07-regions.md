**Why the road gets harder.** The campaign has two dials that turn together. The first is **distance**: every stage is one level past the one before, and each region adds something the party has not met. The second is **the Somnolith**: its apparent size rises region by region while the Moon stays the same, and what lives under it changes with it. This entry gives each of the 15 regions its reason for the danger it holds, tied to its region rule, its sky step and its monsters.

*Naming flag (GG-T1307, for the owner canon approval GG-T1340):* the owner's brief says "Manalift". Canon has **the Somnolith**, and this entry reads it that way (the open decision in GG-ARC, "Manalift is read as the Somnolith").

## Three reasons, applied everywhere

1. **Closer means thinner, and thinner means stranger.** The nearer the Somnolith hangs, the harder it draws mana home (the blanking, GG-WHY-NOW 5). Near its first spoor the foes are ordinary creatures under strain; further in they are the Hollow, then what fell with the shell, then things that thrive in the dark.
2. **Further means older damage.** The road runs from the Choir's tithe moors, through Halcyon's ruins and the Anchors, to the last place the Anchors hold. Each stage is closer to what Halcyon built, overdrew and lost, so the machinery is bigger and angrier.
3. **The board learns the sky.** From the Free Holds on, the floor itself obeys the region: barricades, cracks, flood, shard strikes, anchor heave, darkness. Danger stops being only "more foes" and becomes "read the timeline or lose a tile".

## The 15 regions, in the order of the road

Levels are the recommended level (a stage's place on the road plus one; the postgame regions fix theirs). Sky is the Somnolith's apparent height as a fraction of the screen (`sky.json`); the Moon is 0.085 everywhere. A region rule marked "stage" applies only to that stage; the rest apply to the whole region.

| Region | Levels | Sky | Region rule | Main monsters | Why it is this dangerous |
|---|---|---|---|---|---|
| **The Tithe Moors** | 1-3 | 0.10 | `slimetrail` (stage II): slimes lay a slowing trail | slimes, wolves, frogs, goblin thugs, soldiers, the Captain | The Somnolith is a speck, so the dangers are ordinary: hungry creatures and the Captain's men. The one rule teaches that a monster can change the floor, and that fire answers it. |
| **The Lantern Road** | 4-6 | 0.12 | none | oni, bats, wolves, steppin razor gangers, flying monkeys | The first climb out of the moors. Foes arrive faster and from the side (bats, monkeys, razors), so the party learns to read the timeline before it is asked to read the floor. The sky has barely moved, so the danger is distance, not mana. |
| **The Shardfall** | 7-9 | 0.14 | `firetrail` (stage III): Ember hellspawn leave burning tiles | scorpions, vultures, sandmaws, mecha armour, tech gremlins, infernalists | The first great pieces of the shell came down here, so things fell with them (sandmaws) and the Ember came to feed the fire. Burning ground is the first hazard that punishes standing still. |
| **The Arkgrave** | 10-12 | 0.16 | none | lurkers, marsh shamblers, frogs, toads, tree golems, a lich | Halcyon's ships, thrown inland, rot in the fen. The foes are the fen's own and the dead it has kept, and the danger is attrition in the wet, until the postgame floods it. |
| **The Anchor Wastes** | 13-15 | 0.18 | `icetrail` (stage II), `crackingfloor` (stage III) | goblin thugs, skelepedes, cyclopes, mountain trolls, yetis, ice maulers, the Watch's wraith knights, a void sentinel | The arches are taps, and the draw is the pull. The Watch still holds its posts and the cold breeds its own. Ice slips, and the cracking floor teaches that the ground is a resource that runs out. |
| **The Still** | 16-18 | 0.20 | `landmines` (stage III): Bulwark gunners bury mines | the Hollow, Bulwark heavy troopers, cyber-zombies, cultists | The Choir's tithe vault under the oculus that frames the Somnolith. The foes are the Hollow and Halcyon's failures, and the Bulwark fights with ordnance, so a step can be the wrong step. |
| **Halcyon** | 19-21 | 0.23 | none | the Hollow, ghosts, phantoms, mocking echoes, Templars, cyber-zombies, tech gremlins, minotaurs | The dead city under a pink sky. Mana is thinnest here, so the monsters have the least of their own, and mocking echoes turn the party's own moves back on it. |
| **The Choir's Cathedral** | 22-24 | 0.26 | `crackingfloor` (stage II) | cultists, cyber-zombies, heavy troopers, Kiln Guard ceramic knights, Templars | The organ is the reservoir and the Hierarch drinks from it. The Choir's whole force fights here, on a floor that gives way. |
| **The Bloom** | 25-27 | 0.30 | none | gangers, heavy troopers, tree golems, Templars | Where the Somnolith's substance took root. Growth, not blankness: the Choir's armour and the Street caught in ground that is alive. The sky is a third larger than at Halcyon, and the foes arrive in the numbers of a place that has been left alone. |
| **The Free Holds** | 28-29 | 0.34 | `holds-barricades`: every wave throws up four walls | hold wrights, marksmen, rams, soldiers, the Captain | The Holds are besieged. Barricades split pincer lines, so the party's best tool is taken from it and must be won back by breaking walls under fire. |
| **The Underspire** | 30-31 | 0.38 | `crackingfloor` | spire burrowers, pit lurkers, spire shovers, gangers, minotaurs, cultists, harpies | The neon city still draws on Halcyon's taps, so it keeps the Somnolith coming. Its foes dig and shove, and the floor they work on gives out. |
| **The Drowned Arks** | 32-33 | 0.42 | `rising-tide`: three rows flood on the timeline | storm callers, tide striders, bloat drowners, hags, ironbark golems, lurkers | The Arkgrave again, with the water coming up. The danger is the clock: wet units are slowed and shocked, and the board shrinks every wave. |
| **Deep Shardfall** | 34-35 | 0.46 | `shardfall-strikes`: a 40-damage strike lands on the timeline | shard callers, crystal brutes, shard skitterers, the Captain, scorpions, sandmaws | The shell is breaking here. Pieces fall on friend and foe alike, so danger is something the party must read and can also use. |
| **Under the Anchors** | 36-37 | 0.50 | `anchor-pull`: a heave drags every unit within three tiles one tile in | chain wardens, hook throwers, anchor hulks, ice maulers, the Watch | The Ember march on the Anchors to open every tap. The field itself moves the pieces, so pincers close or break by the heave, not by the heroes. |
| **Morrow's Shadow** | 38-40 | 0.78 | `morrows-dark`: foes more than two tiles from a hero are hidden | void sentinels, dusk stalkers, lamp snuffers, gloom menders, dusk mimics, hellspawn, infernalists, werewolves | The Somnolith fills the sky and its crystals can be counted. Every earlier danger is at its peak and nothing can be seen coming. |

## How the three lines meet

- **Rules climb with the sky.** The first region rules are one monster's trick (slime, fire, ice, mines). The postgame rules belong to the region, not the foe: siege, crack, tide, strike, heave, dark. The last has the biggest sky and the biggest change to what the party can see.
- **Monster families climb with the sky.** Natural creatures dominate until the Arkgrave, the Hollow and Halcyon's failures from the Still to the Cathedral, then the shell's fallen and the Ember at their most numerous, ending in the things that live in the dark.
- **The sky never lies about it.** A player who looks up sees the same Moon and a bigger Somnolith, so the danger is one they were shown, not one that was sprung. The Anchors hold in Morrow's Shadow, and the final choice belongs to the player (GG-ARC).

## Ward-Engines

*(GG-T2202, owner 2026-11-29, epic GG-T2198; BIBLE §27.3.6. Folds in the parked Wards / Mana Stones idea, GG-T2193: the "Wards" are the Ward-Engines.)* Halcyon left one Ward-Engine in every region it ruled: a machine the size of a hill, sunk into the land so long ago that people have built shrines, keeps and churches on top of it without knowing. Waking them one by one, before the Convergence, is the plan the Commander was laid down to carry out (GG-PREAMBLE). The caravan's road runs engine to engine.

- **The heart of a region.** A region's Mana Waystones are the engine's outlying stones and run on what it holds, the way lamps run on a mill. The road through a region goes waystone to waystone and ends at its engine, and the road out of the region opens only once the engine is awake.
- **Held by a Guardian.** A sleeping engine leaks far more mana than any waystone, and for ten thousand years something has grown fat on it. That is the region's **Guardian**, and it is the region's boss: always the last story battle of the region, never a library fight. Most Guardians are monsters swollen on the leak. A few are people who found the engine first and fed on it until they became something like one. The waystones' smaller guardians (below) are only what drifted in after.
- **The Tithe Moors are the exception.** Halcyon put its first engine a short walk from the sleeper's vault, so the Commander's first step would be sure, and gave it no need of a keeper: when anything comes near, its own housing unfolds and fights. On the moors the engine **is** its Guardian. The prologue's last battle, *The Sleeping Stone*, is that housing, and it can be hurt only by lightning, the one element Halcyon keyed it to. Beating it wakes the moors' engine and its first waystone together. The Captain at the end of the moors is the story's pursuer, not a Guardian, and the moors' road out waits on him as well.
- **What the Anchors and waystones do, and what the engines don't.** The Anchors hold the Somnolith up. The waystones slow its fall. The engines do neither, as far as anyone can tell. A woken engine hums, warms the ground for a mile and lights the whole region's waystones a shade brighter, and that is all it does until the last one wakes. That is the trouble.

| Region | Where its engine sleeps | Its Guardian | Battle |
|---|---|---|---|
| **The Tithe Moors** | Under the standing stones a short walk from the vault. Locals call the hill the Sleeping Stone. | **The Ward-Engine** itself, its housing unfolded and lightning-locked | `prologue-ward`, `ward_engine` |
| **The Lantern Road** | Inside the shrine at the top of the pass. Its lamps have never needed oil. | **The Oni of the Pass**, the mask that will not stay down | `lanternroad-03`, `oni02` |
| **The Shardfall** | Under the glass plain where the first great pieces of the shell came down, squarely on top of it. | **The Hollow Suit**, a Halcyon war-frame with no one inside, walking on shard-glass beside the Captain | `desert-03`, `mechaarmor01` |
| **The Arkgrave** | In the engine room of the largest Ark, still warm. | **The Swamp Mistress**, who keeps her court in the heat it gives off | `swamp-03`, `swampmistress00` |
| **The Anchor Wastes** | Between the arches, under ice that never freezes over it. | **The Cyclops of the Thaw**, denned in the one warm place for a hundred miles | `cave-03`, `cyclops02` |
| **The Still** | Under the tank floors. The Choir's tanks run warm on it. | **The Chronomancer**, keeper of the tanks, more machine than priest now | `still-03`, `chronomancer` |
| **Halcyon** | At the foot of the spire stair, under the dead city. | **The Kiln Captain**, who holds the stair and has never been told why | `cityruins-03`, `ceramicknight06` |
| **The Choir's Cathedral** | Below the organ loft. The Choir thinks it is the organ's bellows. | **The Hierarch**, who drinks from everything under that roof | `cathedral-03`, `hierarch` |
| **The Bloom** | At the root of the growth. The Bloom took hold here first. | **The Rooted Templar**, grown through his own armour | `bloom-03`, `templar05` |
| **The Free Holds** | Inside the oldest keep. The Holds walled it in because it kept the siege-cold off. | **The Holdwright of the Inner Wall**, who will open that wall for no one | `greenvalley-05`, `holdwright` |
| **The Underspire** | At the bottom of the drains, with the Street's taps driven into it. | **The Herd Boss**, who sells its light by the hour | `cityruins-05`, `minotaur01` |
| **The Drowned Arks** | In an Ark that sank instead of grounding, under the rising water. | **The Drowner**, bloated on the warmth under the tide | `swamp-05`, `bloatdrowner` |
| **Deep Shardfall** | Where the shell is breaking worst, in a crater still settling. | **The Crystal Brute**, more shell than beast, with the Captain still collecting | `desert-05`, `crystalbrute` |
| **Under the Anchors** | Beneath the last Anchors. | **The Chain Warden**, who means to open it the Ember's way | `cave-05`, `chainwarden` |
| **Morrow's Shadow** | At the end of the road, under a sky that is all Somnolith. | **The Demon Lord**, the oldest thing that has fed on any engine | `morrowsshadow-03`, `demonlord` |

### When the last one wakes

The Commander has never said, and the war council argues it at every fire. The Blacksmith says a ward is a wall: wake them all and they push the thing back up where Halcyon left it, for another ten thousand years. The Alchemist says they are a beacon: the Somnolith will come down whatever anyone does, and the engines choose *where*, so it lands in one place and not on everyone. The Enchantress, who reads Halcyon's old script, points out that its word for *ward* also means a guest in your keeping, and asks what kind of house lights every lamp at once. The Merchant keeps the tally, and notes only that nobody has stopped walking. All three readings fit what Halcyon left, and the story never picks one.

## Mana Waystones

*(GG-T1663, owner 2026-11-27, epic GG-T1652; BIBLE §28.8.)* Halcyon laid its roads with Mana Waystones: machines that slow the Somnolith's descent, keyed, like everything Halcyon built, to its own people's mana. They have been dormant since Halcyon fell. **Only the Commander sees them and wakes them** (GG-ARC); to everyone else there is nothing there, and nobody else's maps have them. A dormant stone shows only as a faint glint the Commander notices once the fog near it lifts. **Amended 2026-11-29 (GG-T2202):** a region's waystones are its Ward-Engine's outlying stones and run on it (above).

- **Guarded by what the mana drew.** A dormant stone still leaks a little mana, so something has always settled around it: beasts drawn to it, or the Choir's and the claimants' forces holding the ground. Reaching one means clearing them first. These are lesser guardians, not the region's Guardian, which holds the engine.
- **A circle of safety.** A woken stone casts a protective circle: no ambush and no danger inside it, and a camp there is safe. Where circles overlap they make a safe road, so a chain of woken stones becomes a safe road network through a region. Danger rises only outside every circle.
- **Mana Dust.** Mana Dust gathers at a woken stone over time, and the caravan collects it when it passes or camps there.
- **The Somnolith eases.** Each woken stone slows the Somnolith a little: over that region it hangs a touch smaller in the sky than the Sky column above, which is its size with every stone asleep. It never stops coming (GG-WHY-NOW); the stones buy time, not an ending.
- **Roadsigns.** A region's roads leave it only by roadsigns, each standing near a waystone at the far end of a road. A sign says where its road leads. A road the story has not opened yet shows a sign the Commander cannot read: a dormant stone.

## Roads and waystones, region by region

The roadsigns lead on in story order, and every road also leads back the way the caravan came.

| Region | Where its roads lead | What guards its waystones |
|---|---|---|
| **The Tithe Moors** | Out of the moors by the old pilgrim road, up to the Lantern Road. | Wolves and slimes drawn to the leak, and the Captain's men camped on the high ground. |
| **The Lantern Road** | Over the pass and down into the Shardfall. | Bats and flying monkeys roosting on the warm stones, and steppin razor gangers who toll the road. |
| **The Shardfall** | Inland into the fen, to the Arkgrave. | Sandmaws that came down with the shell, and Ember infernalists who feed the stones' heat to their fires. |
| **The Arkgrave** | Out of the wrecks along the beams, to the Anchor Wastes. | Lurkers and marsh shamblers in the pools around the stones, and a lich among the wrecks. |
| **The Anchor Wastes** | Under the arches and down to the Still. | Yetis and ice maulers that den in the stones' warmth, and the Watch's wraith knights at their posts. |
| **The Still** | Out from under the oculus to Halcyon. | The Hollow, which gathers where mana pools, and Bulwark troopers who have mined the ground. |
| **Halcyon** | Up the spire stair to the Choir's Cathedral. | Ghosts and mocking echoes that cling to the city's last mana, and Templars on watch. |
| **The Choir's Cathedral** | Down from the spire and out to the Bloom, when the postgame opens. | The Kiln Guard's ceramic knights and the Choir's cultists, guarding what feeds the organ. |
| **The Bloom** | Out of the growth to the Free Holds. | Tree golems rooted around the stones, and Choir heavy troopers caught in the living ground. |
| **The Free Holds** | Past the siege lines and down to the Underspire. | The Holds' own wrights and marksmen, who wall off any ground they mean to keep, and the Captain. |
| **The Underspire** | Down the old drains to the Drowned Arks. | Spire burrowers that dig towards the leak, and Street gangers who tap the stones for light. |
| **The Drowned Arks** | Back into the Shardfall, to Deep Shardfall. | Storm callers and tide striders in the rising water, with bloat drowners under it. |
| **Deep Shardfall** | Down to Under the Anchors. | Crystal brutes and shard callers drawn to the falling shell, and the Captain, still collecting. |
| **Under the Anchors** | Out from under the last Anchors into Morrow's Shadow. | The Ember's chain wardens and anchor hulks, who mean to open every tap, and the Watch. |
| **Morrow's Shadow** | Nowhere further. The last roadsign is the end of the road. | Things that live in the dark (dusk stalkers, lamp snuffers, void sentinels) around stones that hold the last light. |
