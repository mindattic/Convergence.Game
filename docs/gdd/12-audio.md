# Audio

> Music, sound effects, mixing, and what each moment plays.
>
> Part of the [game design document](../GDD.md).

## Direction

- Every event the player sees makes a sound.
- Sound supports play-anywhere: nothing is only audible. The game is fully playable muted.
- Music is made by the owner on Suno. There is no stock or licensed music pack.
- Music is one looping track per place or moment. It never restarts on a menu change.
- Effects are short, with the impact first. Repeats vary so chains do not sound mechanical.

Code plays sound by name through one service, `Audio` (`App/Services/Audio.cs`): `Music(track)` and
`Sfx("group.name", volume, pitch)`.

## Music

Files are `Resources/Audio/Music/<word-word-00>`. All are loaded at boot, one per frame. Playlists are in
`Resources/Content/campaign.json`: `HubMusic`, `MomentMusic`, and each theme's `Music` and `MusicBorrow`.

**Picking** (`Meta/MusicPlaylist.cs`):

- Each playlist has a shuffle bag. No track repeats until all have played, and a refilled bag does not open with the
  track just heard.
- A battle stage draws one track for all its waves from its theme. A theme with fewer than 4 tracks
  (`MusicPlaylist.MinSize`) tops up from `MusicBorrow`.
- The camp keeps its track while you move between menus and draws a new one after a battle or Crucible run.
- A screen with no track of its own (Settings, the road, Codex, shops, dialogue) keeps what is playing.

| Moment | Playlist | Ships | If the list is empty or unused |
|---|---|---|---|
| Title | `title` | `teller-of-the-tales-00` | same |
| Story crawl | `story` | `teller-of-the-tales-00` | same |
| The waking (the opening, "Tithe Day") | `waking` | empty | `story` |
| The Convergence (the ending's scene and card) | `ending` | empty | `story` |
| Camp hub | `HubMusic` | `hearthside-camp-00`, `embers-at-rest-00` | `minstrel-guild-00` |
| Hub at a settlement | `settlement` | empty | the camp's track goes on |
| Hub at a camp on the road | `rest` | empty | the camp's track goes on |
| That camp once a rest has fed the party | `meal` | empty | `rest`, then the camp's track |
| Party pick | `charselect` | `minstrel-guild-00` | same |
| Victory, Crucible end, withdrawal | `victory` | `heroic-age-00` | same |
| Defeat, retreat, escape | `defeat` | `heartbreaking-00` | same |
| Level up | `levelup` | `heroic-age-00` | same |
| Credits roll after the ending | `credits` | `heroic-age-00` | same; the Credits page from Title keeps the current track |
| Battle | the stage's theme | see below | any theme's track, then `crusade-00` |
| Crucible battle | `crucible` | empty | the stage theme's playlist |
| Boss wave | `boss` | empty | the stage keeps its track |
| Final boss wave | `finalboss` | empty | `boss`, then the stage track |

A boss track starts when a wave brings a rule-breaking boss (not a bounty target), once, with `battle.boss`, and stays
for the rest of the stage. The final boss is the stage the ending follows. A Crucible run never switches.

| Theme (`campaign.json`) | Own tracks |
|---|---|
| The Tithe Moors | `moorland-charge-00`, `tithe-day-gallop-00`, `heartbeat-of-the-brave-00` |
| The Reddenwood | none (borrows) |
| The Lantern Road | `over-the-pass-00`, `lanterns-rising-00`, `moonlit-conflict-00` |
| The Arkgrave | `grounded-arks-00`, `arkgrave-march-00` |
| The Ember Reach | `glass-dunes-00`, `shardfall-00` |
| The Ashfells | `last-stand-horn-00` |
| The Hoarfrost | `anchor-pulse-00`, `winters-edge-00`, `still-frost-00` |
| Halcyon | `neon-steel-rush-00`, `neon-breakbeat-00`, `the-final-signal-00` |

[MUSIC.md](../MUSIC.md) holds the Suno prompts and the list of tracks still wanted.

## Sound effects

A cue is `group.name`. Its files are the words joined by hyphens plus a variant: `camp.repair` plays
`Resources/Audio/Sfx/camp-repair-00.ogg`. A play picks any variant from `-00` upward (at most 16, `Audio.MaxVariants`,
no gaps), and adds up to 5% pitch (`PitchJitter`) and 2 dB gain (`GainJitterDb`) change. The same cue within 0.04 s is
dropped. There are 10 one-shot sources; when all are busy the first one not paused is reused. A missing file is silent.

| Group | Covers | Examples |
|---|---|---|
| `ui.*` | menus, buttons, money | `ui.press` on touch, `ui.select` then `ui.confirm` (select-then-confirm), `ui.cancel`, `ui.back`, `ui.error`, `ui.buy`, `ui.equip`, `ui.diamond`, `ui.menu.open`/`close` |
| `battle.*` | movement, hits, turns, events | `battle.move`, `.slide`, `.pincer`, `.hit`, `.crit`, `.miss`, `.ko`, `.death`, `.revive`, `.turn`, `.wave`, `.boss`, `.victory`, `.defeat`, `.wipe`, `.trap`, `.shatter`, `.clang`, `.fizzle` (cast cancelled), `.pickup`, `.orb`, `.powerup`, `.taunt`, `.warcry`, `.crucible_*` |
| `battle.hit.<type>` | physical hits by weapon or foe | slash, pierce, blunt, slam, claw, bite, sting, lash, projectile, magic |
| `battle.order.*` | Commander orders | share `warcry`, `clang`, `taunt`, `whoosh`, `ui.error` |
| `cast.*` | spell casts by element | arcane, fire, holy, ice, lightning, poison, shadow |
| `element.*` | elemental impacts | arcane, fire, holy, ice, lightning, poison, shadow, water, steam, crackle |
| `status.*` | statuses | `buff`, `debuff`, `expire`, `sleep`, `bubble` |
| `combo.rank.*` | combo callout | `d`, `c`, `b`, `a`, `s`, `ss`, `sss`; S and up add `ui.diamond` |
| `camp.*` | camp actions | `repair`, `summon`, `caravan`, `travel`, `bump` |
| `road.*` | walking the road | `step`, `arrive`, `camp`, `rest` |
| `story.*`, `item.*` | progress | `level_up`, `quest_accept`, `quest_complete`, `skill_find`, `item.chest` |

**Hit type** for a physical hit (`Resources/Content/attacktypes.json`), in order: a collision note (slam), the skill's
type, the weapon's type, the foe's natural attack, else blunt. A type with no files plays the plain `battle.hit` pool.
Elemental hits play their element cue, crits `battle.crit`, damage-over-time `status.debuff`. Details:
[AUDIO_ATTACK_TYPES.md](../AUDIO_ATTACK_TYPES.md). The full event-to-cue map is in [SFX.md](../SFX.md).

**Armor walls** have their own sounds: `battle.wall.hit` when a blow lands on one, higher for each stud it knocks off and
low when an unyielding wall holds, and `battle.wall.break` when it breaks. Each supporter's charge in a pincer is
`battle.orb`, two semitones above the last.

**Camp on the road.** While the hub is shown and the caravan is on the road, `camp.travel` loops under it at 0.35
(`TravelLevel`), fading over 1.2 s, and `camp.bump` plays at 0.5 (`BumpLevel`) when the backdrop jolts. Neither file
ships, so both are synthesized at run time.

**The minotaur's charge** asks for `minotaur.steamtrain`, which has no file; `element.steam` and `battle.warcry` play
under it.

## Mixing and ducking

There are two volume buses over a master. There is no Unity mixer.

| Level | Value |
|---|---|
| Music | master x music volume (default 0.6) x duck |
| Effects | master x sound volume (default 0.7) x per-call volume |
| Travel loop and bump | master x sound volume x duck x their level |

- **Crossfade:** 1.2 s (`Audio.CrossfadeSeconds`), equal power. Returning to the fading track turns it around.
- **Duck:** music drops 8 dB (`Audio.DuckDb`) in 0.25 s and returns in 0.7 s. It runs for a set time
  (`DuckFor(seconds)`), so it can never stick. Cut-ins, the Raging card, typing dialogue and the level-up fanfare duck.
  Effects are not ducked.
- **Loudness:** music is normalized to -18 LUFS, true peak -1.5. Effects to -16 LUFS, peak at most -1 dBTP.

## Silence and haptics

- Settings, Sound: Master volume, Music volume, Sound volume, Mute music, Mute sound, Mute when unfocused (all sound
  is silent without focus).
- Battle pause freezes ringing effects mid-sound and resumes them; music keeps playing; menu clicks still sound.
- `-muted` or `MINDATTIC_CLI_MUTED=1` silences a session and saves nothing (`SessionAudio`). Release players without
  debug options ignore it.
- The game has no haptics.

## How to add a sound

**An effect**

1. Name the cue `group.name` and call `App.Audio.Sfx("group.name")`.
2. Add `Resources/Audio/Sfx/group-name-00.ogg`; more takes are `-01`, `-02` with no gaps. Ogg, mono is fine,
   -16 LUFS, peak -1 dBTP.
3. Sharing another cue's files needs a case in `Audio.Cue`.
4. Sources go in `tools/sfx_src/` with their credit in `SOURCES.md`; only free or attribution sounds go in this repo.
   Then `python tools/credits.py --write`: the Credits text is made from these records.
5. A licensed library sound goes through `tools/sfx_import.py` into the private `MindAttic.Assets` repo. Builds copy it
   in with `tools/private-assets.ps1`. A file of the same name in this repo wins, so remove the placeholder.
6. A typed hit: add the file name to the type's `Sfx` list in `attacktypes.json`.

**A music track** (the owner's Suno output)

1. Run `python ../Convergence.Studio/tools/import_music.py "<file>=<name-00>"`. It trims silence, normalizes and
   refuses duplicates.
2. Add the name to `HubMusic`, a `MomentMusic` list, or a theme's `Music` in `campaign.json`. No code change.
