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
| battle-cast-00.ogg | 880759 "Magic Spell Cast" | Freesound, by Qvantor (https://freesound.org/s/880759/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-cast-01.ogg | 817466 "Cliche Magic Spell Sound" | Freesound, by qubodup (https://freesound.org/s/817466/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-cast-02.ogg | 241809 "Magic SFX for Games " | Freesound, by suntemple (https://freesound.org/s/241809/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-cast-03.ogg | 105986 "Protego.mp3" | Freesound, by joe93barlow (https://freesound.org/s/105986/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-channel-00.ogg | 880762 "Magic Shield" | Freesound, by Qvantor (https://freesound.org/s/880762/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-channel-01.ogg | 172631 "Power Up Charge [Remix of LegoLunatic's Charged laser 151243]" | Freesound, by qubodup (https://freesound.org/s/172631/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-heal-00.ogg | 562292 "Heal - Rpg" | Freesound, by colorsCrimsonTears (https://freesound.org/s/562292/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-heal-01.ogg | 876169 "Healing Spell Chime (Fantasy RPG)" | Freesound, by Assetsmith (https://freesound.org/s/876169/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-heal-02.ogg | 715067 "achievement-sparkle" | Freesound, by SkySpeira (https://freesound.org/s/715067/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-heal-03.ogg | 578803 "Sparkle" | Freesound, by nomiqbomi (https://freesound.org/s/578803/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-powerup-00.ogg | 420676 "Spell Cast / Buff / High Tone" | Freesound, by SypherZent (https://freesound.org/s/420676/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-powerup-01.ogg | 420677 "Spell Cast / Buff / Deep Tone" | Freesound, by SypherZent (https://freesound.org/s/420677/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-powerup-02.ogg | 577965 "rpgPowerup.wav" | Freesound, by colorsCrimsonTears (https://freesound.org/s/577965/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| battle-powerup-03.ogg | 683185 "Power Up" | Freesound, by NearTheAtmoshphere (https://freesound.org/s/683185/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-arcane-00.ogg | 264981 "SFX Magic" | Freesound, by renatalmar (https://freesound.org/s/264981/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-arcane-01.ogg | 876167 "Soft Magic Spell Cast Whoosh (Fantasy RPG)" | Freesound, by Assetsmith (https://freesound.org/s/876167/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-arcane-02.ogg | 715784 "Magic Whoosh" | Freesound, by DustyWind (https://freesound.org/s/715784/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-fire-00.ogg | 267887 "Short-Fireball-Woosh.flac" | Freesound, by wjl (https://freesound.org/s/267887/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-fire-01.ogg | 683179 "Fireball" | Freesound, by NearTheAtmoshphere (https://freesound.org/s/683179/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-fire-02.ogg | 346917 "JM_FX_Fireball 02.wav" | Freesound, by Julien_Matthey (https://freesound.org/s/346917/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-holy-00.ogg | 727105 "Free Art CST Holy Reverse FX - Nova Sound" | Freesound, by NovaSoundTechnology (https://freesound.org/s/727105/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-holy-01.ogg | 462095 "Sparkling Star 01.wav" | Freesound, by LilMati (https://freesound.org/s/462095/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-ice-00.ogg | 160420 "iceSpell.wav" | Freesound, by Relenzo2 (https://freesound.org/s/160420/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-ice-01.ogg | 683180 "Iceball" | Freesound, by NearTheAtmoshphere (https://freesound.org/s/683180/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-ice-02.ogg | 691005 "Icy Magic Cast" | Freesound, by DustyWind (https://freesound.org/s/691005/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-lightning-00.ogg | 530356 "Electricity.wav" | Freesound, by danielpodlovics (https://freesound.org/s/530356/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-lightning-01.ogg | 367960 "Zap.wav" | Freesound, by TRNGLE (https://freesound.org/s/367960/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-lightning-02.ogg | 108859 "Electro_Static.mp3" | Freesound, by FireSail_Labs (https://freesound.org/s/108859/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-poison-00.ogg | 202094 "Acid Bubbling.wav" | Freesound, by spookymodem (https://freesound.org/s/202094/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-poison-01.ogg | 777552 "Synthesized Goopy Sound" | Freesound, by IndyArts (https://freesound.org/s/777552/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-poison-02.ogg | 188384 "Slime attack or movement" | Freesound, by wubitog (https://freesound.org/s/188384/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-shadow-00.ogg | 659762 "Magic Spell 05 Remastered.wav" | Freesound, by LilMati (https://freesound.org/s/659762/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| cast-shadow-01.ogg | 657937 "Retro, Vampire Apparition, or Vampire Awakening.wav" | Freesound, by LilMati (https://freesound.org/s/657937/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-arcane-00.ogg | 406063 "Magic Strike.wav" | Freesound, by Aleks41 (https://freesound.org/s/406063/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-arcane-01.ogg | 442774 "Magic Spell" | Freesound, by qubodup (https://freesound.org/s/442774/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-arcane-02.ogg | 817464 "Magic Dispell" | Freesound, by qubodup (https://freesound.org/s/817464/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-arcane-03.ogg | 249817 "Magic Missiles.wav" | Freesound, by spookymodem (https://freesound.org/s/249817/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-crackle-00.ogg | 188038 "Fire Crackling" | Freesound, by AntumDeluge (https://freesound.org/s/188038/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-crackle-01.ogg | 422742 "Fire_Crackle_1.wav" | Freesound, by KieranKeegan (https://freesound.org/s/422742/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-fire-00.ogg | 442872 "Fire Magic" | Freesound, by qubodup (https://freesound.org/s/442872/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-fire-01.ogg | 442871 "Fire Spell" | Freesound, by qubodup (https://freesound.org/s/442871/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-fire-02.ogg | 539972 "Fire Burst Flash" | Freesound, by Za-Games (https://freesound.org/s/539972/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-fire-03.ogg | 563540 "Fire 2 - Rpg" | Freesound, by colorsCrimsonTears (https://freesound.org/s/563540/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-holy-00.ogg | 444491 "Short Choir" | Freesound, by Breviceps (https://freesound.org/s/444491/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-holy-01.ogg | 444455 "Magic chorus" | Freesound, by punisherdan (https://freesound.org/s/444455/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-holy-02.ogg | 363478 "Angelical.wav" | Freesound, by be_to1220 (https://freesound.org/s/363478/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-ice-00.ogg | 262635 "Ice Crack 1" | Freesound, by j_p_higgins (https://freesound.org/s/262635/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-ice-01.ogg | 624163 "ice_cracking_01.flac" | Freesound, by wwstudioswastaken (https://freesound.org/s/624163/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-ice-02.ogg | 177225 "Ice Hit 8.wav" | Freesound, by ecfike (https://freesound.org/s/177225/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-ice-03.ogg | 719973 "ICEBrk_Break04_InMotionAudio_FREESampleSunday" | Freesound, by InMotionAudio (https://freesound.org/s/719973/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-lightning-00.ogg | 136542 "ELECTRIC_ZAP_001.wav" | Freesound, by JoelAudio (https://freesound.org/s/136542/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-lightning-01.ogg | 536741 "Zap.ogg" | Freesound, by egomassive (https://freesound.org/s/536741/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-lightning-02.ogg | 657823 "Electric Shock 5 Hit" | Freesound, by The-Sacha-Rush (https://freesound.org/s/657823/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-lightning-03.ogg | 535952 "Electro_Hit_04.wav" | Freesound, by doudar41 (https://freesound.org/s/535952/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-poison-00.ogg | 773909 "Poison Squelch" | Freesound, by moogleoftheages (https://freesound.org/s/773909/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-poison-01.ogg | 752232 "Poison Burp Glitch Disruptor from fleurx_improv_00 by vekoN" | Freesound, by qubodup (https://freesound.org/s/752232/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-poison-02.ogg | 592947 "poison.mp3" | Freesound, by igroglaz (https://freesound.org/s/592947/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-shadow-00.ogg | 442825 "Dark Magic Loop" | Freesound, by qubodup (https://freesound.org/s/442825/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-shadow-01.ogg | 523204 "Magic Spell 09.wav" | Freesound, by LilMati (https://freesound.org/s/523204/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-shadow-02.ogg | 455207 "Magic Spell 04.wav" | Freesound, by LilMati (https://freesound.org/s/455207/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-steam-00.ogg | 90143 "steam_burst.wav" | Freesound, by pengo_au (https://freesound.org/s/90143/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-steam-01.ogg | 234782 "Steam/hiss" | Freesound, by wubitog (https://freesound.org/s/234782/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-steam-02.ogg | 442671 "Steam" | Freesound, by qubodup (https://freesound.org/s/442671/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-water-00.ogg | 398032 "Splash" | Freesound, by swordofkings128 (https://freesound.org/s/398032/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-water-01.ogg | 186748 "Splash-eau-goudron1.wav" | Freesound, by rombart (https://freesound.org/s/186748/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| element-water-02.ogg | 410335 "Water drop / Splash" | Freesound, by bxyorna (https://freesound.org/s/410335/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-bubble-00.ogg | 51745 "Bubbles.wav" | Freesound, by erkanozan (https://freesound.org/s/51745/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-bubble-01.ogg | 16738 "bubbles-03.aif" | Freesound, by kijjaz (https://freesound.org/s/16738/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-bubble-02.ogg | 96125 "Bubbles_Single2.wav" | Freesound, by BMacZero (https://freesound.org/s/96125/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-debuff-00.ogg | 788603 "Debuff Applied Enemy Game Ping" | Freesound, by el_boss (https://freesound.org/s/788603/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-debuff-01.ogg | 827664 "Negative Spell Effect" | Freesound, by qubodup (https://freesound.org/s/827664/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-debuff-02.ogg | 609025 "Power down 2 - Rpg" | Freesound, by colorsCrimsonTears (https://freesound.org/s/609025/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-debuff-03.ogg | 577960 "Power down - Rpg" | Freesound, by colorsCrimsonTears (https://freesound.org/s/577960/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-sleep-00.ogg | 528254 "Sleep" | Freesound, by LilMati (https://freesound.org/s/528254/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| status-sleep-01.ogg | 446581 "Snoring" | Freesound, by Nicolas4677 (https://freesound.org/s/446581/) | CC0 1.0 | HQ preview; trimmed, mono, cut to 1.6 s, loudness-normalized |
| ui-click-00.ogg | click1.ogg | Kenney "UI Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-click-01.ogg | click2.ogg | Kenney "UI Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-click-02.ogg | click3.ogg | Kenney "UI Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-click-03.ogg | click4.ogg | Kenney "UI Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-click-04.ogg | click5.ogg | Kenney "UI Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-select-00.ogg | select_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-select-01.ogg | select_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-select-02.ogg | select_003.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-select-03.ogg | select_004.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-select-04.ogg | select_005.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-confirm-00.ogg | confirmation_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-confirm-01.ogg | confirmation_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-confirm-02.ogg | confirmation_003.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-cancel-00.ogg | back_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-cancel-01.ogg | back_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-cancel-02.ogg | back_003.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-open-00.ogg | open_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-open-01.ogg | open_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-open-02.ogg | open_003.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-close-00.ogg | close_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-close-01.ogg | close_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-menu-close-02.ogg | close_003.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-buy-00.ogg | handleCoins.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-buy-01.ogg | handleCoins2.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-equip-00.ogg | beltHandle1.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-equip-01.ogg | beltHandle2.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-equip-02.ogg | clothBelt.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-hex-add-00.ogg | pluck_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-hex-add-01.ogg | pluck_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-hex-add-02.ogg | drop_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-hex-buy-00.ogg | confirmation_004.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| ui-hex-buy-01.ogg | maximize_004.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-step-00.ogg | footstep00.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-step-01.ogg | footstep01.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-step-02.ogg | footstep02.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-step-03.ogg | footstep03.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-step-04.ogg | footstep04.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-arrive-00.ogg | impactSoft_medium_000.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-arrive-01.ogg | impactSoft_medium_001.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-arrive-02.ogg | impactSoft_medium_002.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-camp-00.ogg | chop.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-camp-01.ogg | impactPlank_medium_000.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-rest-00.ogg | cloth3.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| road-rest-01.ogg | cloth4.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| item-chest-00.ogg | metalLatch.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| item-chest-01.ogg | doorOpen_1.ogg | Kenney "RPG Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| story-level-up-00.ogg | impactBell_heavy_000.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| story-level-up-01.ogg | impactBell_heavy_001.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| story-level-up-02.ogg | impactBell_heavy_002.ogg | Kenney "Impact Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| story-skill-find-00.ogg | glass_001.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| story-skill-find-01.ogg | glass_002.ogg | Kenney "Interface Sounds" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| battle-clutch-00.ogg | threeTone1.ogg | Kenney "Digital Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| battle-clutch-01.ogg | threeTone2.ogg | Kenney "Digital Audio" pack (https://kenney.nl) | CC0 1.0 | mono, trimmed, loudness-normalized |
| battle-wall-hit-00.ogg | battle-hit-blunt-02.ogg, camp-repair-00.ogg | "150 Combat Sound Effects" by untamedpixels (https://opengameart.org/content/150-combat-sound-effects) | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |
| battle-wall-hit-01.ogg | battle-hit-blunt-00.ogg, camp-repair-00.ogg | "150 Combat Sound Effects" by untamedpixels (https://opengameart.org/content/150-combat-sound-effects) | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |
| battle-wall-hit-02.ogg | battle-hit-blunt-01.ogg, camp-repair-00.ogg | "150 Combat Sound Effects" by untamedpixels (https://opengameart.org/content/150-combat-sound-effects) | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |
| battle-wall-break-00.ogg | battle-crit-03.ogg, battle-ko-00.ogg, battle-turn-03.ogg, camp-repair-00.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |
| battle-wall-break-01.ogg | battle-crit-03.ogg, battle-ko-01.ogg, battle-turn-03.ogg, camp-repair-00.ogg | "100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx) | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |
