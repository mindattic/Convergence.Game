# Sonniss picks to listen through (GG-T2909)

What `py -3.12 -I tools/sfx_import.py --dry-run` picks for each cue from `R:/Assets/Sonniss`, 2026-12-25. Nothing has
been imported and **nobody has listened to any of it**: the picks were made from file names, folders, length, loudness
and where in the clip the loudest moment falls. The queries live in
[`tools/sfx_src/cues.yaml`](../tools/sfx_src/cues.yaml). To swap a pick, change its query, or put the file's exact
path under `files:`.

How sure: **high** = the name says what the cue needs and the shape fits; **medium** = plausible, listen first;
**low** = a stand-in, the library has nothing closer. *Long* = the source runs past the cue's maximum, so only its
start is used. *Takes* = the source holds several takes and the cut may let a second one in.

Paths are shortened: `15`, `16`, `17`, `26` are the year folders and `18` is `.fetch/2018/unpacked`.

## The library as found

| Bundle | Audio files | State |
|---|---|---|
| 2015 | 661 | its readme says 646 files |
| 2016 | 637 | matches its readme |
| 2017 | 805 | count matches its readme, but 11 files are damaged (they start with zero bytes) |
| 2018 | 929 | unpacked, but still in the staging folder `.fetch/2018`; its readme (part 4) says 985; 1 file damaged |
| 2026 | 82 | part 1 of 5 only |
| 2019 to 2025, 2026 parts 2 to 5 | 0 | not there |

No damaged file is a pick or a runner-up. They are vehicle recordings (Chrysler Town & Country t1, M8 Greyhound t8,
Scarab 34 t2, two Renault Kangoo, three Renault Master), two Crystal Glasses tones (Huge 04, Tall Narrow 05),
`rain_umbrella_001_wide` and, in 2018, one VSCRL FX beach ambience. When the 2018 folder moves out of `.fetch`, the
same files are still picked, but their variant numbers can change, so move it before the real import.

## Licences

| Bundle | Terms |
|---|---|
| 2015 | No licence document in the folder. The readme says "ROYALTY-FREE SINGLE LICENSE", nothing more. |
| 2016, 2017, 2018 | One identical PDF. Any number of commercial projects, no attribution; games named. Not to be sold as they are, nor changed in order to claim authorship. Copies may be passed on to friends. |
| 2026 | A new text. Same use in games, and modifying is now allowed in so many words. It drops the right to pass copies on and **forbids any use for training AI**. |

All of them allow the sounds inside a shipped game. The 2015 bundle's terms are the least documented, and it supplies
many of the picks below.

## Weapons and hits

| Cue | Picks | Sure | Runners-up |
|---|---|---|---|
| `battle.clang` | 17 Weapon_Impact_Parry_01; 17 Plate_Impact_Hard_02; 15 Machete_Hit_Ring_001 (long); 15 Ilmarinen hammer, anvil, strike; 17 Metal_Plate_Hit_02_06 (long) | high | 15 Knife_Sword_Shing_001; 17 Metal_Hit_Crash_199 and _090; 17 Chainmail_Impact_Hard_03 |
| | 15 Knife_Sword_Hit_Multiple_003 (several quick hits in one second) | medium | |
| `battle.whoosh` | 16 Whoosh_Rod_Pole_022; 16 Whoosh_Cloth_Leather_Fight_174; 18 whoosh_weapon_knife_swing_04; 15 Action Swirl Whoosh 04 | high | 15 Whoosh_Swing_Fishing Pole_001; 15 Gorification metal knife swing 17 (quiet) |
| | 18 Whoosh_Source_Rope_03; 15 FencingFoil swoosh (quiet, has room sound) | medium | |
| `battle.miss` | 15 Hong Kong kit 1: Seq 2.27 whoosh #1, Seq1.15 whoosh #1; kit 2: Seq2.13 Whoosh 7, Spin Whoosh 2a (all under 0.4 s) | high | 15 HKAP2 Seq2.13 Whoosh 6; Seq1.2 Whoosh 5 |
| `battle.hit.slash` | 17 SH101_Sword Attack_004; 15 Gorification medium blade wet impact 6 | high | 15 GORE Chop 02 (very quiet); 26 Sword Slide Cuts (six takes in 12 s) |
| | 15 Flesh_Cut_Watermelon_001 (takes); 15 Slice_Crunchy_002 (takes: a second slice after half a second) | medium | |
| | 18 Disembowel_Gore_5; 18 Shovel_Whoosh_Impact_Gore_1 (a shovel, but it has the swing and the wet hit) | medium | |
| `battle.hit.pierce` | 16 Stab_Punch_Hit_136; 16 GAF stab_medium_10; 18 GORE Impact stab dagger (takes) | high | none: these six are every stab in the library |
| | 15 Gorification large blade stab: hard 1, hard 4, medium 14 (quiet recordings, and the blade is pulled out again) | medium | |
| `battle.hit.blunt` | 17 punch_general_body_impact_03; 17 punch_blocked_02; 17 punch_grit_wet_impact_05; 18 Deep Punch 02 | high | 17 bullet_impact_body_thump_02; 15 HKAP2 Seq2.13 Hit 3; 15 wood beating flesh (very quiet) |
| | 15 Hong Kong kit 1 Seq 2.1 Hit #3; kit 2 Seq1.1 Hits 4 (film kung-fu hits) | medium | |
| `battle.hit.slam` | 18 Body Slam Floor 08; 18 Impact Large Space 02; 18 Impact Dark Bass 05 | high | 17 punch_heavy_huge_distorted_01; 17 Impacts_063; 16 Impact_Boom_Distorted_02 |
| | 16 High Impact med_dark_001 (long) | medium | |
| `battle.hit.claw` | 15 GORE Fast Rip 01 (takes); 16 Crunch_Rip_024 (long; a louder part comes after the cut) | medium | 18 Cotton Rip; 15 Tear and Break 12 (peaks late); 15 small blade rip and gouge (very quiet) |
| | 16 nails_on_towel_single_003; 15 bone break and flesh tear dry, soft 5 | medium | 16 nails_on_velvet_single_002 |
| `battle.hit.bite` | 18 Monster Bite 3 | high | 15 GORE Snap 05 (very quiet); 16 BiteCreakBloodJuicy_002 (its bite comes 1.6 s in) |
| | 15 Celery, Bite, Bone 07; 15 Leeks, Bone, Crack 13; 15 Juicy Burst 03 | medium | 15 Bread, Bite, Crunch 21 |
| `battle.hit.sting` | 16 CorpseInsect_01; 15 crunchy flesh impact and blood squirt, hard 8; 15 Punch_Spurt Blood_001 | low | 17 Acid, Drop, Sizzle 03; 15 UI_Splat_01 |
| `battle.hit.lash` | 16 Swoosh_Rope_Whip_075 | medium | 18 Whoosh, Whip By, Airy to Whine |
| | 18 WristRocket slingshot slap 7; 18 Face Slap Hard 04 (0.12 s) | low | no real whip crack in the library |
| `battle.hit.projectile` | 18 Crossbow Arrow Hit 2; 17 bullet_impact_body_thump_02 | high | 26 Spear And Stick Impact (17 hits in 11 s) |
| | 18 Bullet Impact 22 (a bullet, for the riflemen) | medium | 17 bullet_impact_concrete_brick_01 |
| | 15 Cartoon Arrow 09 (may sound comic) | low | 15 Cartoon Arrow 44 |
| `battle.hit.magic` | 18 electric_surge_blast_04 (long); 17 Magic Effect-000 (long) | high | 18 water_blast_projectile_spell_03 |
| | 15 Heavy Magical Explosion 03 (long); 18 Impact Abstract 05 (long) | medium | 18 blaster_laser_boom_zap_08 |
| `battle.crit` | 15 bone break wet juicy, hard 2; 15 flesh and bone crunch, hard 5 (quiet) | high | 15 Bone Cracking 34 (loudest at 0.5 s); 15 bone crunch wet, hard 4 |
| | 15 Bone Cracking 18 (loudest at 0.2 to 0.3 s: may land late on a hit) | medium | 18 GORE Crack bones with tension (long build-up) |
| `battle.shatter` | 15 Glass_Break_Pane_005; 17 Glass, Shards, Smash; 15 Glass_Break_Vase_003 | high as glass | 17 SH101 Pane_004; 17 Window, Small, Break; 15 ChampagneBottle_003 |

`battle.shatter` also plays when a weapon or armour breaks. All three picks are glass; a metal snap needs its own cue.

## Creatures and voices

| Cue | Picks | Sure | Runners-up |
|---|---|---|---|
| `battle.death` | 16 Monster_Pain_Death_121; 17 troll_monster_death_01 (long); 17 Creature_Alien_Death_01; 18 TwinHead_Death_03 (long) | high | 17 troll_monster_hurt_pain_01; 18 bear_pain_hurt_groan_01 |
| | 17 voice_male_b_death_low_09 (long: 5.6 s, may stop mid-groan); 17 Creature_Monster_Pain_01 (pain, not death) | medium | 16 Male_Shout-of-Pain_132 |
| `battle.warcry` | 17 voice_male_b_battle_shout_short_09; 15 GROUP Battle Cry 03 (long, a crowd) | high | 26 Warrior Elf Princess Aggressive Yell; 26 Warrior 'Ai yah' 2 |
| | 16 GAF War Unit, Solo Man 5, Charge Attack (long); 16 Male_Grunt-Shout_317 | medium | 16 GAF Small Crowd Mixed, Shout Charge Attack |
| `battle.taunt` | 17 troll_monster_taunt_03 (long); 16 Monster_Roar_Growl_164; 15 Growl Dry 14 | high | 17 troll_monster_growl_long_05; 18 DRY_Raptor_roar_08; 15 Creature Roar 13 |
| | 18 Monster Growls 4 (takes) | medium | 18 Behemoth_Talk_04 |

## Spells and elements

| Cue | Picks | Sure | Runners-up |
|---|---|---|---|
| `battle.cast` | 18 casting_charge_matter_grow_04 (swells to its end); 18 Elemental Neutral Cast Single_2 (long) | high | 18 dark_portal_wind_effect_04 (peaks just before the cut) |
| | 17 GHOSTS Spell Hocus Pocus 2 (long, quiet); 18 Elemental Powder Movement_6 | medium | |
| `battle.heal` | 18 Ascending Harp Glissando (long) | high | 26 Magic Christmas Bells 2 (very quiet); 16 TextureWindChimeKeys_003 (keys); 18 Bell_10_b |
| | 18 BELL TREE UP DOWN (first 2.5 s of over a minute); 18 sci-fi power_up_flash_01 | medium | 18 retro_powerup_collect_11 |
| `element.fire` | 18 torch_whoosh_20; 18 Designed Fire, Impacts, Large ignition 03 (long) | high | none short enough: the rest are fire beds |
| | 18 Firestorm Flamer set_1 (long, a flamethrower); 18 Designed Fire Swooshes 34 (louder part after the cut) | medium | |
| `element.ice` | 18 ice_freeze_crack_04; 17 Iceberg, Designed, Shatter 08 (long) | high | 16 Ice_smash_light_02; 17 ICE Thin Smashed Brittle 55; 18 Designed Ice HIT26 (quiet) |
| | 18 KETTLEBELL SMASH DEBRIS 02; 17 Ice, Block, Crack, Distant 03 | medium | 16 axe_ice_005 |
| `element.lightning` | 18 thunder_mountainous_big_crack_02; 18 thunder_strike_03; 18 thunder_clap_04 (all long) | high | 18 blaster_laser_boom_zap_08; 18 Water and Electricity 7 |
| | 18 High Voltage Electric Arcs 2 (long, a buzz more than a strike) | medium | 18 Damp Electric Shock 8 |
| `element.poison` | 18 Elemental Acid Cast_2 (long) | high | 18 snake_hiss_03; 15 Borax Slime 16 and 22 |
| | 17 Acid, Drop, Sizzle, Corrosion 03 (takes); 18 Elemental Water Bubbles Big_4 (long) | medium | 18 GORE Wriggle squishy slime (quiet) |
| `element.water` | 18 water_blast_projectile_spell_03; 26 Water, Liquid Impact, Hit 04 | high | 18 Bath Tub Splashes; 15 Splash_Dive_002 |
| | 18 underwater_splash_large_06 (long, may sound muffled) | medium | 18 explosion_underwater_blast_04 |

## Ambience and UI

| Cue | Picks | Sure | Runners-up |
|---|---|---|---|
| `ambience.village` | 17 Philippines, Village quiet, chicken and hen, early morning; 17 Jordan, Village in a canyon, voices and horses (real speech) | medium | 17 Morocco, Village early morning, birds; 17 Philippines, insects, birds, dogs |
| `ui.click` | 18 User Interface Click Button 25; 18 ExoInterface Cursor Click 25; 18 GLITCH UI Clicks dry_11 | high | 15 UI_GlassTicks_25; 16 button_on_off_064 |
| `ui.confirm` | 18 ExoInterface Action Confirm Long 05 (long, cut at 1.0 s) | medium | 18 Data Stream Confirm 01; 15 confirm_beepy_02 (louder part after the cut) |
| | 17 Notification_Bridge Operation 01 | medium | 16 ARCADIA_Notification01 |
| `ui.error` | 16 ARCADIA_Error03; 18 Negative_Notification_25 | high | 16 Menu-AccessDenied_35; 17 Interface Beeps Deny |

## Loudness

Each pick was put through the importer's trim, cut and loudness steps in memory, with nothing saved. Most land within
about 1.5 dB of their class target. Sharp, quiet recordings stop short at the peak limit and come out 3 to 4.5 dB under
it: the Gorification stabs, `Cartoon Arrow 09`, `CorpseInsect_01`, the blood squirt, Fast Rip and `Electric Arcs 2`.
