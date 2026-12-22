# Music (GG-T456)

(Sound effects: [SFX.md](SFX.md).)

How it plays: every battle stage (five waves) plays **one** looping track, drawn from its region's playlist.
Each region keeps a shuffle bag (`Meta/MusicPlaylist.cs`): no track repeats until the whole playlist has
played, and a refilled bag never opens with the track that just ended. A region with fewer than four tracks of
its own tops up from its `MusicBorrow` list (the closest-sounding tracks elsewhere). The Camp draws a new
peaceful track each time the party comes back from the field. Playlists live in `campaign.json`
(`HubMusic`, and `Music` / `MusicBorrow` per theme), naming each track by its file: `Resources/Audio/Music/<name>.ogg`,
named by the asset rule `word-word-00` (GG-T561/GG-T562: `moorland-charge-00.ogg`; `-01` and up would be alternate
takes of the same track).

Track changes crossfade (GG-T460, `App/Services/Audio.cs`): two music sources, the new track fading in while the
old one fades out over `Audio.CrossfadeSeconds` (1.2 s, unscaled time, equal-power curve), both under the
volume setting and the duck. `Music(null)` fades out. Switching back to a track still fading out turns it around
in place rather than restarting it; the battle pause holds only sound effects, so music keeps its place.

**Adding a track:** drop the file in `R:\Desktop\GridGameMusic` and run `python ../Convergence.Studio/tools/import_music.py
"<file>=<game-name-00>"` (a PascalCase name like `HearthsideCamp` becomes `hearthside-camp-00`; or `--all` for every
new file there; names are derived from the file name when it is ASCII). It trims silence (-55 dB both ends), normalises to -18 LUFS (two-pass loudnorm, TP -1.5, LRA 11), adds
20 ms de-click fades and writes Vorbis q6 at 44.1 kHz to `Resources/Audio/Music/<game-name-00>.ogg`. Duplicates are
caught by audio hash (decoded PCM, so a renamed or re-encoded copy still matches) against the batch and every
track already imported (`tools/music_sources.json`); an existing track is never overwritten without `--force`.
It then prints the playlists to list the track in. Add its name to the region's `Music` list (or `HubMusic`,
or a `MomentMusic` list). Once a region has four of its own, its `MusicBorrow` list stops being used.

Tracks may also live in the private `MindAttic.Assets` repo's `Music/` (GG-T2906): every build copies them flat
into `Resources/Audio/Music/`, git-ignored there, by `tools/private-assets.ps1` (details in [SFX.md](SFX.md),
"Private library sounds"). The tracks committed here stay as they are.

## The first 19 tracks (2026-11-20)

Analysed with ffmpeg + numpy (tempo, key, loudness, dynamics, brightness, bass weight, energy arc) and
spectrograms. `Moonlit Conflict (1)` was a byte-identical copy of `Moonlit Conflict` and was dropped.

| File (`.ogg`) | Suno file | Region | Character |
|---|---|---|---|
| hearthside-camp-00 | Hub of Peace | Camp | soft, dark-toned (median 600 Hz), no highs, wide dynamics |
| embers-at-rest-00 | Hub of Peace (1) | Camp | same mood, a little brighter, gentle fade |
| moorland-charge-00 | Grassland Charge (1) | Tithe Moors | light, airy, little bass, ~100 BPM |
| tithe-day-gallop-00 | Grassland Charge | Tithe Moors | the brisker take, ~150 BPM |
| over-the-pass-00 | Rising Theme (1) | Lantern Road | builds steadily, C major, heroic |
| lanterns-rising-00 | Rising Theme | Lantern Road | D minor, driving |
| moonlit-conflict-00 | Moonlit Conflict | Lantern Road | dense, heavy low end, relentless |
| glass-dunes-00 | Mineral Dark (1) | The Ember Reach | open, C major, mid-weight |
| shardfall-00 | Mineral Dark | The Ember Reach | D minor, flat-out, crystalline top |
| grounded-arks-00 | Propulsive Groove | The Arkgrave | steady groove |
| arkgrave-march-00 | Propulsive Groove (1) | The Arkgrave | the same groove, longer |
| anchor-pulse-00 | Propulsive Pulse | The Hoarfrost | A minor, pulsing, builds to the end |
| winters-edge-00 | Winter's Edge | The Hoarfrost | A minor, cold, measured |
| still-frost-00 | Winter's Edge (1) | The Hoarfrost | sparser take |
| neon-steel-rush-00 | Neon Steel Rush | Halcyon | electronic, heaviest bass in the set |
| heartbeat-of-the-brave-00 | 勇者の鼓動 ("the brave one's heartbeat") | The Tithe Moors | warm, folk-heroic, nearest to the moors tracks |
| neon-breakbeat-00 | Neon Breakbeat | Halcyon | breakbeat, short (62 s) |
| the-final-signal-00 | 最終決戦の合図 ("signal of the final battle") | Halcyon | D minor, big, final-chapter |
| last-stand-horn-00 | 最終決戦の合図 (1) | The Ashfells | the brighter, heavier take |

The Region column is where `campaign.json` lists the track under `Music` (eight regions since the older themes were
folded into them, [gdd/07-world.md](gdd/07-world.md#regions)). The Reddenwood is the one region with no track of its own;
it borrows.

## Moments (GG-T458)

The non-battle moments are playlists too: `campaign.json` `MomentMusic`, one shuffle bag each, drawn once per
screen. Until the owner's tracks land they hold the tracks the game started with, so nothing changes; add a track to a
list to put it in rotation (replace the old name to retire it).

| Key | Plays on | Today | Empty list means |
|---|---|---|---|
| `title` | Title screen | teller-of-the-tales-00 | teller-of-the-tales-00 |
| `story` | story crawls (prologue, chapters, ending) | teller-of-the-tales-00 | teller-of-the-tales-00 |
| `victory` | results after a win or a Crucible run | heroic-age-00 | heroic-age-00 |
| `defeat` | results after a loss | heartbreaking-00 | heartbreaking-00 |
| `levelup` | the level-up fanfare screen | heroic-age-00 | heroic-age-00 |
| `charselect` | New Campaign's party pick | minstrel-guild-00 | minstrel-guild-00 |
| `credits` | the end-of-story credits roll | heroic-age-00 | heroic-age-00 |
| `crucible` | a Crucible run's battle | (empty) | any region's battle track |
| `boss` | a stage-III finale's boss wave (GG-T459) | (empty) | the stage keeps its track |
| `finalboss` | the Hierarch's wave (GG-T459) | (empty) | `boss`, then the stage keeps its track |
| `settlement` | the hub while camped at a settlement (GG-T2725) | (empty) | the Camp's track goes on |
| `rest` | the hub at a camp made on the road (GG-T2725) | (empty) | the Camp's track goes on |
| `meal` | the same camp once a rest has fed the party (GG-T2725) | (empty) | `rest`, then the Camp's track |
| `waking` | the opening, "Tithe Day", where the Commander wakes (GG-T2725) | (empty) | `story` |
| `ending` | the ending: the Convergence scene and "Still Here" after it (GG-T2725) | (empty) | `story` |

The five new keys need only a track name in `campaign.json`. A place keeps its track while you move between its menus, and
the ending's scene and card share one.

Dialogue keeps whatever is playing (it ducks the music instead), except the ending's Convergence scene.

**Boss waves (GG-T459):** when a wave brings on a finale's rule-breaking boss (bible §14.9; a bounty target's
rule-break doesn't count), the battle crossfades to a `boss` track, or on the stage the `Ending` follows (the
Hierarch, `cathedral-03`) a `finalboss` track, falling back to `boss`. With both lists empty the stage keeps its
own track. The boss track then stays for the rest of the stage. A Crucible run never switches.

## What the game needs: every moment

"Have" counts the owner's own tracks. A region stops borrowing at four; six is the full target.

| Moment | List | Have | Wanted first | Full target |
|---|---|---:|---:|---:|
| The Tithe Moors, battle | theme `greenvalley` | 3 | 1 | 6 |
| The Reddenwood, battle | theme `bloom` | 0 | 4 | 6 |
| The Lantern Road, battle | theme `lanternroad` | 3 | 1 | 6 |
| The Arkgrave, battle | theme `swamp` | 2 | 2 | 6 |
| The Ember Reach, battle | theme `desert` | 2 | 2 | 6 |
| The Ashfells, battle | theme `morrowsshadow` | 1 | 3 | 6 |
| The Hoarfrost, battle | theme `cave` | 3 | 1 | 6 |
| Halcyon, battle | theme `cityruins` | 3 | 1 | 6 |
| Boss wave | `boss` | 0 | 1 | one per region (8) |
| Final boss, the Hierarch | `finalboss` | 0 | 1 | 1 |
| Crucible run | `crucible` | 0 | 1 | 2 |
| Caravan hub | `HubMusic` | 2 | 1 | 6 |
| Settlement | `settlement` | 0 | 1 | one per settlement (9) |
| Camp rest | `rest` | 0 | 1 | 2 |
| The Cook's meal | `meal` | 0 | 1 | 2 |
| Title | `title` | 0 | 1 | 1 |
| The waking (opening) | `waking` | 0 | 1 | 1 |
| Story crawls | `story` | 0 | 1 | 3 |
| The Convergence (ending) | `ending` | 0 | 1 | 1 |
| Credits roll | `credits` | 0 | 1 | 1 |
| Party pick | `charselect` | 0 | 1 | 1 |
| Victory | `victory` | 0 | 1 | 1 |
| Defeat | `defeat` | 0 | 1 | 1 |
| Level up | `levelup` | 0 | 1 | 1 |

**Order to make them in:** the Reddenwood's first two, the boss, the settlement, the final boss with the Convergence, the
title with the waking, camp rest and meal, then the regions still short of four, then the rest. No moment is silent
meanwhile: every empty list falls back as the Moments table says.

## Briefs

Each brief is a Suno prompt. Use Instrumental, and generate two takes per prompt (pick the better, or keep both as two
tracks). For looping, favour takes that end at full energy rather than with a long fade; the converter trims silence but
cannot undo a fade.

**The Tithe Moors** (grey-green moor, stone walls, barrows and hill-forts; sheep country that pays the Choir's tithe)
- *Barricade Song*: `instrumental folk battle music, fiddle lead, acoustic guitar strumming, bodhran and snare,
  tin whistle counter-melody, hopeful and scrappy, G major, 150 bpm, loopable, no fade out`

**The Reddenwood** (red-leaved forest over Road Builder ruins; woodcutters, charcoal burners, Lettered House scholars)
- *Reddenwood Overgrowth*: `instrumental orchestral battle music, eerie autumn forest wonder, shimmering bell textures,
  wooden flute over taut string ostinato, deep taiko hits, low choir oohs, 130 bpm, tense and beautiful, loopable, no
  fade out`
- *Charcoal and Axes*: `instrumental folk battle theme, stamping woodcutter rhythm, axe-on-wood percussion, nyckelharpa
  and low fiddle drone, gruff brass, D dorian, 140 bpm, earthy and driving, loopable, no fade out`
- *Older Than the Road*: `instrumental ancient ruins battle music, stone percussion, hammered dulcimer ostinato, bowed
  psaltery, distant horn calls, slow-building strings, E minor, 125 bpm, mysterious and heavy, loopable`
- *Leaf-Fall Hunt*: `instrumental fantasy chase battle music, running pizzicato strings, plucked harp, frame drums,
  wolf-like low cello slides, brass swells, B minor, 150 bpm, loopable, no fade out`

**The Lantern Road** (stone stairs up night gorges, torii and paper lanterns; sword-schools that toll the road)
- *Seven Gates*: `instrumental japanese-inspired battle music, shamisen lead, shakuhachi answer, taiko and wood
  clappers, orchestral strings underneath, night air, A minor pentatonic, 145 bpm, disciplined and fast, loopable, no
  fade out`

**The Arkgrave** (wrecked ship hulls in gold-hazed fen; water that keeps the dead)
- *Rising Tide*: `instrumental dark nautical battle music, low brass and cello ostinato, rolling timpani like waves,
  creaking wood percussion, wordless male choir, accordion drone, 120 bpm, heavy and relentless, loopable`
- *Hulls Under Water*: `instrumental swamp battle theme, murky and urgent, bowed double bass, muted brass stabs,
  water-drum percussion, dulcimer melody, minor key, 135 bpm, loopable, no fade out`

**The Ember Reach** (red canyons, red rivers, giant horns of rock; the Ember's warrior kingdom)
- *Crystal Depths*: `instrumental desert battle music, middle-eastern scale, oud and ney flute lead, darbuka and
  frame drums, glassy crystal chimes, heavy low strings, E phrygian, 145 bpm, intense, loopable`
- *Shards Below*: `instrumental canyon battle theme, resonant crystal mallets, driving cello ostinato, war drums,
  distant horn calls, ominous and fast, 150 bpm, loopable, no fade out`

**The Ashfells** (black glass, lava and ash; miners in debt; fought in the dark)
- *The Edge of Ash*: `instrumental volcanic battle music, relentless strings and brass, choir, double-time war drums,
  ominous organ undertone, heroic melody breaking through, C minor, 155 bpm, loopable, no fade out`
- *Black Glass*: `instrumental dark battle theme, brittle glass percussion, low bass clarinet riff, sparse deep drums,
  tense string harmonics, sudden brass, F minor, 130 bpm, fighting blind, loopable, no fade out`
- *Debt of the Mines*: `instrumental industrial folk battle music, chain and pickaxe percussion, work-song rhythm without
  words, baritone brass, gritty cello, G minor, 140 bpm, weary and defiant, loopable`

**The Hoarfrost** (blue stone arches over pink-lit snow; herding clans; the Still, the Choir's white tithe vault)
- *Frozen Anchors*: `instrumental orchestral battle music, icy and driving, staccato strings, glockenspiel and
  celesta sparkle over war drums, French horn melody, A minor, 145 bpm, loopable`
- *Beneath the Beams*: `instrumental industrial fantasy battle music, metallic percussion, hammered anvils, low
  synth pulse under orchestral strings, brass hits, cold and mechanical, 140 bpm, loopable`
- *Pylon Dark*: `instrumental dark orchestral battle theme, ticking clockwork rhythm, deep brass, choir stabs,
  sub bass drone, tense minor key, 128 bpm, loopable, no fade out`

**Halcyon** (a lived-in dead city: night markets and guild-gangs below, the Choir's Cathedral on the spire)
- *Hymn of Iron*: `instrumental epic cathedral battle music, pipe organ and full choir, pounding timpani, soaring
  strings, dark brass, chant without words, 140 bpm, grand and desperate, loopable`
- *Spire Breach*: `instrumental synth-orchestral battle music, electric guitar chugs under soaring strings, pulsing
  synth bass, epic drums, heroic brass lead, D minor, 150 bpm, loopable, no fade out`
- *Cracking Floor*: `instrumental dark electronic orchestral battle music, glitchy breakbeat drums, deep reese bass,
  staccato strings, distant bells, claustrophobic, 165 bpm, loopable`

**Bosses and the Crucible**
- *Boss (A Rule Broken)*: `instrumental JRPG-style boss battle music, aggressive string ostinato, distorted guitar
  and brass, choir hits, fast war drums, menacing minor key, 170 bpm, loopable, no fade out`
- *Final boss (The Hierarch)*: `instrumental epic final boss music, massive choir and pipe organ, full orchestra,
  rock drums and bass, tragic and furious, odd-meter sections, D minor, 160 bpm, loopable`
- *Crucible (The Arena)*: `instrumental arena battle music, brass fanfare motifs, driving rock drums, strings and
  electric bass, competitive and hype, 155 bpm, loopable, no fade out`

**Rest and road**
- *Caravan (more)*: `instrumental peaceful camp music, acoustic guitar, soft flute, light strings, crackling warmth,
  cozy and safe, no drums, 80 bpm, loopable`
- *Settlement (Market Day)*: `instrumental fantasy town theme, light hand percussion, accordion and fiddle in easy
  conversation, plucked mandolin, everyday bustle, warm major key, 100 bpm, friendly, loopable`
- *Camp rest (Banked Fire)*: `instrumental night camp music, solo nylon guitar, soft low cello, faint wind chimes,
  very quiet, unhurried, major key with a wistful turn, no drums, 65 bpm, loopable`
- *The Cook's meal (Second Helpings)*: `instrumental cosy cooking music, bouncing clarinet and pizzicato strings,
  wooden spoon percussion, upright bass, playful and hungry, F major, 105 bpm, loopable`

**Story**
- *Title (Tellers of the Tithe)*: `instrumental fantasy main theme, gentle solo piano opening into warm strings and
  french horn melody, hopeful and bittersweet, adventure overture, 90 bpm, loopable`
- *The waking (Tithe Day)*: `instrumental cinematic prologue, single held string note, distant wordless lullaby choir,
  slow piano answering, a huge low swell as something falls, then one clear morning flute, 60 bpm, awe then
  waking, loopable`
- *Story underscore (Around the Fire)*: `instrumental soft story underscore, acoustic guitar and warm strings,
  light harp, reflective and calm, no drums, 70 bpm, loopable`
- *The Convergence (Still Here)*: `instrumental ending theme, slow solo piano melody, strings gathering under it, full
  choir without words at the height, then quiet, unresolved and tender, 72 bpm, loopable`. The game never says what the
  Convergence is or what follows, so the music should neither celebrate nor mourn.
- *Credits (The Long Road Home)*: `instrumental end credits music, folk band and orchestra together, walking pace,
  fiddle and horn trading the lead, warm and proud, G major, 110 bpm, loopable`

**Short moments**
- *Party pick (Who Goes)*: `instrumental light fantasy gathering music, plucked lute and hand drum, curious woodwinds,
  small brass pickup, anticipation, 95 bpm, loopable`
- *Victory (Spoils)*: `instrumental short victory fanfare into a relaxed results loop, bright brass and strings,
  triumphant then easy, major key, 120 bpm, loopable`
- *Defeat (Fallen Banner)*: `instrumental sad defeat theme, solo piano and cello, slow and quiet, minor key,
  60 bpm, loopable`
- *Level up (One Step Higher)*: `instrumental bright level-up fanfare into a sparkling loop, brass, glockenspiel and
  strings rising by steps, proud, C major, 125 bpm, loopable`

### Later: a boss and a settlement for each region

Take the boss, settlement and region briefs above and change the colour. The `boss` and `settlement` lists are shared by
every region, so these play in turn anywhere; a list per region would be a small code change once there is a set.

| Region | Boss | Boss music leans on | Settlement | Settlement music leans on |
|---|---|---|---|---|
| The Tithe Moors | the Holdwright | bodhran, war horns, stamping | Tithe, Harrowmere | fiddle, sheep bells, a slow reel |
| The Reddenwood | the Heartwood Colossus | creaking wood, deep taiko, low choir | Blackwick | nyckelharpa, quiet harp |
| The Lantern Road | the oni and the Cyclops | shamisen, taiko, fast blades | Sevenfold Gate | koto, wind bells, evening calm |
| The Arkgrave | the Arkgrave Naga and the Lich | timpani tide, drowned choir | Keelmoot | accordion, creaking hulls, low song |
| The Ember Reach | the Great Sand Maw | darbuka, phrygian brass | Cinderhall | oud, forge rhythm, proud and warm |
| The Ashfells | the Ashfell Tyrant and the Demon Lord | organ, glass percussion | Glassdelve | baritone brass, tired work song |
| The Hoarfrost | the Hoarfrost Skelepede | anvils, clicking strings | Whitefold | celesta, felt drum, winter fair |
| Halcyon | the Cathedral Colossus | pipe organ, synth bass | Spire Market | muted synths, night-market bustle |
