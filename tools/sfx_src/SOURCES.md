# Sound sources bundled in this public repo

Every sound file under `Assets/Convergence/Resources/Audio/Sfx` that was not synthesized for the game comes from a
CC0 1.0 (public domain dedication) source and is listed here: output file, original file, source, licence and what
was done to it. This repo is public, so only CC0 sounds belong here; packs whose licence forbids redistribution go to
the private MindAttic.Assets repo through tools/sfx_import.py instead. No sounds taken from published games, no music.

Processing (GG-T2901): decoded to mono 44.1 kHz, leading and trailing silence trimmed, cut to the cue's maximum length
with a short fade, loudness-normalized (BS.1770, tools/loudness.normalize) under a true-peak ceiling, OGG Vorbis q4.
"pitch xN" means the source was resampled (pitch and speed together) to make a distinct variant. The game adds its own
per-play jitter on top (Audio.PitchJitter, Audio.GainJitterDb).

| Output | Source file | Source | Licence | Changes |
|---|---|---|---|---|
| battle-turn-00.ogg | bell_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-turn-01.ogg | bell_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.94 |
| battle-turn-02.ogg | bell_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x1.06 |
| battle-turn-03.ogg | metal_11.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-wave-00.ogg | gong_01.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-wave-01.ogg | gong_01.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.92 |
| battle-boss-00.ogg | creature_roar_02.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.9 |
| battle-boss-01.ogg | creature_roar_03.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.85 |
| battle-victory-00.ogg | bell_03.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-victory-01.ogg | bell_01.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-defeat-00.ogg | gong_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.72 |
| battle-wipe-00.ogg | slam_03.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.75 |
| battle-wipe-01.ogg | slam_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.75 |
| battle-ko-00.ogg | slam_03.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-ko-01.ogg | slam_02.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-ko-02.ogg | hit_04.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-ko-03.ogg | hit_03.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-crit-00.ogg | sfx100v2_metal_hit_01.ogg | "100 CC0 SFX #2" by rubberduck (https://opengameart.org/content/100-cc0-sfx-2) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-crit-01.ogg | metal_07.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-crit-02.ogg | metal_10.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-crit-03.ogg | metal_01.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-revive-00.ogg | spell_01.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-revive-01.ogg | spell_02.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-revive-02.ogg | item_gem_04.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.9 |
| battle-pincer-00.ogg | blade_01.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-pincer-01.ogg | blade_02.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-pincer-02.ogg | blade_03.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-pincer-03.ogg | blade_02.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x0.92 |
| battle-focus-mark-00.ogg | item_gem_01.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-focus-mark-01.ogg | item_gem_03.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized |
| battle-focus-mark-02.ogg | item_gem_01.ogg | "80 CC0 RPG SFX" by rubberduck (https://opengameart.org/content/80-cc0-rpg-sfx) | CC0 1.0 | trimmed, mono, loudness-normalized, pitch x1.08 |
| status-buff-00.ogg | 390373_Josethehedgehog_Fortificacion-de-escudo.ogg | "Fortificacion de escudo.wav" by Josethehedgehog (Freesound, https://freesound.org/s/390373/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-16 LUFS) |
| status-buff-01.ogg | 523745_LilMati_Armor-02.ogg | "Armor 02.wav" by LilMati (Freesound, https://freesound.org/s/523745/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-16 LUFS) |
| status-buff-02.ogg | 878614_Qvantor_Gem-Sparkle.ogg | "Gem Sparkle" by Qvantor (Freesound, https://freesound.org/s/878614/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-16 LUFS) |
| status-buff-03.ogg | 815094_SwitchDs_SFX-Rise2.ogg | "SFX Rise2" by SwitchDs (Freesound, https://freesound.org/s/815094/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-16 LUFS) |
| status-expire-00.ogg | 802472_Sadiquecat_Whoosh-Magic-disappear.ogg | "Whoosh - Magic disappear" by Sadiquecat (Freesound, https://freesound.org/s/802472/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-22 LUFS) |
| status-expire-01.ogg | 571120_elfstonepress_Vanishing-SFX.ogg | "Vanishing-SFX.mp3" by elfstonepress (Freesound, https://freesound.org/s/571120/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-22 LUFS) |
| status-expire-02.ogg | 879801_Qvantor_Celesta-Chime-Descending.ogg | "Celesta Chime Descending" by Qvantor (Freesound, https://freesound.org/s/879801/) | CC0 1.0 | Freesound HQ preview; trimmed, mono, loudness-normalized (-22 LUFS) |
