# Ability roster: four unique actives per hero

Design doc for GG-T3496 (epic GG-T3499, "Streamline: sliding first"). Part 1 (GG-T3507) is the
foundation: the counter taxonomy, the threat map and one owner for every shared active. Parts 2-5
(GG-T3508..GG-T3511) fill the per-class rosters in seven batches using the conventions in section 4.
The apply tickets (GG-T3512..GG-T3518) change content; this doc changes nothing by itself.

**Owner goal (2026-12-19).** Every hero class has exactly 4 active abilities to unlock, none shared
with another hero class. Stages are built around counters, so the player swaps heroes per stage:
poison-casting frogs want a party with Antidote or poison immunity, amphibians want lightning.
Pillars this serves: 95% of play is sliding the hero (actives are the prepared exception, not the
main verb); every foe has a counter you can prepare ("prepare or brute force"); feel over realistic
math (a counter should be obvious and decisive, not a 7% edge).

**Scope.** "Active" means an ability of Kind `Skill` or `Spell` in a hero class's `Abilities`.
Passives and Reactives (status immunities such as `poison_ward`) stay outside the four and are the
second way to answer a status (C2). Items are the third way: the Merchant's flasks, Purifying Salts
and Disarm Kit (BIBLE §3.3.1) still guarantee "there is always a way" when the party lacks the hero.
Enemies keep every ability they use today, retired or not.

**Data at writing (2026-12-19, `Assets/Convergence/Resources/Content`).** 294 classes: 70 heroes
(Team `Hero`), 224 enemies. 314 abilities: 133 Skill, 94 Spell, 40 Passive, 36 Reactive, 11 Item.
Heroes carry 5-15 actives each; 183 distinct actives sit on heroes: 81 on one hero only, 102 shared
(quicken on 50, cleave 41, war_cry 40). 4 × 70 = 280 slots are needed.

## 1. Counter taxonomy

Seventeen counter themes (C1-C17) and three support tags (S1-S3). Every hero active in the
finished roster carries exactly one code. A counter theme answers a named threat in section 2; a
support tag is useful everywhere but answers nothing in particular.

| Code | Theme | What it does in play | Hero actives today (examples) | Fallback without the hero |
|---|---|---|---|---|
| C1 | Cleanse | Strips debuffs from allies: poisoned, blinded, silenced, slowed, rooted, asleep, frozen, burning | `antidote`, `rejuvenate`, `fieldeng_patch`, `aegiswardens_cleansingvigil`, `tempoweave_swap`, `warden_reveille`, `doctor_triage`, `shake_it_off` | Healing items; Purifying Salts clear the ground (slime, mire, quicksand, poison cloud) |
| C2 | Ward and status immunity | Stops the hit or the status before it lands: ward/protection, or a passive immunity | `aegiswardens_preemptiveward`, `vanguard_bulwark`, `primalpack_denmother`, `warden_barrier`; passives `poison_ward`, `pure_spirit`, `steadfast`, `infernal_hide`, `frostborn` | Gear resistances (Sunfire Amulet) |
| C3 | Fire | Fire damage, Burning; breaks Frozen and Wet; clears slime trail, venom snare, miasma, slime, ice; oil becomes a firewall | `fireball`, `meteor`, `firewall`, `flame_lance`, `operative_timebomb` | Fire Flask |
| C4 | Ice | Ice damage, Frozen, Slow; clears mire, quicksand and fire tiles; floodwater freezes to ice | `frost`, `drifter_frostnova`, `tempoweave_stumble`, `undertow`, `drench` (soaks, no damage) | Frost Flask |
| C5 | Lightning | Lightning damage, ×1.5 on Wet; beats Poison and Arcane resistance; sets off shock mines; EMP hits only Tech | `bolt`, `shock_wave`, `fieldcaster_trapline`, `fieldeng_mine`, `technician_emp`, `tinkerer_magnetize` | Storm Flask |
| C6 | Holy | Holy damage; beats Dark resistance; clears poison cloud | `aegisguard_judgment_of_warding`, `herald_lifegift` (heal) | Blessed Flask, Holy Water (drop) |
| C7 | Dark | Dark damage, Blinded; beats Holy and Arcane resistance | `blackwitch_shadowbolt`, `hexweaver_curseoffate`, `hex_shot`, `drain_life` | Shadow Flask |
| C8 | Arcane | Arcane damage goes around armour plates; Silenced; beats Physical resistance | `spellblade_overchannel`, `ninja_fang` (caster's element), `stasis` | Mana Flask |
| C9 | Poison and wounds | Damage over time for big-HP foes; never on Constructs, golems or cyber zombies | `poison`, `opportunist_exploit`, `attrition_bloodletting`, `hexweaver_festeringmark` | Venom Flask |
| C10 | Silence and interrupt | Stops a telegraphed charge or a caster: Silenced, or the foe's turn slides back | `silence`, `disrupt`, `duelist_cut_the_casting_hand`, `deathguard_mana_siphon`, `fieldeng_mine`, `pinning_shot`, `stasis` | Mana Flask (fair chance of Silenced) |
| C11 | Guard-break | Breaks armour plates, shreds, or pays off on a broken guard | `sunder` (shatters even Unyielding), `ripper_flay`, `slasher_rending_slash`, `brawler_guard_break`, `duelist_decisivecut` | Arcane or element flasks go around plates (validator rule 4) |
| C12 | Displacement | Shove, pull, swap: drags kiters into a pincer, pushes foes into walls, hazards and each other | `shield_bash`, `shove`, `grappling_hook`, `juggernaut_war_stomp`, `juggernaut_overrun`, `brawler_wide_cleave`, `undertow`; `drifter_float` lets Heavy foes move | none (positional) |
| C13 | Mobility | Moves the hero over or out of hazards and onto pincer tiles: teleport, vault, dash, prone | `teleport`, `lancer_polevault`, `skirmisher_runningriot`, `skirmisher_hitandrun`, `prone`, `assassain_shadow_swap` | Disarm Kit, Purifying Salts |
| C14 | Reach | Hits any foe in sight: answers fliers and kiters that never stand still for a pincer | `ranged_quickshot`, `skirmisher_retreat_shot`, `grappling_hook`, `hexstalker_flare_shot` | Any flask (thrown, picks a tile) |
| C15 | Tempo | Moves turns: Quicken our side, Slow, Sleep or pin theirs | `quicken`, `haste_field`, `slow`, `sleep`, `combobrawler_knockoutcombo`, `tactician_countermarch`, `sprint` | Potions of haste, if any (none sold today) |
| C16 | Taunt and protect | Forces foes onto a tank so they cannot reach the squishy backline | `taunt`, `primalpack_challenge`, `warlord_battle_cry`, `duelist_guardstance`, `war_cry` (S1-like party buff) | none (positional) |
| C17 | Blind | Lowers a foe's accuracy: answers crit supporters and berserkers | `shadowstep_smoke_veil`, `berserker_skullrattle`, `skirmisher_blindside`, `wildchild_howl`, `ranged_suppressingfire` | Shadow Flask |
| S1 | Sustain | Heals and regen; good in every stage, answers no one threat | `heal`, `mass_heal`, `regen`, `aegisguard_hands_of_mercy`, `whiteninja_moonlit` | Healing Potion |
| S2 | Bar economy | Fills or steals the party's AbilityCurrency bar (Aura is lore only) | `steal`, `mug`, `meditate`, `fieldeng_overdrive` | none |
| S3 | Brute force | Raw damage: the "brute force" half of the pillar | `cleave`, `berserker_wildswing`, `combobrawler_onetwoflurry` | Hand Grenade |

**Why these seventeen.** Each counter maps to something the data already makes foes do (a status
they inflict, a resistance or weakness they author, a field such as `Plates`, `Heavy`, `Trail`,
`Brain` or `AttackRange`) and to a tool the engine already resolves (`RemovesDebuffs`,
`ShattersPlate`, `Pull`, `Knockback`, `IsTeleport`, `OnlyVsTag`, `ApplyBuff`). Dispel (taking boons
off foes) is listed in section 2.2 as a gap rather than a theme because only one hero active
(`thief_swipeboon`) does it. Anti-undead folds into C6 Holy; shield-break folds into C11.

**One rule from feel over math.** A counter answers a threat when it turns the fight, not when it
shaves a few percent: a ×1.5 weakness, a status that stops the threat's turn, or a tool the foe has
no answer to. C-codes with only a damage-type tag (Fire on a foe with no Fire weakness) do not
count as an answer in section 2.

## 2. Threat map

Which enemy classes, tags and stage themes each counter answers. Families are named by class-id
stem (`frog` = `frog00`..`frog03`). Stage themes are `stages.json` `Theme` values plus the matching
`battles/<theme>/` hunts; test stages are left out.

| Code | Answers (enemy classes) | Data that makes it the answer | Stage themes |
|---|---|---|---|
| C1 Cleanse | Poison: `frog`, `toad00`, `lurker`, `naga00`, `arkgravenaga`, `scorpion`, `skelepede`, `hoarfrostpede`, `corpse`, `hag` (charge_miasma). Blind: `ganger`, `bat`, `flyingmonkey`, `vulture`, `sandmaw`, `greatsandmaw`, `heavytrooper01`. Silence: `cyberzombie`, `techgremlin00/02`, `phantom`, `harpy03`, `cultist01`. Root: `treegolem`, `heartwoodcolossus`. Sleep: `capling`. Slow: `slime`, `marshshambler`, `undead`, `ghost`, `gravestone`, `icemauler`, `wraithknight02`, `hierarch`. Frozen: `icemauler`, `yeti`. Burning: `demonlord`, `ashfelltyrant`, `infernalist01`, `hellspawn01` | `OnHitBuff`, `Support.Effect` Status | every theme; swamp and desert most |
| C2 Ward and immunity | Same statuses as C1, before they land; big single blows of `cyclops`, `oni`, `minotaur04` (Berserker brain) | `ImmuneBuffs` exists for foes; heroes get immunity passives | swamp (poison), cave and cityruins (silence) |
| C3 Fire | Weak ×1.5: `wraithknight01-03`. Ice foes with no authored weakness yet: `icemauler`, `yeti`, `hoarfrostpede`. Tiles: `slime` trails, ice, miasma, venom snare | `Resistances` Fire 1.5; `elements.json` Fire `Tiles`, `Breaks` frozen | cave, cityruins, morrowsshadow; greenvalley slime trails |
| C4 Ice | Weak ×1.5: `infernalist01-04`, `hellspawn01-04`. Tiles: `marshshambler` mire, `sandmaw`/`greatsandmaw` quicksand, fire tiles, floodwater | `Resistances` Ice 1.5; `Trail`; Ice `Tiles` | desert, morrowsshadow, swamp |
| C5 Lightning | Weak ×1.5: `harpy01-03`, `heavytrooper01-04`, `minotaur01-04`, `ward_engine`. Wet ×1.5: anything soaked by `drench`/`undertow` or by `tidestrider`'s hit. Tech (EMP): `mechaarmor`, `purpleprototype`, `techgremlin`, `cyberzombie`, `ward_engine`. Beats Poison resist (`heavytrooper` ×0.5) and Arcane resist (`cultist`, `minotaur` ×0.5) | `Resistances` Lightning 1.5; `Exploits` wet; `OnlyVsTag` Tech | greenvalley, lanternroad (harpies, minotaurs); cave, cityruins (troopers); desert (Tech); swamp (Wet) |
| C6 Holy | Weak: `lich` ×1.75, `voidsentinel` ×1.5. The other 18 Undead-tagged foes have no Holy weakness yet (gap) | `Resistances` Holy | swamp (lich), cave and morrowsshadow (void sentinel) |
| C7 Dark | Weak ×1.5: `cultist01-03`. Beats Dark-resisting `lich`, `voidsentinel` only via Holy; beats Arcane-resisting cultists and minotaurs | `Resistances` Dark 1.5 | cave, cityruins, morrowsshadow |
| C8 Arcane | Plated foes (spells go around plates): `soldier`, `ceramicknight`, `mechaarmor`, `templar`, `captain`, `moorcaptain`, `heavytrooper04`, `crystalbrute`, `anchorhulk`, `ironbarkgolem`, `minotaur02`, `voidsentinel`, `shardcaller`, `chainwarden`, `hookthrower`, `tidestrider`, `holdwright`, `holdram`, `holdmarksman`. Beats `ward_engine` Physical ×0 | `Plates`; Arcane `Counters` Physical | greenvalley, desert, cave, cityruins, bloom |
| C9 Poison and wounds | Big-HP foes with no poison immunity: `cyclops`, `oni`, `mountaintroll`, `minotaur`, `werewolf00`, `greymane`, `yeti`, bosses `demonlord`, `ashfelltyrant`, `greatsandmaw`. Useless on `ceramicknight`, `cyberzombie`, `treegolem`, `ironbarkgolem`, `heartwoodcolossus`, `cathedralcolossus`, `ward_engine` (×0, immune) | `Resistances` Poison 0.0 marks who it skips | lanternroad, desert, morrowsshadow |
| C10 Silence and interrupt | Telegraphed charges: `captain`/`collector`/`moorcaptain` (rally), `hag` (miasma), `icemauler`, `mechaarmor` (thunder), `templar` (smite), `chronomancer`, `hierarch`, `harpy02`, `voidsentinel`, `lich`, `infernalist02/03`, `heavytrooper02-04`, `wraithknight03`, `cultist`, `hellspawn03`, `demonlord`, `ashfelltyrant`. Casters: Caster tag (`chronomancer`, `shardcaller`, `gloommender`, `hierarch`, `lich`, `stormcaller`); `Support.Effect` Cast (`hag`, `lich`, `infernalist02`, `hellspawn03`) | `charge_*` abilities; `Caster` tag; `Brain` Commander | every theme from greenvalley's captains on; cityruins and swamp most |
| C11 Guard-break | Same plated list as C8; `collector` (Unyielding, only `sunder`); Guardian brain (`ceramicknight`, `templar`, `icemauler`, `ward_engine`); Protection supporters (29 foes) | `Plates`, `Unyielding`, `Brain` Guardian | greenvalley, desert, cave, cityruins, bloom |
| C12 Displacement | Kiters to pull in: `hag`, `mechaarmor`, `chronomancer`, `harpy02/03`, `infernalist02`, `heavytrooper01/03`, `cultist02`. Sentinels to push off: `gravestone`, `bonepile`, `nagaegg`. Heavy foes need `drifter_float` first: `mechaarmor`, `ward_engine`, `mountaintroll`, `treegolem`, `ironbarkgolem`, `heavytrooper02`, `minotaur02`; raging minotaurs are Heavy too | `Brain` Kiter/Sentinel; `Heavy`; `raging` | swamp (hags), cave, cityruins, lanternroad |
| C13 Mobility | Hazard ground: `marshshambler` mire, `sandmaw` quicksand, `slime00/01` trail, `spireburrower`/`pitlurker` cracking floor, `tidestrider` rising tide, `anchorhulk` anchor pull, `crystalbrute` shard strike; death marks (`crystalbrute`, `bloatdrowner`, `pitlurker`, `duskstalker`, `holdmarksman` barricade); Ambusher brain; rooted heroes | `Trail`, `RuleImmune`, `OnDeathRule`, `Brain` Ambusher | swamp, desert, cityruins, cave |
| C14 Reach | Fliers: `bat`, `flyingmonkey`, `vulture`, `harpy01-03` (Erratic/Skirmisher, move 2). Range-3 kiters: `hag`, `swampmistress00`, `chronomancer`, `harpy03`, `lich`, `heavytrooper01`, `holdmarksman`, `shardcaller`, `hookthrower`, `stormcaller`, `lampsnuffer`. Burrowing `scorpion` resurfacing | `Flying` tag; `AttackRange` 3; `Brain` Kiter | greenvalley, lanternroad, bloom, swamp |
| C15 Tempo | Haste supporters: `mannequin`, `techgremlin01`, `chronomancer`, `harpy02`, `heavytrooper03`, `minotaur01`, `hellspawn02`, `mockingecho`. Fast brains: Skirmisher, Hopper (`frog`, `rabbit`, `wildgoat`). Bombers to keep away: `cyberzombie` (DeathBurst 14). Berserkers to put to sleep (not the 22 sleep-immune constructs) | `Support.Effect` Haste; `Brain`; `DeathBurst`; `ImmuneBuffs` sleep | lanternroad, cave, cityruins |
| C16 Taunt and protect | Backline hunters: Squishy (`ganger`, `goblinthug00`, `scorpion`, `steppinrazor`), Weakest (`hag`, `lurker`, `purpleprototype`, `reaper`, `swampmistress00`), Caster-targeting (`phantom`, `harpy03`, `heavytrooper03`, `hellspawn03`), Stalker (`fox`, `duskstalker`, `phantom`) | `Targeting` Squishy/Weakest/Caster; `Brain` Stalker | greenvalley (gangers), desert (razors), swamp (lurkers) |
| C17 Blind | Crit supporters (77 foes, `Support.Effect` Crit); Berserker brain (`cyclops`, `oni`, `werewolf00`, `minotaur04`, `holdram`, `spireshover`, `greymane`); Hunter brain | `Support.Effect` Crit; `Brain` | lanternroad, cave, greenvalley |

### 2.1 What each stage theme asks for

| Theme | Headline threats | Counters a party wants |
|---|---|---|
| greenvalley (Tithe Moors, tutorial) | slime slow and trails, frog poison, bat and ganger blind, plated soldiers and ceramic knights, undead slow, harpies and minotaurs, tree golem roots, ward engine | C1, C5, C8/C11, C14, C16 |
| lanternroad | wolves, cyclops and oni berserkers, minotaurs, harpies, flying monkey, mountain troll (Heavy) | C5, C17, C15, C14, C9 |
| desert | infernalists and hellspawn (Ice-weak, burn), sandmaw quicksand, scorpion and skelepede poison, mecha/prototype/gremlins (Tech), plated soldiers, crystal brute | C4, C1, C5 (EMP), C11, C13 |
| swamp | frogs, toad, naga, lurkers (poison); hags (poison cloud, range 3); marsh shambler mire; lich; storm caller and tide strider (Wet); ghost | C1/C2, C5 with Wet, C10, C6, C13, C12 |
| cave | cultists (Dark-weak), heavy troopers (Lightning-weak), cyber zombies (bombers, silence, poison-immune), ice mauler, yeti, hoarfrostpede, wraith knights (Fire-weak), void sentinel, anchor hulk, ironbark golem | C7, C5, C3, C6, C11, C1, C15 |
| cityruins (cathedral) | cathedral colossus, templars (heal and cleanse supporters, plates), ceramic knights, cyber zombies, undead, phantom (silence), heavy troopers, minotaurs, hierarch | C11/C8, C10, C1, C5, dispel (gap) |
| bloom | tree golems (root, Heavy, poison-immune), heartwood colossus, templars, wolves, harpies, phantom | C1, C11, C10, C14 |
| morrowsshadow | infernalists, hellspawn, cultists, wraith knights, void sentinel, demon lord and ashfell tyrant (burn, fireball charge), dusk mimic, scorpion and skelepede | C4, C3, C7, C6, C10, C1 |

### 2.2 Threats with no counter yet

Gaps for GG-T3522 (enemy counter tags), GG-T3523 (counter stages) and the batch authors.

1. **Amphibians are not weak to Lightning.** Fixed (GG-T3522): all 11 Aquatic foes author Lightning 1.5. The owner's own example. `frog`, `toad00`, `naga00`,
   `arkgravenaga`, `tidestrider`, `stormcaller`, `bloatdrowner` (Aquatic tag) author no Lightning
   weakness; only a Wet target takes ×1.5. Recommendation: Aquatic foes start Wet or author
   Lightning 1.5 (GG-T3522).
2. **Undead are not weak to Holy.** Fixed (GG-T3522): all 18 other Undead author Holy 1.5 (lich keeps 1.75). Only the `lich` (and the Construct `voidsentinel`) fear Holy; the other 18
   Undead (`undead`, `ghost`, `wraithknight`, `skelepede`, `cyberzombie`, `bloatdrowner`,
   `hoarfrostpede`) do not. And C6 has one staple owner (Knight). Batches must add Holy actives.
3. **Ice foes are not weak to Fire.** Fixed (GG-T3522): `yeti`, `hoarfrostpede` now tagged IceAffinity; all 3 author Fire 1.5. `icemauler` (IceAffinity), `yeti`, `hoarfrostpede` author no
   Fire weakness; only wraith knights do.
4. **Plants are not weak to Fire.** Fixed (GG-T3522): all 8 PlantBased foes author Fire 1.5. `treegolem`, `ironbarkgolem`, `heartwoodcolossus` (PlantBased)
   resist poison but fear nothing; bloom has no elemental lever.
5. **Flying means nothing in rules.** Needs an engine rule: proposed GG-T3526. The Flying tag only goes with Erratic/Skirmisher brains and
   move 2. C14 answers them by reach, but no rule makes a flier fear a shot or a hook. Recommendation
   (GG-T3522): a flier hit by a C14 active or pulled by `grappling_hook` is grounded for its next turn.
6. **No dispel staple.** Shared boon-strip active proposed: GG-T3527. 29 foes lend Protection, 6 Ward, 6 Regen, 6 Empowered, 8 heal and 4
   cleanse (templars, `cultist03`). Only `thief_swipeboon` takes a boon off a foe. Batches should
   add 2-3 dispel actives (a C11 or C8 owner is the natural home).
7. **True-wound charges ignore wards.** Proposed: GG-T3528. `charge_soulfire` (lich), `charge_hellfire` (infernalist02)
   and `charge_hook_line` skip C2 entirely; only C10 interrupt answers them. Fine by design, but each
   stage with one must field an interrupt-friendly layout.
8. **Commanders and egg healers.** `nagaegg` heals its boss and is immune to every status; it is
   answered only by damage (S3) or Arcane/element reach. `duskmimic` and `mockingecho` copy or haste
   and have no specific counter.
9. **Burrowing.** `scorpion_burrow` makes the scorpion untargetable; area hits on its marked tile
   are the only answer and no active says so on its card. Hero half closed (5.7):
   `hexstalker_flare_shot`'s `RevealTiles` forces a burrowed foe up early.
10. **Ranged dispel reaches only Protection and Ward.** Found in 5.1. Ranged `marked` (its `Cancels`)
   takes Protection and Ward off; Empowered, Regen and Blurred come off only through an adjacent
   `StealsBoon`, so a Regen or Empowered supporter behind its line (templars, `cultist03`) can only be
   dispelled in melee. Answered in 5.4 by `redmage_dispel` (`StealsBoon` at range 3) if GG-T3515
   lets `SwipeBoon.Can` honour `MaxRange`.

### 2.3 Counter stages in the shipping storyline (GG-T3523)

Owner: stages are built around counters so the player swaps heroes per stage. Survey of every stage
in `cdos` (eight regions, in chapter order), scored by the share of fielded foes (all waves) that
carry each threat from section 2. A stage **demands** a counter when half or more of its foes carry
the threat, or its boss does. Every region already has one, so no stage, encounter or battle file was
changed and no intro text was added (decided under the owner's delegation; why: hand-crafted stages
that already fit are kept, and changing a fight's make-up needs a test-room feel pass, GOLDEN RULE).

| Region (chapter) | Stage | Foes that set the test | Share | Counter demanded | Brought by (how the hero is got) | Available by then? (GG-T3598) | Unlocks in time? (GG-T3621) |
|---|---|---|---|---|---|---|---|
| greenvalley (1) | `greenvalley-04`, `greenvalley-05` (holds) | `soldier`, `holdwright`, `holdmarksman`, `holdram` behind barricades, all plated | 71%, 76% plated | C11 Guard-break / C8 Arcane | `sunder` (barbarian, Starter); any pincer on an open side | Yes: barbarian Starter (default party); Merchant flasks (tier 2 after `greenvalley-03`, earlier as the stage's NeededCounter) | No hero answer yet, item covers it: `sunder` is the barbarian's 4th active (level 11) and the stages are level 2-3; the Mana Flask and element flasks go around plates (tier 2 after `greenvalley-03`, or as NeededCounter) and pincers work. Left as is; `sunder` is known long before `cathedral-01` |
| greenvalley (1) | `greenvalley-01` wave 3 | `frog00-02` (Toxic Skin poisons the attacker; Aquatic, Lightning 1.5) | one wave | C1 Cleanse (taster) | `antidote` (alchemist, Camp NPC); cleric party cleanse (Starter) | Yes: Antidote item, Merchant tier 1 from the start; cleric Starter. (The alchemist is a Camp keeper only, never a party hero: `antidote` the ability is not the answer, the item is) | Item covers it: the cleric's cleanse `aegiswardens_cleansingvigil` is its 2nd active (level 3), not known at level 1; the Antidote (Merchant tier 1) answers the taster. Left as is |
| bloom (2) | `bloom-06`, `bloom-10` (boss `heartwoodcolossus`) | `treegolem` roots on hit, PlantBased Fire 1.5, poison-immune | 68%, 53% root | C1 Cleanse (root), C3 Fire | cleric cleanse (Starter); `raider_torch` (raider, Mercenary); Fire Flask | Yes: cleric Starter; Fire Flask (Merchant tier 2). Raider only after the Mercenary board (`lanternroad-03`, chapter 3), so later | Yes: cleric cleanse is 2nd (level 3) and the stages are level 8-10. `raider_torch` is the raider's 3rd (level 6); a Mercenary arrives at the roster's average level (11+), so knows it |
| lanternroad (3) | `lanternroad-01`, `lanternroad-02` | `oni`, `cyclops`, `werewolf00`, `steppinrazor` berserkers and crit supporters, `bat`/`flyingmonkey` fliers | 73%, 78% | C17 Blind, C14 Reach | `shadowstep_smoke_veil` (blackninja, Wanderer); Shadow Flask | Yes: Shadow Flask (Merchant tier 2). blackninja is a lanternroad/desert local Wanderer (25% a stage, 1 of 8 locals) - chance, not promised | Yes: `shadowstep_smoke_veil` is the blackninja's 2nd (level 3); a Wanderer joins at the stage's level (11+), so knows it. Shadow Flask besides |
| lanternroad (3) | `lanternroad-04`, `lanternroad-08` | `harpy01-03`, `minotaur01-04` (Lightning 1.5) | 70%, 66% | C5 Lightning | `bolt` (operative, Wanderer), `shock_wave` (technician, Wanderer); Storm Flask | Yes: Storm Flask (Merchant tier 2). blueninja (`blueninja_thunderclap`) local Wanderer here; bluelion/wildchild met in bloom (ch 2). operative/technician are street locals: cityruins (ch 8), or the gold-payable Standard draw after `lanternroad-02` | Yes: `bolt` is the operative's 1st. `shock_wave` (technician), `blueninja_thunderclap`, `bluelion_thunder_roar` and `wildchild_stormcall` are 4th (level 11): a technician drawn after `lanternroad-02` arrives at the roster's average (11+) and a lanternroad blueninja at the stage's 11-15, so both know theirs; a bluelion or wildchild met in bloom (level 6-10) learns it on reaching 11. Storm Flask covers every case |
| swamp (4) | `swamp-01`, `swamp-02` (**the poison-casting frog stages**) | `frog00/01`, `toad00`, `lurker00/01` poison every attacker | 55%, 57% poison | C1 Cleanse / C2 poison immunity | `antidote` (alchemist), `greenninja_antivenom` (greenninja, Summon), `poison_ward` passive | Yes: Antidote item (Merchant tier 1); greenninja by gold Summon Circle (opens after `lanternroad-02`, ch 3); cleric Starter | Yes: `greenninja_antivenom` is the greenninja's 3rd (level 6) and a Summon arrives at the roster's average (11+ once the Circle opens); cleric cleanse 2nd (level 3); Antidote |
| swamp (4) | `swamp-05` (boss `arkgravenaga`), `swamp-02` (**the amphibian stages**) | `frog`, `toad00`, `naga00`, `tidestrider`, `stormcaller`, `bloatdrowner`, the naga boss: Aquatic, Lightning 1.5 since GG-T3522 | 63%, 71% | C5 Lightning | `bolt`, `shock_wave`; Storm Flask; the Info view shows the weakness once one is killed | Yes, guaranteed: `drifter` is the authored Guest of `swamp-02` itself and fights there with `drifter_thundersnow` (Lightning), joining at a victory they survive, so they are owned for `swamp-05`; plus Storm Flask (Merchant tier 2 since chapter 1) | Yes: `drifter_thundersnow` is the drifter's 3rd (level 6). The Guest fights `swamp-02` at the stage's level 16 with its default loadout (frost, float, thundersnow) and joins at 16 knowing all four, so it has it for `swamp-05` |
| desert (5) | `desert-02` | `scorpion`, `skelepede`, `lurker01`, `frog02` poison | 52% | C1 Cleanse | `antidote`, `greenninja_antivenom` | Yes: Antidote item; greenninja (Summon, since ch 3) | Yes: `greenninja_antivenom` 3rd (level 6), Summon known on arrival; Antidote |
| desert (5) | `desert-10` | `infernalist01-04`, `hellspawn01-04` (Ice 1.5, burning) | 63% | C4 Ice | `frost`, `drifter_frostnova` (drifter, Guest); Frost Flask | Yes: drifter (Guest since `swamp-02`, ch 4) has `frost`/`drifter_frostnova`; Frost Flask | Yes: `frost` is the drifter's 1st and `drifter_frostnova` its 4th (level 11); the drifter joined at 16 |
| morrowsshadow (6) | `morrowsshadow-06`, `morrowsshadow-07` | infernalists and hellspawn (Ice 1.5); `cultist01-03` (Dark 1.5) | 52%, 50% | C4 Ice (C7 Dark second) | `frost`, `drifter_frostnova`; `blackwitch_shadowbolt` (blackwitch, Wanderer) | Yes: drifter (ch 4); Frost Flask. blackwitch is a swamp local Wanderer (ch 4), chance | Yes: drifter as above; `blackwitch_shadowbolt` is the blackwitch's 1st |
| cave (7) | `cave-02`, `cave-03` | `cyclops`, `mountaintroll`, `werewolf00`, `yeti` berserkers; ice trail / cracking floor | 68%, 63% | C17 Blind (C13 Mobility for the floor) | `shadowstep_smoke_veil`; Shadow Flask | Yes: Shadow Flask; blackninja chance as above (cave locals are the holds, so not met here) | Yes: `shadowstep_smoke_veil` 2nd (level 3), stages level 31-32 |
| cave (7) | `still-02` | `cyberzombie00-04` silence, poison-immune, burst on death; `heavytrooper` | 57% silence | C1 Cleanse, C15 Tempo | cleric cleanse, `rejuvenate` (whiteninja, Wanderer) | Yes: cleric Starter. whiteninja is a lanternroad/desert local Wanderer, chance | Yes: cleric cleanse 2nd (level 3); `rejuvenate` is the whiteninja's 1st |
| cityruins (8) | `cityruins-02` | `ghost`, `undead`, `phantom`, `cyberzombie`, `icemauler`: silence and slow; Undead Holy 1.5 | 73% status, 34% Undead | C1 Cleanse, C6 Holy | cleric (`cleric_turn_undead`, Starter); `herald_clarion` (herald, Wanderer) | Yes: cleric Starter. herald a bloom local Wanderer, chance | Yes: `cleric_turn_undead` is the cleric's 3rd (level 6), cleanse 2nd (level 3); `herald_clarion` is the herald's 4th (level 11), a herald met in bloom learns it on reaching 11, stage level 36 |
| cityruins (8) | `cathedral-01`, `cathedral-03` (boss `cathedralcolossus`) | `templar`, `ceramicknight`, the colossus: plates, Guardian | 40%, 43% plated + the boss | C11 Guard-break / C8 Arcane | `sunder` (barbarian, Starter), `ninja_fang` (chromaninja, Wanderer) | Yes: barbarian Starter. chromaninja a cityruins local Wanderer (met here, ch 8), chance | Yes: `sunder` is the barbarian's 4th (level 11), stages level 39-40; `ninja_fang` is the chromaninja's 2nd (level 3) |

**Availability (checked GG-T3598).** How heroes arrive: Starter = the default party (knight, barbarian,
cleric). Wanderer = a 25% roll per campaign stage from unowned Wanderers whose faction (`factions.json`) roams the
region (holds: greenvalley, cave; wild: bloom; lantern: lanternroad, desert; fendark: swamp; ember: morrowsshadow;
street: cityruins), the whole pool only once the locals are all owned; requests (`requests.json`) are fixed meetings.
Guest = authored in a stage wave (`stages.json`), joins at a victory standing. Summon Circle (gold, chosen Summon hero,
and the Standard banner that draws the Wanderer pool, payable in gold through the exchange) opens after
`lanternroad-02`; the Mercenary board opens with Bounties after `lanternroad-03`. The Merchant is there from the
prologue: Antidote is tier 1, every flask tier 2 (after `greenvalley-03`), and any counter consumable a reachable stage
needs is stocked early (`VendorTiers.NeededCounter`). Every row is answerable when reached, so **no content was
changed**. Lightning (C5) by `swamp-05`: the `swamp-02` Guest drifter carries `drifter_thundersnow` and joins there, and the
Storm Flask has been on sale since chapter 1; Wanderer Lightning heroes (blueninja ch 3, bluelion/wildchild ch 2) add a
chance, operative/technician (street) are local only in cityruins. Note: the alchemist is a Camp keeper (Acquire
CampNpc), never a party hero, so its rows rely on the Antidote item, not the ability.

**Unlocks in time (checked GG-T3621).** Since GG-T3520 a hero learns its 4 roster actives at levels 1, 3, 6 and 11, in `classes.json` Abilities order. Starters begin at level 1; a Guest or Wanderer joins at its battle level (the stage's level, `Math.Max(guest level, RecommendedLevel)` for a Guest, which also fights with its full default loadout); a Summon, Mercenary or story recruit arrives at the roster's average experience; each is trained to its level on joining (`RaiseTo`/`TrainTo`). Stage levels are the `LevelOverride`s in `stages.json` (BALANCE_TARGETS section 2). Only two rows ask for a hero active before its level: the barbarian's `sunder` (4th, level 11) at the level 2-3 holds and the cleric's cleanse (2nd, level 3) at the level 1 frog taster. Both are covered by Merchant items (flasks around plates, the Antidote), so **no hero's actives were reordered** and section 5 is unchanged.

**For tuning (test rooms, not math):** none of these stages changed. If a playtest finds the swamp
frog stages beatable without a cleanser, the small lever is one more `toad00` or `frog01` in
`swamp-01` wave 1, not higher stats.

## 3. Shared actives: one owner each

Each of the 102 shared actives gets one hero owner, or is **retired** from heroes (enemies may keep
it; the ability stays in `abilities.json`). Rules used:

- Prefer a hero that carries it today and whose name or kit says the same thing (Alchemist owns
  Antidote, Tank owns Taunt, Red Mage owns Fireball). Three owners are new carriers, marked "(new)",
  where no current carrier fits the fantasy (Warchief for `war_cry`, Green Ninja for `poison`,
  Technician for `shock_wave`).
- Retire a staple that is a weaker copy of another staple (`shadowstep_fade_step` is `teleport`,
  `tempoweave_shortcut` is `quicken`, `primalpack_rally` and `warlord_rally_point` are `war_cry`).
- No hero takes more than two staples, and no hero's seed (unique actives + staples) passes 4, so
  every batch has room to design.
- Several heroes may answer the same threat with *different* actives (Alchemist, Whiteninja,
  Engineer, Cleric, Sister and Tactician all cleanse). That is what lets the player swap: a poison
  stage is solvable by six parties, not one.

Result: **80 owned, 22 retired.** Theme spread of the 80: C15 Tempo 7, C1 Cleanse 6, S1 Sustain 6,
C9 Poison 5, C10 Silence 5, C12 Displacement 5, C16 Taunt 5, C17 Blind 5, C7 Dark 5, S2 Economy 4,
S3 Brute 4, C13 Mobility 4, C5 Lightning 3, C11 Guard-break 3, C14 Reach 3, C2 Ward 3, C3 Fire 2,
C4 Ice 2, C8 Arcane 2, C6 Holy 1. The elements (C3-C6, C8) are thin: batches should lean on new and
unique actives there.

| # | Active | Kind | Heroes today | Owner | Theme | Why |
|---|---|---|---|---|---|---|
| 1 | `quicken` | Spell | 50 | **courier** | C15 | The messenger hands out turns; Courier also keeps haste_field, so tempo has one clear home |
| 2 | `cleave` | Skill | 41 | **basher** | S3 | Plain STR swing is the brute-force answer; Basher has no unique of its own and needs a core hit |
| 3 | `war_cry` | Skill | 40 | **warchief** (new) | C16 | The rallying shout is the Warchief fantasy; one party-wide damage buff, not forty |
| 4 | `teleport` | Skill | 32 | **yellowninja** | C13 | The fastest ninja (sprint) steps over mire, quicksand, slime and cracking floor; shadowstep_fade_step retires as its copy |
| 5 | `mug` | Skill | 31 | **raider** | S2 | Hit-and-loot is the Raider; pairs with its unique raider_plunder |
| 6 | `steal` | Skill | 31 | **thief** | S2 | Aura theft is the Thief identity; mug goes to Raider so the two never sit on one card |
| 7 | `antidote` | Spell | 29 | **alchemist** | C1 | The Alchemist is the potion healer: the poison-frog stages ask for this hero first |
| 8 | `silence` | Spell | 27 | **sage** | C10 | The scholar binds a caster's words; answers hags, chronomancer, lich, hierarch, cultists |
| 9 | `sleep` | Spell | 24 | **doctor** | C15 | An anaesthetic fits the Doctor; it stops one heavy hitter while the team works |
| 10 | `regen` | Spell | 19 | **herald** | S1 | Herald is the long-fight healer (lifegift); one heal-over-time owner |
| 11 | `rejuvenate` | Spell | 18 | **whiteninja** | C1 | White ninja = the healing ninja with no unique; gives a second, melee-side cleanser |
| 12 | `slow` | Spell | 15 | **tactician** | C15 | The planner bends the enemy timeline (pairs with countermarch); Ice row slow |
| 13 | `frost` | Spell | 14 | **drifter** | C4 | Drifter is the ice wanderer (frostnova); frost is its freezing area spell |
| 14 | `poison` | Spell | 13 | **greenninja** (new) | C9 | Green ninja is the poison ninja; one Poison spell owner, constructs/golems/cyber zombies stay immune |
| 15 | `heal` | Spell | 10 | **cleric** | S1 | The single-target heal is the Cleric's |
| 16 | `shield_bash` | Skill | 10 | **defender** | C12 | Shield knockback into walls and bodies; Defender keeps guard_stance beside it |
| 17 | `taunt` | Skill | 10 | **tank** | C16 | Taunt is the Tank's whole job; sacred_challenge and challenge copies retire or move |
| 18 | `mass_heal` | Spell | 9 | **sister** | S1 | The party heal goes to the Sister (benediction); Cleric keeps single-target |
| 19 | `ninja_fang` | Skill | 7 | **chromaninja** | C8 | Element-from-caster strikes suit the many-coloured ninja; six copies retire |
| 20 | `bolt` | Spell | 6 | **operative** | C5 | The field operative's storm bolt; ×1.5 on Wet is the frog/naga answer with drench/undertow |
| 21 | `cross_hit` | Spell | 6 | *retired* | C5 | Weak board-wide copy of bolt/shock_wave |
| 22 | `duelist_decisivecut` | Skill | 6 | **duelist** | C11 | Payoff on a broken guard is the Duelist's signature |
| 23 | `fieldeng_mine` | Spell | 6 | **tinkerer** | C10 | Silencing lightning mine; Tinkerer already magnetizes, so it owns the gadget-lightning set |
| 24 | `fireball` | Spell | 6 | **redmage** | C3 | The Red Mage is the fire caster; answers wraith knights, ice mauler, yeti, hoarfrostpede |
| 25 | `meteor` | Spell | 6 | **harbinger** | C3 | Doom from the sky fits the Harbinger; second fire source away from the Red Mage |
| 26 | `shadowstep_fade_step` | Skill | 6 | *retired* | C13 | Copy of teleport |
| 27 | `shadowstep_smoke_veil` | Skill | 6 | **blackninja** | C17 | Black ninja = dark/smoke; area Blind against Crit supporters and Berserkers |
| 28 | `shadowstep_vanishing_cut` | Skill | 6 | *retired* | C15 | Copy of probing_thrust (hit + slow) |
| 29 | `shock_wave` | Spell | 6 | **technician** (new) | C5 | Column lightning beside technician_emp: the anti-Tech, anti-harpy engineer |
| 30 | `skirmisher_hitandrun` | Skill | 6 | **lancer** | C13 | Strike and peel back pairs with the Lancer's pole vault |
| 31 | `berserker_skullrattle` | Skill | 5 | **bruiser** | C17 | A blinding skull blow; Bruiser's only other unique is a self-cleanse |
| 32 | `charge_fireball` | Spell | 5 | *retired* | C3 | Enemy telegraph (demonlord, ashfell tyrant); heroes use fireball |
| 33 | `combobrawler_knockoutcombo` | Skill | 5 | **prizefighter** | C15 | The knockout punch belongs to the prize fighter; sleep on a combo finisher |
| 34 | `disrupt` | Skill | 5 | **harbinger** | C10 | Turn-slip plus silence: the omen-reader interrupts a charging caster |
| 35 | `duelist_guardstance` | Skill | 5 | **swordmaster** | C16 | Ward and counterstrike stance for the sword teacher |
| 36 | `duelist_probingthrust` | Skill | 5 | **fencer** | C15 | Testing thrusts are fencing; slow keeps the foe a step behind |
| 37 | `fieldeng_overdrive` | Spell | 5 | **machinist** | S2 | Drains a foe's Aura into the party; the Machinist runs the reactor |
| 38 | `grappling_hook` | Skill | 5 | **hexwarden** | C14 | Ranged pull drags kiters, hags and fliers into a pincer; the trapper owns it |
| 39 | `shove` | Skill | 5 | **knight** | C12 | Plain shove without a blade, the Knight's crowd tool (shield_bash is the Defender's) |
| 40 | `skirmisher_blindside` | Skill | 5 | **streetfighter** | C17 | Dirty blind-side hit fits the street fighter (sucker punch) |
| 41 | `skirmisher_runningriot` | Skill | 5 | **speedster** | C13 | Row-long dash is speed made visible |
| 42 | `aegisguard_hands_of_mercy` | Spell | 4 | **paladin** | S1 | Heal and ward an ally: the Paladin's laying on of hands |
| 43 | `aegiswardens_preemptiveward` | Spell | 4 | **whitewitch** | C2 | Ward before the blow; White Witch is the barrier caster |
| 44 | `berserker_lastmanswinging` | Skill | 4 | *retired* | S3 | Copy of wildswing with a low-HP twist |
| 45 | `berserker_wildswing` | Skill | 4 | **barbarian** | S3 | All-around swing is the Barbarian's brute-force answer to swarms |
| 46 | `combobrawler_onetwoflurry` | Skill | 4 | **pugilist** | S3 | The boxer's combo engine; Pugilist has no unique |
| 47 | `combobrawler_openingjab` | Skill | 4 | *retired* (5.4) | S3 | Part 1 gave it to the Pugilist; batch 4 dropped it to keep rule 2 (the weaker half of onetwoflurry) |
| 48 | `fieldeng_patch` | Skill | 4 | **engineer** | C1 | Patch kit cleanse: a third poison answer in a tech party |
| 49 | `meditate` | Skill | 4 | **monk** | S2 | Stilled breath for Aura is the Monk |
| 50 | `primalpack_challenge` | Skill | 4 | **bluelion** | C16 | The lion's roar taunt; the beast-side tank |
| 51 | `skirmishmenders_coveringwithdrawal` | Skill | 4 | **sister** | C1 | Pull an ally clear and clear their head; Sister's rescue |
| 52 | `skirmishmenders_guardiansrush` | Skill | 4 | *retired* | C12 | Copy of shield_bash on a healer |
| 53 | `tempoweave_stumble` | Spell | 4 | **dervish** | C4 | Slowing ground-mark fits the dancer who controls space |
| 54 | `aegisguard_judgment_of_warding` | Skill | 3 | **knight** | C6 | Holy blow that slows: one of the few Holy hits, for the lich and void sentinel |
| 55 | `aegisguard_sacred_challenge` | Skill | 3 | *retired* | C16 | Copy of taunt |
| 56 | `aegiswardens_cleansingvigil` | Spell | 3 | **cleric** | C1 | Party-wide cleanse is the Cleric's answer to poison clouds and blinding swarms |
| 57 | `aegiswardens_sanctuaryrite` | Spell | 3 | *retired* | C2 | Slow copy of cleansingvigil + bulwark |
| 58 | `attrition_bloodletting` | Skill | 3 | **vampire** | C9 | Bite, drain and rot is the Vampire |
| 59 | `duelist_exploit_opening` | Skill | 3 | **striker** | C11 | Three cuts into an opening; Striker already owns opportunist |
| 60 | `hex_shot` | Skill | 3 | **hexwarden** | C7 | Dark slowing shot: the only Dark reach for the trapper |
| 61 | `pinning_shot` | Skill | 3 | **hexsniper** | C15 | Arrow pin slides a foe's turn back: interrupt from range |
| 62 | `prone` | Skill | 3 | **assassain** | C13 | Drop off the board under a telegraphed charge; the Assassin hides |
| 63 | `ranged_calledshot` | Skill | 3 | *retired* | C14 | Copy of the row-hit family (bolt, wide_cleave) |
| 64 | `ranged_quickshot` | Skill | 3 | **hexsniper** | C14 | Two shots at any foe in sight: the sniper's reach against fliers |
| 65 | `ranged_suppressingfire` | Skill | 3 | **hexstalker** | C17 | Column fire that blinds; the stalker covers lanes |
| 66 | `skirmishmenders_flowingcurrent` | Spell | 3 | *retired* | S1 | Copy of mass_heal |
| 67 | `tempoweave_shortcut` | Spell | 3 | *retired* | C15 | Copy of quicken |
| 68 | `tempoweave_swap` | Spell | 3 | **tactician** | C1 | Swap places and shake off ailments: the Tactician repositions |
| 69 | `wildchild_howl` | Skill | 3 | **monstertamer** | C17 | Beast howl that blinds; the tamer commands the pack |
| 70 | `blackwitch_shadowbolt` | Spell | 2 | **blackwitch** | C7 | Living darkness is the Black Witch; cultists fear Dark |
| 71 | `brawler_guard_break` | Skill | 2 | **odachi** | C11 | The long blade staggers a guard open |
| 72 | `brawler_second_wind` | Skill | 2 | *retired* | S1 | Copy of prizefighter second_wind / last_stand |
| 73 | `brawler_wide_cleave` | Skill | 2 | **slasher** | C12 | Row sweep that shoves the line back |
| 74 | `deathguard_dark_communion` | Spell | 2 | **jadeknight** | S1 | Self regen; pairs with drain_life |
| 75 | `deathguard_mana_siphon` | Skill | 2 | **darktemplar** | C10 | Dark silence that steals focus; Dark Templar fights casters |
| 76 | `duelist_cut_the_casting_hand` | Skill | 2 | **assassain** | C10 | Melee silence: the Assassin cuts the casting hand |
| 77 | `duelist_riposte_thrust` | Skill | 2 | *retired* | C15 | Copy of probing_thrust |
| 78 | `fieldcaster_resupplydrone` | Skill | 2 | *retired* | S1 | Copy of regen + quicken |
| 79 | `fieldcaster_trapline` | Spell | 2 | **operative** | C5 | Lightning snare row; Operative lays traps |
| 80 | `hexmenders_harmintohope` | Spell | 2 | **sage** | C7 | Hurts foes and mends allies beside them: the Sage's double-edged blessing |
| 81 | `hexmenders_mirrorcurse` | Spell | 2 | *retired* | C17 | Copy of shadowbolt |
| 82 | `hexmenders_thornedhex` | Spell | 2 | *retired* | C9 | Copy of poison |
| 83 | `hexweaver_bloodharvest` | Spell | 2 | **blackwitch** | C7 | Detonates curses; pairs with blackwitch_curselink |
| 84 | `hexweaver_curseoffate` | Spell | 2 | **ritualist** | C7 | Dark burst that spreads hexes; the Ritualist's curse engine |
| 85 | `hexweaver_festeringmark` | Spell | 2 | **ritualist** | C9 | Hex that festers to poison; Ritualist has no unique |
| 86 | `juggernaut_overrun` | Skill | 2 | **tank** | C12 | Bulldoze one foe across the board |
| 87 | `juggernaut_unstoppable_momentum` | Skill | 2 | *retired* | S3 | Self-empower copy |
| 88 | `juggernaut_war_stomp` | Skill | 2 | **myrmidon** | C12 | Ring shove + taunt; Myrmidon is the juggernaut |
| 89 | `opportunist_chain_the_opening` | Skill | 2 | *retired* | C15 | Copy of the hit + slow family |
| 90 | `opportunist_collect_the_debt` | Skill | 2 | **ripper** | C9 | Payoff on a suffering foe; Ripper already flays |
| 91 | `opportunist_exploit` | Skill | 2 | **nighthunter** | C9 | Festering cut opens a chain; Night Hunter hunts the weak |
| 92 | `primalpack_denmother` | Spell | 2 | **wildchild** | C2 | Haul a packmate clear and ward it |
| 93 | `primalpack_rally` | Skill | 2 | *retired* | C16 | Copy of war_cry |
| 94 | `skirmisher_retreat_shot` | Skill | 2 | **hexstalker** | C14 | Shoot while falling back; the stalker kites |
| 95 | `spellblade_followthrough` | Skill | 2 | *retired* | C15 | Copy of quicken + empower |
| 96 | `spellblade_overchannel` | Spell | 2 | **redmage** | C8 | Arcane spellblade goes around plates; Red Mage is the spellblade |
| 97 | `spellblade_quickstrike` | Skill | 2 | *retired* | S3 | Generic adjacent hit |
| 98 | `vanguard_bulwark` | Skill | 2 | **defender** | C2 | Ward every adjacent ally: Defender walls the line |
| 99 | `warlord_battle_cry` | Skill | 2 | **shieldmaiden** | C16 | Row taunt; the Shieldmaiden holds the line |
| 100 | `warlord_marked_for_warband` | Spell | 2 | **warchief** | C15 | Calls a weakness for the warband |
| 101 | `warlord_rally_point` | Skill | 2 | *retired* | C16 | Copy of war_cry |
| 102 | `whiteninja_moonlit` | Skill | 2 | **whiteninja** | S1 | Named for the White Ninja |
### 3.1 Seed per hero

What each hero starts its four from: its unique actives today (on no other hero) plus the staples it
owns above. Every seed is 4 or fewer. Seeds total 161 (81 unique + 80 staples); 119 slots remain for
the batches to fill with new actives, re-homed abilities not on heroes today (44 Skill/Spell, mostly
enemy charges), or a unique that a batch swaps out. A batch may drop a seed ability that does not
serve a counter (mark it retired in its section); it may not move it to another hero.

| Hero | Unique actives today | Staples it keeps | Seed |
|---|---|---|---|
| alchemist | `drench`, `alchemist_oilflask` | `antidote` | 3 |
| assassain | `assassain_shadow_swap` | `prone`, `duelist_cut_the_casting_hand` | 3 |
| barbarian | `barbarian_reckless`, `barbarian_earthsplitter`, `sunder` | `berserker_wildswing` | 4 |
| basher | - | `cleave` | 1 |
| blackninja | `blackninja_smoke_vanish` | `shadowstep_smoke_veil` | 2 |
| blackwitch | `blackwitch_curselink` | `blackwitch_shadowbolt`, `hexweaver_bloodharvest` | 3 |
| bluelion | `bluelion_intimidate` | `primalpack_challenge` | 2 |
| blueninja | `undertow` | - | 1 |
| bruiser | `shake_it_off` | `berserker_skullrattle` | 2 |
| chromaninja | `feint` | `ninja_fang` | 2 |
| cleric | `stasis` | `heal`, `aegiswardens_cleansingvigil` | 3 |
| courier | `haste_field` | `quicken` | 2 |
| darktemplar | `darktemplar_gravitywell` | `deathguard_mana_siphon` | 2 |
| defender | `guard_stance` | `shield_bash`, `vanguard_bulwark` | 3 |
| dervish | `dervish_whirl` | `tempoweave_stumble` | 2 |
| doctor | `doctor_triage` | `sleep` | 2 |
| drifter | `drifter_frostnova`, `drifter_float` | `frost` | 3 |
| duelist | `duelist_riposte` | `duelist_decisivecut` | 2 |
| engineer | `engineer_overclock`, `engineer_buried_charge` | `fieldeng_patch` | 3 |
| fencer | `fencer_fleche` | `duelist_probingthrust` | 2 |
| fighter | `fighter_bell_ringer` | - | 1 |
| greenninja | `pressure_point` | `poison` | 2 |
| harbinger | `harbinger_omen` | `meteor`, `disrupt` | 3 |
| jadeknight | `drain_life` | `deathguard_dark_communion` | 2 |
| knight | `knight_oath` | `shove`, `aegisguard_judgment_of_warding` | 3 |
| lancer | `lancer_polevault` | `skirmisher_hitandrun` | 2 |
| machinist | `machinist_turret`, `machinist_barricade` | `fieldeng_overdrive` | 3 |
| martialartist | `martialartist_palm` | - | 1 |
| monk | `monk_redirectflow` | `meditate` | 2 |
| myrmidon | `myrmidon_shield_rush` | `juggernaut_war_stomp` | 2 |
| nighthunter | `disengage` | `opportunist_exploit` | 2 |
| odachi | `odachi_long_draw` | `brawler_guard_break` | 2 |
| operative | `operative_timebomb` | `bolt`, `fieldcaster_trapline` | 3 |
| paladin | `warden_runeward` | `aegisguard_hands_of_mercy` | 2 |
| pandagirl | `pandagirl_slam` | - | 1 |
| prizefighter | `second_wind` | `combobrawler_knockoutcombo` | 2 |
| pugilist | - | `combobrawler_onetwoflurry`, `combobrawler_openingjab` | 2 |
| raider | `raider_plunder` (*retired*, 5.4: a single-target copy of `mug`) | `mug` | 2 |
| redmage | `firewall` | `fireball`, `spellblade_overchannel` | 3 |
| redninja | `flame_lance` | - | 1 |
| ripper | `ripper_flay` | `opportunist_collect_the_debt` | 2 |
| ritualist | - | `hexweaver_festeringmark`, `hexweaver_curseoffate` | 2 |
| ronin | `focus_breath` | - | 1 |
| sage | `warden_spellshield` | `silence`, `hexmenders_harmintohope` | 3 |
| sellsword | `adrenaline_rush` | - | 1 |
| shieldmaiden | `shieldmaiden_valkyrie` | `warlord_battle_cry` | 2 |
| sister | `sister_benediction`, `aetherist_aetherpour` | `mass_heal`, `skirmishmenders_coveringwithdrawal` | 4 |
| slasher | `slasher_rending_slash` | `brawler_wide_cleave` | 2 |
| speedster | `speedster_blitz`, `speedster_afterimage` | `skirmisher_runningriot` | 3 |
| streetfighter | `streetfighter_sucker_punch` | `skirmisher_blindside` | 2 |
| striker | `opportunist` | `duelist_exploit_opening` | 2 |
| swordmaster | `swordmaster_pinning_thrust` | `duelist_guardstance` | 2 |
| tank | `last_stand` | `taunt`, `juggernaut_overrun` | 3 |
| technician | `technician_emp` | `shock_wave` | 2 |
| thief | `thief_snatch`, `thief_swipeboon` | `steal` | 3 |
| tinkerer | `tinkerer_magnetize` | `fieldeng_mine` | 2 |
| vampire | `attrition_dreadaura`, `attrition_soulfeast` | `attrition_bloodletting` | 3 |
| warchief | `bolster` | `war_cry`, `warlord_marked_for_warband` | 3 |
| whiteninja | - | `rejuvenate`, `whiteninja_moonlit` | 2 |
| whitewitch | `warden_barrier` | `aegiswardens_preemptiveward` | 2 |
| wildchild | `wildchild_bramblesnare` | `primalpack_denmother` | 2 |
| yellowninja | `sprint` | `teleport` | 2 |
| hexsniper | `marksman_execution_shot` | `ranged_quickshot`, `pinning_shot` | 3 |
| hexwarden | `trapper_pitfall_volley`, `trapper_snare_net` | `grappling_hook`, `hex_shot` | 4 |
| hexstalker | `hexstalker_flare_shot` | `ranged_suppressingfire`, `skirmisher_retreat_shot` | 3 |
| monstertamer | `tame` | `wildchild_howl` | 2 |
| druidbrawler | `druidbrawler_rootbreaker` | - | 1 |
| herald | `herald_lifegift` | `regen` | 2 |
| tactician | `tactician_countermarch`, `echo_encore` | `slow`, `tempoweave_swap` | 4 |
| warden | `warden_stand_guard`, `warden_reveille`, `warden_lantern`, `warden_anchorstance` | - | 4 |
## 4. Conventions for the batch sections (GG-T3508..GG-T3511)

**Batches.** Ten heroes each, in `classes.json` order:

| Batch | Ticket | Heroes |
|---|---|---|
| 1 | GG-T3508 | alchemist, assassain, barbarian, basher, blackninja, blackwitch, bluelion, blueninja, bruiser, chromaninja |
| 2 | GG-T3508 | cleric, courier, darktemplar, defender, dervish, doctor, drifter, duelist, engineer, fencer |
| 3 | GG-T3509 | fighter, greenninja, harbinger, jadeknight, knight, lancer, machinist, martialartist, monk, myrmidon |
| 4 | GG-T3509 | nighthunter, odachi, operative, paladin, pandagirl, prizefighter, pugilist, raider, redmage, redninja |
| 5 | GG-T3510 | ripper, ritualist, ronin, sage, sellsword, shieldmaiden, sister, slasher, speedster, streetfighter |
| 6 | GG-T3510 | striker, swordmaster, tank, technician, thief, tinkerer, vampire, warchief, whiteninja, whitewitch |
| 7 | GG-T3511 | wildchild, yellowninja, hexsniper, hexwarden, hexstalker, monstertamer, druidbrawler, herald, tactician, warden |

GG-T3511 also writes section 6 (totals): the 280-row check, theme counts and the gap list closed.

**Section format.** One `## 5.N Batch N` heading per batch, then one block per hero:

```
### <class id> - <one-line identity: the threats this hero is brought for>

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `id` | seed / new / re-homed | C1 | frog, toad00 (poison) | one line |
| 2 | ... | | | | |
| 3 | ... | | | | |
| 4 | ... | | | | |

Retired from this hero: `a`, `b`, ... (every active it carries today that is not in the four).
```

**Roster rules.**

1. Exactly four actives per hero; no active on two heroes (staples keep the owner in section 3).
2. At least three of the four carry a C-code; at most one carries an S-code.
3. A hero's four cover at least two different C-codes, so each hero is brought for something.
4. Across the finished roster every C-code has at least three owning heroes, and every element
   (C3-C8) at least four, so every stage theme in 2.1 is solvable by more than one party.
5. Unlock order is slot 1 to 4: slot 1 is the hero's everyday tool, slot 4 its strongest counter.
6. New actives get a technical id `<class>_<verb>` (as `alchemist_oilflask`). Ids, kinds, shapes and
   numbers live in the batch table; names, descriptions and card text are Prose
   (`docs/PROSE.md`) and are never written into code. Friendly words for currencies come only from
   `ui:lore/*` tokens.
7. A batch that closes a gap in 2.2 says which; a batch that finds a new gap adds it to 2.2.
8. Design only. Applying a batch is GG-T3512..GG-T3518; the validator (4 unique actives) is GG-T3519.

## 5.1 Batch 1

GG-T3508. Batches 1 and 2 together: 80 rows, 44 seed actives kept (uniques and owned staples), 1
re-homed (`sundering_blow`, on no hero today), 35 new. **No new engine effect:** every new active is
built from fields `abilities.json` already resolves (`ApplyBuff`, `Hits`, `Knockback`, `Pushback`,
`CastStagger`, `BonusVsBuffs`, `OnlyVsTag`, `StealsBoon`, `SwapsPlaces`, `Vaults`, `Revives`,
`RemovesDebuffs`, `TileReaction`, element tile reactions), so GG-T3511 files none for these 20.
Names in quotes are Prose name ideas only; the apply tickets (GG-T3512, GG-T3513) author names,
descriptions and card text in Prose and set the numbers in a test room (feel over math).

**What the two batches add to the thin themes.** Elements, counting part 1's owners outside these
batches: Holy 4 (knight + `chromaninja_radiant_star`, `cleric_turn_undead`, `defender_aegis_flare`),
Ice 4 (alchemist `drench`, blueninja, dervish, drifter), Arcane 4 (chromaninja, redmage +
`blackwitch_unravel`, `fencer_needle_point`), Fire 5 (redmage, harbinger + alchemist, chromaninja,
dervish), Lightning 6 (operative, technician, tinkerer + bluelion, blueninja, drifter). Rule 4's
"every element at least four" is met for C3-C6 and C8 already; C7 Dark has 4 owners in section 3
plus Dark Templar here.

Theme counts in batches 1-2 (hero owners): C1 6, C2 3, C3 3, C4 4, C5 3, C6 3, C7 2, C8 3, C9 2,
C10 5, C11 5, C12 9, C13 4, C14 5, C15 7, C16 2, C17 4; S1 2, S3 4 (no S2 here). C16 and C9 are
light in these 20 by design: their staple owners (tank, warchief, shieldmaiden, swordmaster;
greenninja, vampire, ritualist, nighthunter, ripper) sit in later batches.

**Gaps in 2.2 these batches close.**

- Gap 6 (no dispel): three dispel actives from existing effects. `darktemplar_unmake` (melee
  `StealsBoon`: any of Empowered, Ward, Protection, Blurred, Regen), `blackwitch_unravel` (ranged)
  and `fencer_bind_blade` (melee) apply `marked`, whose `Cancels` takes Protection and Ward off.
- Gap 2 (undead not Holy-weak), the hero half: Holy now has four owners, and `cleric_turn_undead`
  hits only Undead-tagged foes (`OnlyVsTag`), so it reads as the undead answer even before
  GG-T3522 authors the weakness.
- Gap 7 (true-wound charges): `prone` (assassain) and `blackninja_smoke_vanish` are named on the
  card as the answer besides interrupt.

**New gap found (for 2.2, GG-T3522).** 10. Ranged dispel reaches only Protection and Ward (through
`marked`); Empowered, Regen and Blurred come off only by an adjacent `StealsBoon`. A Regen or
Empowered supporter behind its line (templars, `cultist03`) can only be dispelled in melee.

**Engine checks for the apply tickets.** Some new actives reuse a field on a shape it has not
carried before; GG-T3512/3513 confirm in a test room that `OnlyVsTag` filters an `AllEnemies` shape,
that `SwapsPlaces` with `AllyOnly` honours `MaxRange` 3, that `Vaults` works for a hero other than
the Lancer, that `CastStagger` lands from a Skill and not only from EMP, and that `Revives` works as
a Spell. If one does not, the active moves to GG-T3511's new-effect list rather than changing shape.

### alchemist - poison and slime stages: the first cleanser, and the Wet and oil set-ups for elemental partners

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `antidote` | seed | C1 | frog, toad00, lurker, naga00, scorpion, skelepede, hag (poison); bat, ganger (blind) | Everyday tool: strips every debuff from one ally |
| 2 | `drench` | seed | C4 | frog, naga00, tidestrider, stormcaller (Wet sets up Lightning x1.5); fire tiles | Soaks a 3x3; the partner of every C5 hero |
| 3 | `alchemist_oilflask` | seed | C15 | Hopper and Skirmisher brains (frog, rabbit, harpy) stepping in are Slowed | Oil becomes a firewall under any Fire, including slot 4 |
| 4 | `alchemist_firebomb` | new | C3 | slime trails, slime_glob, miasma, venom snare, ice tiles; wraithknight (Fire x1.5) | Lights its own oil: the hero carries both halves of the trap |

- New `alchemist_firebomb`: "Firebomb"; Skill; Fire; PickTile, Cross radius 1, EnemyOnly; BaseDamage 10 + ApplyBuff `burning`; Fire tile reactions (clear slime/miasma/venom snare/ice, oil becomes firewall) come with the element.

Retired from this hero: `heal`, `mass_heal`, `regen`, `rejuvenate`, `silence`, `quicken`, `sleep`, `aegiswardens_preemptiveward`, `aegiswardens_cleansingvigil`, `aegiswardens_sanctuaryrite`.

### assassain - casters and charging bosses: swaps foes into traps, silences, and drops flat under true-wound charges

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `assassain_shadow_swap` | seed | C12 | Kiters out of reach: hag, chronomancer, harpy03, cultist02; swaps them onto mines, firewalls, pincer lines | Everyday tool: positional, so it feeds sliding |
| 2 | `assassain_venom_edge` | new | C9 | Big-HP brutes: cyclops, oni, mountaintroll, minotaur, werewolf00, greymane, yeti; bosses demonlord, greatsandmaw | Not on constructs, golems, cyber zombies (Poison x0) |
| 3 | `duelist_cut_the_casting_hand` | seed | C10 | Casters and charges in melee: hag, lich, infernalist02, hellspawn03, templar smite | Arcane cut: also goes around plates |
| 4 | `prone` | seed | C13 | True-wound charges no ward stops: charge_soulfire (lich), charge_hellfire (infernalist02), charge_hook_line; area charges | Closes gap 7 for this party: the one answer besides interrupt |

- New `assassain_venom_edge`: "Venom Edge"; Skill; Poison; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + ApplyBuff `poisoned`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `poison`, `duelist_exploit_opening`, `duelist_riposte_thrust`.

### barbarian - Heavy and plated brutes: cracks the floor under Heavy foes, shatters Unyielding plates, throws an axe at fliers

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `berserker_wildswing` | seed | S3 | Swarms around the hero (slime spawn, rabbits, bats that land beside it) | Everyday tool: the one brute-force slot |
| 2 | `barbarian_hurl_axe` | new | C14 | Fliers and kiters: bat, flyingmonkey, vulture, harpy01-03, hag, lampsnuffer | Reach for a melee hero; strong enough to matter, no rider |
| 3 | `barbarian_earthsplitter` | seed | C12 | Heavy foes that cannot be shoved: mountaintroll, treegolem, ironbarkgolem, mechaarmor, heavytrooper02, raging minotaurs fall through a crack | Displacement by falling, not pushing |
| 4 | `sunder` | seed | C11 | collector (Unyielding: sunder is the only answer), soldier, ceramicknight, templar, captain, crystalbrute and every plated foe | Slot 4: the guard-break nobody else has |

- New `barbarian_hurl_axe`: "Hurl Axe"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight (no AdjacentOnly); BaseDamage 14.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `barbarian_reckless`, `berserker_skullrattle`, `berserker_lastmanswinging`.

Retired from this hero besides the shared ones: `barbarian_reckless` (a plain 24-damage adjacent hit, the same job as wildswing and cleave; Barbarian may hold one S-code).

### basher - plated lines and chargers: sends a foe flying, knocks plate pips off, stamps out held casts

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `cleave` | seed | S3 | Anything adjacent | Everyday tool: the staple brute hit |
| 2 | `basher_home_run` | new | C12 | Sentinels to knock off their post (gravestone, bonepile, nagaegg); kiters pinned against walls; foes into hazards | Shield-bash knockback on a bigger swing; no ward |
| 3 | `sundering_blow` | re-homed | C11 | soldier, ceramicknight, templar, mechaarmor, heavytrooper04, anchorhulk and every plated foe (3 pips) | Not on any hero today; joins Basher under its own id |
| 4 | `basher_ground_pound` | new | C10 | Telegraphed charges beside it: icemauler, templar smite, captain/moorcaptain rally, heavytrooper02-04 | Area stagger: every adjacent held cast slips |

- New `basher_home_run`: "Home Run"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 14 + Knockback 3 (crash rules as `shield_bash`).
- New `basher_ground_pound`: "Ground Pound"; Skill; Physical; Auto, Square radius 1 around the caster, EnemyOnly; BaseDamage 8 + CastStagger 1.5 + Pushback 0.5.

Retired from this hero: `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `berserker_skullrattle`, `berserker_wildswing`, `berserker_lastmanswinging`.

### blackninja - crit and berserker stages: smoke blinds the line, a shadow stitch pins a skirmisher, and it vanishes under a charge

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `blackninja_shuriken` | new | C14 | Fliers and kiters: bat, flyingmonkey, vulture, harpy01-03; cultists (Dark x1.5) | Everyday tool: three Dark stars at any foe in sight |
| 2 | `shadowstep_smoke_veil` | seed | C17 | Crit supporters (77 foes); Berserker brains: cyclops, oni, werewolf00, minotaur04, greymane | Area Blind |
| 3 | `blackninja_shadow_stitch` | new | C10 | Hoppers and skirmishers (frog, rabbit, harpy) rooted in place; a held cast slips | Root plus stagger on one foe |
| 4 | `blackninja_smoke_vanish` | seed | C13 | True-wound and area charges (soulfire, hellfire); Stalker brains (fox, duskstalker, phantom) lose their mark | Slot 4: off the board until next turn |

- New `blackninja_shuriken`: "Shadow Shuriken"; Skill; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; Hits 3, BaseDamage 4.
- New `blackninja_shadow_stitch`: "Shadow Stitch"; Skill; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 4 + ApplyBuff `rooted` + CastStagger 1.0.

Retired from this hero: `prone`, `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `ninja_fang`, `shadowstep_fade_step`, `shadowstep_vanishing_cut`.

### blackwitch - cultist and templar stages: Dark that blinds and drains, a curse link to the foe out of reach, and a hex that strips wards

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `blackwitch_shadowbolt` | seed | C7 | cultist01-03 (Dark x1.5); blinds a crit supporter | Everyday tool |
| 2 | `blackwitch_curselink` | seed | C14 | The foe out of reach (a range-3 kiter or a flier) linked to the one about to be pincered | Reach through the pincer itself |
| 3 | `hexweaver_bloodharvest` | seed | C7 | cultists down a row; sustains the witch | Pays off curselink |
| 4 | `blackwitch_unravel` | new | C8 | Protection and Ward supporters (29 + 6 foes), templars, cultist03, ward_engine (Arcane beats Physical x0); goes around plates | Dispel at range: closes half of gap 6 |

- New `blackwitch_unravel`: "Unravel"; Spell; Arcane; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + ApplyBuff `marked` (its `Cancels` takes Protection and Ward off; +15% damage taken for 2 turns).

Retired from this hero: `fireball`, `frost`, `bolt`, `meteor`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `charge_fireball`, `hexweaver_festeringmark`, `hexweaver_curseoffate`.

### bluelion - backline-hunter stages: the beast tank roars foes onto itself or away, leaps clear, and its roar thunders

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `primalpack_challenge` | seed | C16 | Squishy, Weakest and Caster hunters: ganger, goblinthug00, scorpion, steppinrazor, hag, lurker, phantom, harpy03 | Everyday tool: taunt every foe in reach |
| 2 | `bluelion_intimidate` | seed | C12 | Foes beside an ally pushed out of the pincer and into firewalls or mines (not Heavy, not bosses) | Frightened: they back away and do not attack |
| 3 | `bluelion_pounce` | new | C13 | Surrounded tanks; mire, quicksand, slime trail tiles between it and the pincer tile | Vaults over one unit onto the free tile beyond |
| 4 | `bluelion_thunder_roar` | new | C5 | harpy01-03, minotaur01-04, heavytrooper01-04, ward_engine (Lightning x1.5); anything Wet around it | Slot 4: Lightning ring around a tank already in the crowd |

- New `bluelion_pounce`: "Pounce"; Skill; none (movement); PickTile, SingleTile, EmptyOnly; IsTeleport + Vaults (as `lancer_polevault`).
- New `bluelion_thunder_roar`: "Thunder Roar"; Skill; Lightning; Auto, Square radius 1 around the caster, EnemyOnly; BaseDamage 9.

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `primalpack_rally`, `primalpack_denmother`.

### blueninja - amphibian and swamp stages: soaks foes from range, drags them in, then shocks the Wet line; freezes mire and fire

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `blueninja_water_shuriken` | new | C14 | Fliers and kiters; soaks them Wet for any Lightning | Everyday tool: two water stars at any foe in sight |
| 2 | `undertow` | seed | C12 | Range-3 kiters dragged two tiles into a pincer: hag, swampmistress00, stormcaller, hookthrower | Also soaks the column |
| 3 | `blueninja_flash_freeze` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5); mire, quicksand, fire tiles cleared, floodwater turned to ice | Ice tile reactions come with the element |
| 4 | `blueninja_thunderclap` | new | C5 | frog, toad00, naga00, tidestrider, stormcaller once Wet (x1.5); harpies, minotaurs, heavy troopers | Slot 4: the owner's amphibian answer in one hero (soak, then shock) |

- New `blueninja_water_shuriken`: "Water Shuriken"; Skill; Ice; PickActor, SingleActor, EnemyOnly, any foe in sight; Hits 2, BaseDamage 4 + ApplyBuff `wet`.
- New `blueninja_flash_freeze`: "Flash Freeze"; Spell; Ice; PickTile, Square radius 1, EnemyOnly; BaseDamage 8 + ApplyBuff `frozen`.
- New `blueninja_thunderclap`: "Thunderclap"; Spell; Lightning; PickActor, Column, EnemyOnly; BaseDamage 10 (Lightning exploits `wet` already).

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `ninja_fang`, `shadowstep_fade_step`, `shadowstep_smoke_veil`, `shadowstep_vanishing_cut`.

### bruiser - berserker and hopper stages: rattles skulls blind, bear-hugs a hopper still, shrugs off its own ailments

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `bruiser_haymaker` | new | S3 | Anything adjacent; x1.5 on a Blinded foe | Everyday tool: pays off slot 2 |
| 2 | `berserker_skullrattle` | seed | C17 | Berserker brains (cyclops, oni, werewolf00, minotaur04, holdram); crit supporters | Blind for two turns |
| 3 | `shake_it_off` | seed | C1 | Its own poison, blind, silence, root, slow (frog, ganger, phantom, treegolem) | Self only: the front liner cleans itself |
| 4 | `bruiser_bearhug` | new | C15 | Hopper and Skirmisher brains (frog, rabbit, wildgoat, harpy) rooted; Stalkers held off the backline | Root for two turns |

- New `bruiser_haymaker`: "Haymaker"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 18, BonusVsBuffs [`blinded`] x1.5.
- New `bruiser_bearhug`: "Bear Hug"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + ApplyBuff `rooted`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `combobrawler_knockoutcombo`, `berserker_wildswing`, `berserker_lastmanswinging`.

### chromaninja - element-check stages: whichever weakness the stage asks, Arcane, Fire or Holy, one ninja carries it

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `feint` | seed | C17 | Crit supporters and Berserker brains adjacent | Everyday tool: light hit plus Blind |
| 2 | `ninja_fang` | seed | C8 | Plated foes (Arcane and element strikes go around plates); element rider by caster | Staple owned by Chroma Ninja |
| 3 | `chromaninja_crimson_flash` | new | C3 | wraithknight01-03 (Fire x1.5); slime trails, miasma, venom snare, ice tiles; lights oil | Fire tile reactions come with the element |
| 4 | `chromaninja_radiant_star` | new | C6 | lich (Holy x1.75), voidsentinel (x1.5); Undead once GG-T3522 authors the weakness | Slot 4: Holy at any range |

- New `chromaninja_crimson_flash`: "Crimson Flash"; Skill; Fire; PickTile, Cross radius 1, EnemyOnly; BaseDamage 8 + ApplyBuff `burning`.
- New `chromaninja_radiant_star`: "Radiant Star"; Skill; Holy; PickActor, SingleActor, EnemyOnly, any foe in sight; Hits 2, BaseDamage 7.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `shadowstep_fade_step`, `shadowstep_smoke_veil`, `shadowstep_vanishing_cut`.

## 5.2 Batch 2

GG-T3508, continued. Same conventions and totals as 5.1.

### cleric - undead and poison-cloud stages: party-wide cleanse, a Holy rite that finds every Undead, and a line-wide stop

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `heal` | seed | S1 | none in particular (sustain) | Everyday tool: the single-target heal staple |
| 2 | `aegiswardens_cleansingvigil` | seed | C1 | Poison clouds (hag charge_miasma), blinding swarms (bat, ganger), phantom silence: the whole party at once | Party-wide cleanse plus a small heal |
| 3 | `cleric_turn_undead` | new | C6 | Every Undead-tagged foe on the board: undead, ghost, wraithknight, skelepede, cyberzombie, bloatdrowner, hoarfrostpede, lich | Holy owner; closes part of gap 2 (the weakness itself is GG-T3522) |
| 4 | `stasis` | seed | C15 | Haste supporters (mannequin, chronomancer, harpy02), a wave about to act together, bombers (cyberzombie) | Slot 4: every foe slides back |

- New `cleric_turn_undead`: "Turn Undead"; Spell; Holy; Auto, AllEnemies, OnlyVsTag `Undead`; BaseDamage 12 (OnlyVsTag as `technician_emp`).

Retired from this hero: `mass_heal`, `antidote`, `regen`, `rejuvenate`, `silence`, `quicken`, `sleep`, `aegiswardens_preemptiveward`, `aegiswardens_sanctuaryrite`.

### courier - tempo stages: hands out turns, delivers a cure across the board, knocks a flier's turn back

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `quicken` | seed | C15 | Haste races (chronomancer, mockingecho) and any turn the party needs sooner | Everyday tool: staple owned by Courier |
| 2 | `courier_slingshot` | new | C14 | Fliers and kiters: bat, flyingmonkey, vulture, harpy01-03, lampsnuffer | A pebble at any foe in sight that knocks its turn back |
| 3 | `courier_care_package` | new | C1 | Poison, blind, silence, sleep on one ally anywhere (frog, ganger, phantom, capling) | The card already says cleanse and aid |
| 4 | `haste_field` | seed | C15 | Bombers (cyberzombie) reached before they blow; Hopper brains outpaced | Slot 4: the whole party slides forward |

- New `courier_slingshot`: "Slingshot"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 6 + Pushback 0.5.
- New `courier_care_package`: "Care Package"; Spell; none (support); PickActor, SingleActor, AllyOnly; RemovesDebuffs + BaseHeal 6.

Retired from this hero: `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `tempoweave_shortcut`, `tempoweave_stumble`, `tempoweave_swap`.

### darktemplar - templar and caster stages: Dark blade for cultists, a gravity well to clump a wave, silences, and tears boons off

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `darktemplar_umbral_blade` | new | C7 | cultist01-03 (Dark x1.5) down a row | Everyday tool: a Dark row hit for a tank |
| 2 | `darktemplar_gravitywell` | seed | C12 | Scattered waves and kiters pulled one tile together into a pincer line | Heavy and Rooted foes hold |
| 3 | `deathguard_mana_siphon` | seed | C10 | Casters: hag, lich, hierarch, shardcaller, gloommender, cultists | Silence at range |
| 4 | `darktemplar_unmake` | new | C11 | templar, captain, cultist03 and every boon-lending foe: takes Empowered, Ward, Protection, Blurred or Regen off one adjacent foe | Slot 4: dispel in melee; closes half of gap 6 |

- New `darktemplar_umbral_blade`: "Umbral Blade"; Skill; Dark; PickActor, Row, EnemyOnly; BaseDamage 10.
- New `darktemplar_unmake`: "Unmake"; Skill; Dark; PickActor, SingleActor, EnemyOnly (adjacent by rule); StealsBoon (as `thief_swipeboon`: the Templar wears the boon).

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `poison`, `blackwitch_shadowbolt`, `attrition_bloodletting`, `deathguard_dark_communion`.

### defender - big-blow and backline-hunter stages: walls the line, bashes foes into walls, a Holy shield flare, and steps in for a hunted ally

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `shield_bash` | seed | C12 | Sentinels and kiters knocked into walls and each other; foes off a pincer round an ally | Everyday tool: staple owned by Defender |
| 2 | `vanguard_bulwark` | seed | C2 | Big single blows: cyclops, oni, minotaur04 (Berserker); Ward on every adjacent ally | Staple owned by Defender |
| 3 | `defender_aegis_flare` | new | C6 | lich, voidsentinel (Holy weak); Undead around the Defender once GG-T3522 lands | Holy ring around the tank |
| 4 | `defender_intercept` | new | C16 | Squishy, Weakest and Stalker hunters (ganger, lurker, fox, duskstalker, phantom): the hunted ally swaps out and the taunting Defender stands in its place | Slot 4: protect at range 3 |

- New `defender_aegis_flare`: "Aegis Flare"; Skill; Holy; Auto, Square radius 1 around the caster, EnemyOnly; BaseDamage 8.
- New `defender_intercept`: "Intercept"; Skill; none (movement); PickActor, SingleActor, AllyOnly, MaxRange 3; SwapsPlaces (as `tempoweave_swap`, without its cleanse).

Retired from this hero: `taunt`, `cleave`, `silence`, `sleep`, `antidote`, `guard_stance`, `aegisguard_sacred_challenge`, `aegisguard_judgment_of_warding`, `aegisguard_hands_of_mercy`, `shove`.

Retired from this hero besides the shared ones: `guard_stance` (self Ward: the same job as the battle's own Guard action, now on the Guard/Focus row of GG-T3495).

### dervish - infernal and berserker stages: a fire dance, slowing ground, a warding whirl and a blinding sandstorm

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `dervish_whirl` | seed | C2 | Big blows and area charges on the allies around it (Ward) | Everyday tool |
| 2 | `dervish_flame_dance` | new | C3 | wraithknight01-03 (Fire x1.5); slime, miasma, venom snare and ice tiles around the dancer | Fire tile reactions come with the element |
| 3 | `tempoweave_stumble` | seed | C4 | Hopper and Skirmisher brains slowed on a 3x3; fire tiles cleared | Staple owned by Dervish |
| 4 | `dervish_sandstorm` | new | C17 | Crit supporters and Berserker brains around the dancer (desert: steppinrazor, scorpion) | Slot 4: area Blind centred on itself |

- New `dervish_flame_dance`: "Flame Dance"; Skill; Fire; Auto, Cross radius 1 around the caster, EnemyOnly; BaseDamage 8 + ApplyBuff `burning`.
- New `dervish_sandstorm`: "Sandstorm"; Skill; Physical; Auto, Square radius 1 around the caster, EnemyOnly; BaseDamage 3 + ApplyBuff `blinded`.

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `tempoweave_shortcut`, `tempoweave_swap`.

### doctor - poison and brute stages: treats wound and ailment at once, puts a heavy hitter under, doses a big foe, and brings a fallen ally back

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `doctor_triage` | seed | C1 | Poison, blind, silence on one ally with a heal (frog, ganger, phantom) | Everyday tool |
| 2 | `sleep` | seed | C15 | Berserkers and bosses put to sleep for a turn (not the 22 sleep-immune constructs) | Staple owned by Doctor |
| 3 | `doctor_toxin` | new | C9 | Big-HP foes: cyclops, oni, mountaintroll, yeti, demonlord, greatsandmaw | Not on constructs, golems, cyber zombies |
| 4 | `doctor_resuscitate` | new | S1 | none in particular: a fallen ally back on a free tile beside the Doctor | Slot 4: the one revive in batches 1-2 |

- New `doctor_toxin`: "Toxin Dart"; Skill; Poison; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 4 + ApplyBuff `poisoned`.
- New `doctor_resuscitate`: "Resuscitate"; Spell; none (support); PickTile beside the caster; Revives + BaseHeal 15 (as `shieldmaiden_valkyrie`).

Retired from this hero: `heal`, `mass_heal`, `antidote`, `regen`, `rejuvenate`, `silence`, `quicken`, `aegiswardens_preemptiveward`, `aegiswardens_cleansingvigil`, `aegiswardens_sanctuaryrite`.

### drifter - infernal and Heavy stages: freezing area spells, Float that lets Heavy foes be moved, and thundersnow

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `frost` | seed | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5); mire, quicksand, fire tiles | Everyday tool: staple owned by Drifter |
| 2 | `drifter_float` | seed | C12 | Heavy foes made movable: mechaarmor, ward_engine, mountaintroll, treegolem, ironbarkgolem, heavytrooper02, minotaur02; a hero floats over mines and slime | The key that unlocks every other C12 hero |
| 3 | `drifter_thundersnow` | new | C5 | harpy01-03, minotaur01-04, heavytrooper01-04 (Lightning x1.5); Wet foes in a 3x3 | Its passive is shock_plating: Lightning fits |
| 4 | `drifter_frostnova` | seed | C4 | Ice-weak packs in a diamond | Slot 4: the big freeze |

- New `drifter_thundersnow`: "Thundersnow"; Spell; Lightning; PickTile, Square radius 1, EnemyOnly; BaseDamage 8.

Retired from this hero: `fireball`, `bolt`, `meteor`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `fieldcaster_trapline`, `fieldeng_mine`, `fieldcaster_resupplydrone`, `disrupt`.

### duelist - guarded and charging foes: opens a guard, ripostes a turn back, disarms a charge, and finishes the broken guard

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `duelist_open_guard` | new | C11 | Plated and guarded foes: soldier, ceramicknight, templar, captain; Shredded chips a plate pip a turn | Everyday tool: sets up slot 4 |
| 2 | `duelist_riposte` | seed | C15 | Skirmishers and fast brains knocked back on the timeline | Pushback 1.0 |
| 3 | `duelist_disarm` | new | C10 | Telegraphed charges in melee: icemauler, templar smite, wraithknight03, heavytrooper02-04 | Big stagger on one foe |
| 4 | `duelist_decisivecut` | seed | C11 | Any foe whose guard is already broken | Slot 4: staple owned by Duelist |

- New `duelist_open_guard`: "Open Guard"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `shredded`.
- New `duelist_disarm`: "Disarm"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + CastStagger 2.0.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `duelist_probingthrust`, `duelist_guardstance`.

### engineer - hazard-ground stages: patches ailments, buries a charge, projects a shield, foams away mire and slime

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `fieldeng_patch` | seed | C1 | Poison, blind, silence on one ally (scorpion, ganger, techgremlin) | Everyday tool: staple owned by Engineer |
| 2 | `engineer_buried_charge` | seed | S3 | Foes walking a known path (Hopper and Charger lines, the bull rush lane) | Hidden mine; Lightning or Fire arms it |
| 3 | `engineer_shield_projector` | new | C2 | Big single blows on the allies around the Engineer (cyclops, oni, minotaur04) | Protection on every adjacent ally |
| 4 | `engineer_foam_sprayer` | new | C13 | marshshambler mire, sandmaw/greatsandmaw quicksand, slime trails, miasma, fire and oil tiles | Slot 4: the Purifying Salts reaction as a hero tool |

- New `engineer_shield_projector`: "Shield Projector"; Skill; none (support); Auto, Cross radius 1 around the caster, AllyOnly; ApplyBuff `protection`.
- New `engineer_foam_sprayer`: "Foam Sprayer"; Skill; Physical; PickTile, Square radius 1; no damage, TileReaction `cleanse` (elements.json Reactions).

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `engineer_overclock`, `fieldeng_mine`, `fieldeng_overdrive`.

Retired from this hero besides the shared ones: `engineer_overclock` (Empowered on one ally: the job of `quicken` and `war_cry`, and a second S-code).

### fencer - plated and warded duellists: slowing thrusts, a lunge that swaps places, a bind that strips wards, an Arcane point through plate

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `duelist_probingthrust` | seed | C15 | Skirmishers and fast brains slowed a turn | Everyday tool: staple owned by Fencer |
| 2 | `fencer_fleche` | seed | C12 | A foe swapped back into the party's pincer line or onto a trap | Lunge through and trade tiles |
| 3 | `fencer_bind_blade` | new | C11 | Protection and Ward supporters, templars, cultist03: Marked cancels both and takes +15% | Dispel in melee by existing Marked |
| 4 | `fencer_needle_point` | new | C8 | Plated foes (Arcane goes around plates): soldier, ceramicknight, mechaarmor, templar, crystalbrute; ward_engine | Slot 4: Arcane owner |

- New `fencer_bind_blade`: "Bind"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + ApplyBuff `marked`.
- New `fencer_needle_point`: "Needle Point"; Skill; Arcane; PickActor, SingleActor, EnemyOnly, AdjacentOnly; Hits 2, BaseDamage 8.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `duelist_guardstance`, `duelist_decisivecut`.

## 5.3 Batch 3

GG-T3509. Same conventions as 5.1: 40 rows, 21 seed actives kept, 19 new, none re-homed. **No new
engine effect:** every new active is built from fields `abilities.json` already resolves
(`ApplyBuff`, `CastStagger`, `SunderPips`, `Pull`, `Knockback`, `Pushback`, `RemovesDebuffs`,
`MaxRange`, `Hits`). Names in quotes are Prose name ideas only; GG-T3514 authors names,
descriptions and card text in Prose and sets numbers in a test room.

**Starting roster (Progression.StartingRoster: knight, barbarian, cleric).** The Knight's first
three unlocks are the greenvalley answers: shove slimes and soldiers into a pincer (C12), keep a
ganger off the backline (C16), and pin a bat or harpy from range (C14). Barbarian (5.1) and Cleric
(5.2) cover swarms, fliers, plates, poison clouds and undead, so the opening party has a counter
for every greenvalley threat in 2.1 except Lightning (first owners: lancer and machinist here,
operative in batch 4).

**Owner counts after batches 1-3** (hero owners, from the rule-check script): C1 8, C2 3, C3 4,
C4 4, C5 5, C6 5, C7 3, C8 5, C9 3, C10 9, C11 8, C12 13, C13 5, C14 9, C15 9, C16 5, C17 7; S1 3,
S2 2, S3 4. Every theme now has at least three owners; C4 Ice (4) and C7 Dark (3) are the thinnest
elements and batch 4 onward should add Ice and Dark (rule 4 asks C7 for four).

**Gaps.** Gap 5 (fliers): `knight_javelin` roots a flier from range, the hero half of "grounded"
until GG-T3522 writes the rule. Gap 10 (ranged dispel of Regen/Empowered) is left for batch 4: no
class here fits it.

### fighter - charging and berserker stages: frightens a foe off, staggers a held cast, cracks a plate, throws sand

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `fighter_bell_ringer` | seed | C12 | A foe beside an ally reels back out of the pincer and does not attack (not Heavy, not bosses) | Everyday tool: Frightened |
| 2 | `fighter_stagger_blow` | new | C10 | Telegraphed charges in melee: icemauler, templar smite, captain/moorcaptain rally, heavytrooper02-04 | "Wins trades with stagger" made literal |
| 3 | `fighter_pommel_crack` | new | C11 | soldier, ceramicknight, templar, captain, crystalbrute: one plate pip a blow | Cheap guard-break for a party without Barbarian |
| 4 | `fighter_sand_toss` | new | C17 | Berserker brains (cyclops, oni, werewolf00, minotaur04, holdram) and crit supporters | Slot 4: Blind plus a step back |

- New `fighter_stagger_blow`: "Stagger Blow"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + CastStagger 1.5.
- New `fighter_pommel_crack`: "Pommel Crack"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + SunderPips 1.
- New `fighter_sand_toss`: "Sand Toss"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 3 + ApplyBuff `blinded` + Pushback 0.5.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `combobrawler_onetwoflurry`, `combobrawler_openingjab`, `combobrawler_knockoutcombo`.

### greenninja - poison-on-brutes and hopper stages: slows a hopper, needles a flier, clears its own poison, and clouds big-HP foes

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `pressure_point` | seed | C15 | Hopper and Skirmisher brains (frog, rabbit, wildgoat, harpy) Slowed | Everyday tool |
| 2 | `greenninja_venom_needle` | new | C14 | Fliers and kiters: bat, flyingmonkey, vulture, harpy01-03, hag; poisons big-HP ones | Not on constructs, golems, cyber zombies |
| 3 | `greenninja_antivenom` | new | C1 | Poison and blind on the ninja and every ally beside it (frog, toad00, lurker, naga00, scorpion, ganger) | The poison expert knows the cure: a fourth poison-stage cleanser |
| 4 | `poison` | seed | C9 | Big-HP foes in a cross: cyclops, oni, mountaintroll, minotaur, yeti, demonlord, greatsandmaw | Slot 4: staple owned by Green Ninja |

- New `greenninja_venom_needle`: "Venom Needle"; Skill; Poison; PickActor, SingleActor, EnemyOnly, any foe in sight; Hits 2, BaseDamage 4 + ApplyBuff `poisoned`.
- New `greenninja_antivenom`: "Antivenom"; Skill; none (support); Auto, Cross radius 1 around the caster, AllyOnly; RemovesDebuffs.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `ninja_fang`, `shadowstep_fade_step`, `shadowstep_smoke_veil`, `shadowstep_vanishing_cut`.

### harbinger - plated, caster and ice stages: an Arcane omen through plate, an eclipse that blinds, a word that unmakes a cast, and the meteor

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `harbinger_omen` | seed | C8 | Plated foes at any range (Arcane goes around plates); ward_engine (Physical x0); Slowed | Everyday tool |
| 2 | `harbinger_eclipse` | new | C17 | Crit supporters and Berserker brains in a 3x3 at range | Dark area Blind away from the caster |
| 3 | `disrupt` | seed | C10 | Casters and charges at any range: hag, lich, hierarch, chronomancer, infernalist02/03, demonlord | Staple owned by Harbinger |
| 4 | `meteor` | seed | C3 | wraithknight01-03 (Fire x1.5); icemauler, yeti, hoarfrostpede; ice, slime, miasma tiles | Slot 4: staple owned by Harbinger |

- New `harbinger_eclipse`: "Eclipse"; Spell; Dark; PickTile, Square radius 1, EnemyOnly; BaseDamage 5 + ApplyBuff `blinded`.

Retired from this hero: `fireball`, `frost`, `bolt`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `spellblade_quickstrike`, `spellblade_overchannel`, `spellblade_followthrough`.

### jadeknight - cultist and backline-hunter stages: Dark that heals the knight, a tether that drags the hunter in, and a cleaver for plate

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `drain_life` | seed | C7 | cultist01-03 (Dark x1.5) at range; sustains the tank | Everyday tool |
| 2 | `deathguard_dark_communion` | seed | S1 | none in particular (self heal and Regen) | Staple owned by Jade Knight |
| 3 | `jadeknight_tether` | new | C16 | Squishy, Weakest and Caster hunters (ganger, lurker, scorpion, phantom, harpy03) pulled off the backline onto the knight, Taunting it | Protect by pulling, where Defender swaps |
| 4 | `jadeknight_jade_cleaver` | new | C11 | soldier, ceramicknight, templar, mechaarmor, anchorhulk: two plate pips | Slot 4 |

- New `jadeknight_tether`: "Jade Tether"; Skill; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 4 + Pull 2 + ApplyBuff `taunting`.
- New `jadeknight_jade_cleaver`: "Jade Cleaver"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + SunderPips 2.

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `deathguard_mana_siphon`, `attrition_bloodletting`.

### knight - the opening stages: shoves into the pincer, takes the blow for a hunted ally, pins a flier, and judges the undead

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `shove` | seed | C12 | slime, soldiers, kiters pushed two tiles into the pincer line or a wall | Everyday tool: first unlock of a starting hero, feeds sliding |
| 2 | `knight_oath` | seed | C16 | ganger, goblinthug00, scorpion, steppinrazor (Squishy hunters): the Knight swaps in and wards the ally | Greenvalley's ganger answer |
| 3 | `knight_javelin` | new | C14 | bat, flyingmonkey, vulture, harpy01-03 rooted where they hang; hag, lampsnuffer | Part of gap 5: the flier is held for the pincer |
| 4 | `aegisguard_judgment_of_warding` | seed | C6 | lich (Holy x1.75), voidsentinel; Undead once GG-T3522 lands; marks holy light | Slot 4: staple owned by Knight |

- New `knight_javelin`: "Javelin"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + ApplyBuff `rooted`.

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `aegisguard_sacred_challenge`, `aegisguard_hands_of_mercy`.

### lancer - hazard-ground and harpy stages: hits and peels back, vaults over the hazard, skewers plate at two tiles, and throws a storm lance

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `skirmisher_hitandrun` | seed | C13 | Ambusher and Stalker brains: strike and step out of reach | Everyday tool: staple owned by Lancer |
| 2 | `lancer_polevault` | seed | C13 | Mire, quicksand, slime trail, mines and cracking floor between it and the pincer tile; Heavy foes vaulted | Lancer is the mobility specialist |
| 3 | `lancer_skewer` | new | C11 | soldier, ceramicknight, templar, crystalbrute, holdram at two tiles: two plate pips | Reach plus guard-break |
| 4 | `lancer_storm_lance` | new | C5 | harpy01-03, minotaur01-04, heavytrooper01-04, ward_engine (x1.5); any Wet frog or naga | Slot 4: Lightning at any range |

- New `lancer_skewer`: "Skewer"; Skill; Physical; PickActor, SingleActor, EnemyOnly, MaxRange 2; BaseDamage 10 + SunderPips 2.
- New `lancer_storm_lance`: "Storm Lance"; Skill; Lightning; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12 (Lightning exploits `wet`).

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `skirmisher_runningriot`, `skirmisher_blindside`, `grappling_hook`.

### machinist - flier, charger and Tech stages: a turret for three targets, the bar reactor, a barricade, and a tesla coil

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `machinist_turret` | seed | C14 | Fliers and kiters: up to three of bat, flyingmonkey, vulture, harpy01-03, hag | Everyday tool |
| 2 | `fieldeng_overdrive` | seed | S2 | none in particular (fills the party bar) | Staple owned by Machinist |
| 3 | `machinist_barricade` | seed | C16 | Stalker and Squishy hunters walled off the backline; charge_bull_rush and charge_ram_smash stop at it | Protect by terrain |
| 4 | `machinist_tesla_coil` | new | C5 | harpies, minotaurs, heavy troopers, Wet foes in a 3x3; staggers a held thunder or smite | Slot 4 |

- New `machinist_tesla_coil`: "Tesla Coil"; Skill; Lightning; PickTile, Square radius 1, EnemyOnly; BaseDamage 8 + CastStagger 1.0.

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `fieldeng_mine`, `fieldeng_patch`.

### martialartist - hopper, crowd and plated stages: an unbalancing palm, a sweep that clears a ring, an eye jab, and a ki strike through plate

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `martialartist_palm` | seed | C15 | Hopper and Skirmisher brains Slowed | Everyday tool |
| 2 | `martialartist_sweep_kick` | new | C12 | Every foe around the hero knocked one tile out, into walls, hazards or the next pincer | A surrounded hero's way out |
| 3 | `martialartist_eye_jab` | new | C17 | Crit supporters and Berserker brains adjacent | Blind that also slides the foe's turn back |
| 4 | `martialartist_ki_strike` | new | C8 | Plated foes and ward_engine (Arcane goes around plates, beats Physical x0) | Slot 4: Arcane in a fist |

- New `martialartist_sweep_kick`: "Sweep Kick"; Skill; Physical; Auto, Square radius 1 around the caster, EnemyOnly; BaseDamage 6 + Knockback 1.
- New `martialartist_eye_jab`: "Eye Jab"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 5 + ApplyBuff `blinded` + Pushback 0.5.
- New `martialartist_ki_strike`: "Ki Strike"; Skill; Arcane; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 14.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `combobrawler_openingjab`, `combobrawler_onetwoflurry`, `combobrawler_knockoutcombo`, `meditate`.

### monk - undead, caster and ailment stages: breath for the bar, a Holy palm, a quieting palm, and the flow that pours an ally's ailments into a foe

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `meditate` | seed | S2 | none in particular (party bar) | Everyday tool: staple owned by Monk |
| 2 | `monk_radiant_palm` | new | C6 | lich, voidsentinel (Holy weak); Undead once GG-T3522 lands | Holy in melee |
| 3 | `monk_quieting_palm` | new | C10 | Casters and charges adjacent: hag, lich, templar smite, cultists | Silence plus stagger |
| 4 | `monk_redirectflow` | seed | C1 | Poison, blind, silence, slow on an adjacent ally moved onto a foe (frog, ganger, phantom, slime) | Slot 4: cleanse that also hurts |

- New `monk_radiant_palm`: "Radiant Palm"; Skill; Holy; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 12 + Pushback 0.5.
- New `monk_quieting_palm`: "Quieting Palm"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + ApplyBuff `silenced` + CastStagger 1.0.

Retired from this hero: `heal`, `mass_heal`, `antidote`, `regen`, `rejuvenate`, `silence`, `quicken`, `sleep`, `whiteninja_moonlit`, `skirmishmenders_guardiansrush`, `skirmishmenders_flowingcurrent`, `skirmishmenders_coveringwithdrawal`.

### myrmidon - line and charger stages: rushes a foe back, stomps a ring out, staggers a row of charges, and spears a flier down

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `myrmidon_shield_rush` | seed | C12 | A foe two tiles off knocked a tile back into a wall or pincer | Everyday tool |
| 2 | `juggernaut_war_stomp` | seed | C12 | Every adjacent foe shoved a step and Taunting the Myrmidon | Staple owned by Myrmidon |
| 3 | `myrmidon_phalanx_strike` | new | C10 | A row of held charges: captain/moorcaptain rally, heavytrooper02-04, holdram, templar smite | Row stagger |
| 4 | `myrmidon_spear_cast` | new | C14 | Fliers and kiters dragged one tile toward the line: bat, harpy01-03, hag, hookthrower | Slot 4: reach for a juggernaut |

- New `myrmidon_phalanx_strike`: "Phalanx Strike"; Skill; Physical; PickActor, Row, EnemyOnly, AdjacentOnly; BaseDamage 8 + CastStagger 1.0.
- New `myrmidon_spear_cast`: "Spear Cast"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 10 + Pull 1.

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `grappling_hook`, `juggernaut_unstoppable_momentum`, `juggernaut_overrun`, `shove`.

## 5.4 Batch 4

GG-T3530. Same conventions as 5.1: 40 rows, 18 seed actives kept, 22 new, none re-homed. Two seeds
are dropped to keep rule 2 (one S-code): `combobrawler_openingjab` (Pugilist keeps onetwoflurry; the
jab is its weaker half) and `raider_plunder` (a single-target copy of `mug`, which part 1 gives the
Raider); both are retired from heroes. Names in quotes are Prose name ideas only; GG-T3515 authors
names, descriptions and card text in Prose and sets numbers in a test room.

**What this batch adds to the thin themes.** C7 Dark gets two owners (`nighthunter_shadow_shot`,
`odachi_moonless_draw`): rule 4's four is met. C4 Ice gets two (`operative_cryo_mine`, Panda Girl's
snowball and avalanche): infernalist and hellspawn stages now have six parties. C2 Ward and immunity
gets two (Paladin's runeward and `paladin_steadfast_oath`, the first active that grants a status
immunity: Steadfast `Wards` sleep and frightened; Prizefighter's cover-up). Poison stages get a
fifth cleanser (`pandagirl_tea_ceremony`).

**Owner counts after batches 1-4** (hero owners, from the rule-check script): C1 9, C2 5, C3 8,
C4 6, C5 6, C6 6, C7 5, C8 6, C9 5, C10 11, C11 12, C12 14, C13 7, C14 10, C15 12, C16 7, C17 7; S1 5,
S2 3, S3 6. Every element (C3-C8) now has at least four owners (rule 4).

**Gap 10 (ranged dispel of Regen/Empowered/Blurred).** `redmage_dispel` is `StealsBoon` at range 3:
the Red Mage lifts Empowered, Ward, Protection, Blurred or Regen off a templar or `cultist03` behind
their line. **Engine check for GG-T3515:** `SwipeBoon.Can` requires adjacency today; the apply ticket
lets it honour `MaxRange` (one condition) or moves the active to GG-T3511's new-effect list. Raider
adds a second melee dispel (`raider_strip`).

**Engine checks.** `Vaults` on a hero other than the Lancer (`redninja_ember_vault`) is the same
check as 5.1; `ApplyBuff` `steadfast` from an ally-pick Spell and `poisoned` from a Physical Skill
are new pairings to confirm in a test room.

### nighthunter - cultist and fleeing-foe stages: a festering cut, a hamstring, a Dark shot from the dark, and a step back out of reach

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `opportunist_exploit` | seed | C9 | Big-HP brutes: cyclops, oni, mountaintroll, minotaur, werewolf00, greymane | Everyday tool: staple owned by Night Hunter; not on constructs, golems, cyber zombies |
| 2 | `nighthunter_hamstring` | new | C15 | Skirmisher, Hopper and Stalker brains (fox, duskstalker, rabbit, wildgoat) held for the pincer | Rooted: the prey stops running |
| 3 | `nighthunter_shadow_shot` | new | C7 | cultist01-03 (Dark x1.5) at any range; blinds a crit supporter | Dark reach |
| 4 | `disengage` | seed | C13 | Ambusher brains and telegraphed melee charges: the hunter steps two tiles clear | Slot 4: leaves the charge hitting air |

- New `nighthunter_hamstring`: "Hamstring"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + ApplyBuff `rooted`.
- New `nighthunter_shadow_shot`: "Shadow Shot"; Skill; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 10 + ApplyBuff `blinded`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `poison`, `ninja_fang`, `opportunist_chain_the_opening`, `opportunist_collect_the_debt`.

### odachi - plated and cultist stages: a long draw at two tiles, a guard-breaking blow, a moonless cut, and a bleeding cut for brutes

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `odachi_long_draw` | seed | S3 | Anything at two tiles | Everyday tool: the one brute-force slot |
| 2 | `brawler_guard_break` | seed | C11 | soldier, ceramicknight, templar, captain, Guardian brains knocked off their guard | Staple owned by Odachi |
| 3 | `odachi_bleeding_cut` | new | C9 | Big-HP foes: cyclops, oni, minotaur, yeti, demonlord, greatsandmaw | Not on constructs, golems, cyber zombies |
| 4 | `odachi_moonless_draw` | new | C7 | cultist01-03 (Dark x1.5) at two tiles; blinds a Berserker | Slot 4: Dark long blade |

- New `odachi_bleeding_cut`: "Bleeding Cut"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `poisoned`.
- New `odachi_moonless_draw`: "Moonless Draw"; Skill; Dark; PickActor, SingleActor, EnemyOnly, MaxRange 2; BaseDamage 14 + ApplyBuff `blinded`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `poison`, `duelist_decisivecut`, `brawler_wide_cleave`, `brawler_second_wind`.

### operative - amphibian, harpy and infernal stages: a storm bolt, a lightning trap line, a cryo mine, and the time bomb

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `bolt` | seed | C5 | frog, toad00, naga00, tidestrider, stormcaller (Aquatic, Lightning x1.5); harpies, minotaurs, heavy troopers | Everyday tool: staple owned by Operative |
| 2 | `fieldcaster_trapline` | seed | C5 | Hopper and Skirmisher brains down a row Slowed; Aquatic foes x1.5 | Staple owned by Operative |
| 3 | `operative_cryo_mine` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) in a 3x3; mire, quicksand and fire tiles cleared | Ice for a tech party |
| 4 | `operative_timebomb` | seed | C3 | wraithknight01-03, icemauler, yeti, hoarfrostpede, PlantBased foes (Fire x1.5) around the marked foe | Slot 4 |

- New `operative_cryo_mine`: "Cryo Mine"; Spell; Ice; PickTile, Square radius 1, EnemyOnly; BaseDamage 8 + ApplyBuff `frozen` (Ice tile reactions come with the element).

Retired from this hero: `fireball`, `frost`, `meteor`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `fieldeng_overdrive`, `fieldeng_mine`, `fieldcaster_resupplydrone`, `disrupt`.

### paladin - undead and sleep stages: mercy that heals and wards, a runeward, a Holy smite, and an oath no sleep or fear breaks

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `aegisguard_hands_of_mercy` | seed | S1 | none in particular (heal and Ward one ally) | Everyday tool: staple owned by Paladin |
| 2 | `warden_runeward` | seed | C2 | Big single blows on one ally: cyclops, oni, minotaur04 | Ward before the blow |
| 3 | `paladin_holy_smite` | new | C6 | Undead (Holy x1.5 since GG-T3522): undead, ghost, wraithknight, skelepede; lich x1.75, voidsentinel | Holy in melee for a tank |
| 4 | `paladin_steadfast_oath` | new | C2 | capling (sleep) and Frightened on one ally; braced against shoves | Slot 4: status immunity as an active |

- New `paladin_holy_smite`: "Holy Smite"; Skill; Holy; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 14.
- New `paladin_steadfast_oath`: "Steadfast Oath"; Spell; none (support); PickActor, SingleActor, AllyOnly; ApplyBuff `steadfast` (Wards sleep and frightened, Braces).

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `heal`, `vanguard_bulwark`, `aegisguard_sacred_challenge`, `aegisguard_judgment_of_warding`.

### pandagirl - infernal and poison stages: a taunting slam, a snowball, a tea break that clears poison, and an avalanche

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `pandagirl_slam` | seed | C16 | Squishy and Weakest hunters (ganger, lurker, scorpion) Taunted onto the panda | Everyday tool |
| 2 | `pandagirl_snowball` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) at any range; Slowed | Ice reach |
| 3 | `pandagirl_tea_ceremony` | new | C1 | Poison and blind on the panda and every ally beside it (frog, toad00, naga00, lurker, ganger, bat) | Poison-stage cleanser for a tank party |
| 4 | `pandagirl_avalanche` | new | C4 | Ice-weak packs in a 3x3 Frozen; fire tiles cleared, floodwater frozen | Slot 4: the big freeze |

- New `pandagirl_snowball`: "Snowball"; Skill; Ice; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + ApplyBuff `slowed`.
- New `pandagirl_tea_ceremony`: "Tea Ceremony"; Skill; none (support); Auto, Square radius 1 around the caster, AllyOnly; BaseHeal 6 + RemovesDebuffs.
- New `pandagirl_avalanche`: "Avalanche"; Skill; Ice; PickTile, Square radius 1, EnemyOnly; BaseDamage 10 + ApplyBuff `frozen`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `berserker_wildswing`, `berserker_skullrattle`, `berserker_lastmanswinging`, `grappling_hook`.

### prizefighter - berserker stages: calls the brute out, covers up for the blow, and knocks it out

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `second_wind` | seed | S1 | none in particular (self heal) | Everyday tool |
| 2 | `prizefighter_call_out` | new | C16 | Backline hunters at any range (ganger, steppinrazor, phantom, harpy03) Taunted onto the fighter | Pairs with slot 3 |
| 3 | `prizefighter_cover_up` | new | C2 | Big single blows of cyclops, oni, minotaur04 on the fighter | Ward on self after the call-out |
| 4 | `combobrawler_knockoutcombo` | seed | C15 | Berserker brains put to Sleep (not the sleep-immune constructs) | Slot 4: staple owned by Prizefighter |

- New `prizefighter_call_out`: "Call Out"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 0 + ApplyBuff `taunting`.
- New `prizefighter_cover_up`: "Cover Up"; Skill; none (support); Self, Auto; ApplyBuff `ward`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `combobrawler_openingjab`, `combobrawler_onetwoflurry`.

### pugilist - plated, charger and crowd stages: the flurry, a hook through the guard, a counter that staggers a cast, and an uppercut

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `combobrawler_onetwoflurry` | seed | S3 | Anything adjacent | Everyday tool: staple owned by Pugilist |
| 2 | `pugilist_hook` | new | C11 | soldier, ceramicknight, templar, crystalbrute: one plate pip a blow | Guard-break in a fist |
| 3 | `pugilist_counter` | new | C10 | Held charges in melee: icemauler, templar smite, captain rally, heavytrooper02-04 | Stagger |
| 4 | `pugilist_uppercut` | new | C12 | A foe knocked two tiles into a wall, hazard or the next pincer (not Heavy) | Slot 4 |

- New `pugilist_hook`: "Hook"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + SunderPips 1.
- New `pugilist_counter`: "Counter"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + CastStagger 1.0.
- New `pugilist_uppercut`: "Uppercut"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 12 + Knockback 2.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `combobrawler_openingjab`, `combobrawler_knockoutcombo`.

### raider - plant, templar and runner stages: mugs a crowd, torches the field, strips a boon, and bolas a runner

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `mug` | seed | S2 | none in particular (fills the bar from every adjacent foe) | Everyday tool: staple owned by Raider |
| 2 | `raider_bola` | new | C15 | Skirmisher and Hopper brains, fliers (bat, harpy01-03) Rooted at any range | Holds a runner for the pincer |
| 3 | `raider_torch` | new | C3 | PlantBased foes (treegolem, ironbarkgolem, heartwoodcolossus; Fire x1.5), wraithknight; slime, miasma, ice tiles | Fire for a melee party |
| 4 | `raider_strip` | new | C11 | templar, captain, cultist03: takes Empowered, Ward, Protection, Blurred or Regen off one adjacent foe | Slot 4: melee dispel |

- New `raider_bola`: "Bola"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 4 + ApplyBuff `rooted`.
- New `raider_torch`: "Torch"; Skill; Fire; PickTile, Cross radius 1, EnemyOnly; BaseDamage 8 + ApplyBuff `burning`.
- New `raider_strip`: "Strip"; Skill; Physical; PickActor, SingleActor, EnemyOnly (adjacent by rule); StealsBoon.

Retired from this hero: `cleave`, `war_cry`, `steal`, `teleport`, `quicken`, `raider_plunder`, `skirmisher_blindside`, `skirmisher_hitandrun`, `skirmisher_runningriot`, `grappling_hook`.

### redmage - ice-foe, plated and templar stages: the fireball, a firewall, the Arcane spellblade, and a dispel at range

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `fireball` | seed | C3 | wraithknight01-03, icemauler, yeti, hoarfrostpede, PlantBased foes (Fire x1.5) | Everyday tool: staple owned by Red Mage |
| 2 | `firewall` | seed | C3 | Chargers and Stalkers walled off; oil from `alchemist_oilflask` lights | Fire terrain |
| 3 | `spellblade_overchannel` | seed | C8 | Plated foes and ward_engine (Arcane goes around plates, beats Physical x0) | Staple owned by Red Mage |
| 4 | `redmage_dispel` | new | C11 | templar, cultist03 and every Regen, Empowered or Blurred supporter behind its line | Slot 4: closes gap 10 (engine check above) |

- New `redmage_dispel`: "Dispel"; Spell; Arcane; PickActor, SingleActor, EnemyOnly, MaxRange 3; StealsBoon (Empowered, Ward, Protection, Blurred or Regen).

Retired from this hero: `frost`, `bolt`, `meteor`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `charge_fireball`, `spellblade_quickstrike`, `spellblade_followthrough`.

### redninja - ice-foe, flier and charger stages: a burning star, a vault over the hazard, a flash that staggers, and the flame lance

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `redninja_cinder_star` | new | C14 | Fliers and kiters: bat, flyingmonkey, vulture, harpy01-03, hag; burns PlantBased ones | Everyday tool |
| 2 | `redninja_ember_vault` | new | C13 | Mire, quicksand, slime trail and cracking floor between the ninja and the pincer tile | Vaults like the Lancer |
| 3 | `redninja_flash_powder` | new | C10 | A pack of held charges in a 3x3 (captain rally, heavytrooper02-04, templar smite) | Stagger; Fire clears slime and ice tiles |
| 4 | `flame_lance` | seed | C3 | wraithknight, icemauler, yeti, hoarfrostpede, PlantBased foes down a row | Slot 4 |

- New `redninja_cinder_star`: "Cinder Star"; Skill; Fire; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + ApplyBuff `burning`.
- New `redninja_ember_vault`: "Ember Vault"; Skill; none; PickTile, SingleTile, EmptyOnly; IsTeleport + Vaults (as `lancer_polevault`).
- New `redninja_flash_powder`: "Flash Powder"; Skill; Fire; PickTile, Square radius 1, EnemyOnly; BaseDamage 4 + CastStagger 1.0.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `ninja_fang`, `shadowstep_fade_step`, `shadowstep_smoke_veil`, `shadowstep_vanishing_cut`.

## 5.5 Batch 5

GG-T3510. Same conventions as 5.1: 40 rows, 20 seed actives kept, 20 new, none re-homed. Two
batch-local calls: `opportunist_collect_the_debt` is coded C7 (it deals Dark damage; part 1 filed it
under C9) so the Ripper raises the thin Dark count, and Sister drops `sister_benediction` and
`aetherist_aetherpour` (both S1) to keep rule 2; both are retired from heroes. Names in quotes are
Prose name ideas only; GG-T3516 authors names, descriptions and card text in Prose and sets numbers
in a test room.

**What this batch adds to the thin themes.** C2 Ward and immunity gets four new owners (Sage's
spellshield, `ronin_unbroken_stance`, `shieldmaiden_hymn`, `sister_sanctuary`); two of them grant
`steadfast`, so sleep and fear immunity now has three heroes. C9 gets three (Ripper, Sellsword,
Slasher) on top of Ritualist's festering mark. C7 Dark gets Ripper's collect-the-debt, Ritualist's
curse of fate and Sage's harm-into-hope. S2 gets two (`ritualist_soul_siphon`,
`streetfighter_shakedown`). C6 Holy gets three (Sage, Shieldmaiden, Sister): undead stages are the
commonest Holy ask now that GG-T3522 made all 18 Undead weak.

**Owner counts after batches 1-5** (hero owners, from the rule-check script): C1 10, C2 9, C3 8,
C4 6, C5 7, C6 9, C7 8, C8 6, C9 9, C10 16, C11 14, C12 15, C13 9, C14 10, C15 15, C16 10, C17 9;
S1 8, S2 5, S3 7. C2 (5 to 9), C7 (5 to 8), C9 (5 to 9) and S2 (3 to 5) rose most; C4 Ice and C8
Arcane (6 each) are now the thinnest themes and batch 6 onward should lean there.

**Engine checks for GG-T3516.** `skirmishmenders_coveringwithdrawal` heals 8 today and nothing else;
part 1 owns it as C1, so the apply ticket adds `RemovesDebuffs` (an existing field) to it. `steadfast`
from an Auto Cross ally shape (`shieldmaiden_hymn`) and on Self (`ronin_unbroken_stance`) extend the
Spell pairing 5.4 asks to confirm. `speedster_afterimage` is coded C16 on the reading that its
`Afterimage` decoy draws foe attacks; if a test room shows hunters ignore it, it becomes C13 and the
Speedster still meets rule 3. `streetfighter_shakedown` is `StealsAbilityCurrency` on a damaging hit;
it must read differently from the Thief's `steal` on the card (damage first, a smaller take).

**Gaps.** None closed. Note for GG-T3511: no new counter gap found; C10 (16) and C12 (15) are now
crowded, so later batches should prefer C4, C8 and C3 where a class fits.

### ripper - brute and cultist stages: flays plate, opens a festering gut wound, hobbles a runner, and collects in Dark

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `ripper_flay` | seed | C11 | soldier, ceramicknight, templar, crystalbrute: Shredded chips a plate pip and stacks Physical damage | Everyday tool |
| 2 | `ripper_gut` | new | C9 | Big-HP foes: cyclops, oni, mountaintroll, minotaur, werewolf00, greymane, yeti | Not on constructs, golems, cyber zombies |
| 3 | `ripper_hobble` | new | C15 | Skirmisher, Hopper and Stalker brains adjacent (fox, rabbit, wildgoat, duskstalker) Slowed | Keeps the prey in the pincer |
| 4 | `opportunist_collect_the_debt` | seed | C7 | cultist01-03 (Dark x1.5); heals the Ripper | Slot 4: staple owned by Ripper, coded Dark |

- New `ripper_gut`: "Gut"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `poisoned`.
- New `ripper_hobble`: "Hobble"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + ApplyBuff `slowed`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `poison`, `opportunist_exploit`, `opportunist_chain_the_opening`.

### ritualist - cultist, caster and brute stages: a festering hex, a soul siphon for the bar, a binding circle, and the curse of fate

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `hexweaver_festeringmark` | seed | C9 | Big-HP foes at range: cyclops, oni, minotaur, yeti, demonlord, greatsandmaw | Everyday tool: staple owned by Ritualist |
| 2 | `ritualist_soul_siphon` | new | S2 | none in particular (takes bar from a foe at range) | The one S-code |
| 3 | `ritualist_binding_circle` | new | C10 | Casters and charges in a diamond at range: hag, lich, hierarch, cultists, infernalist02/03 | Area silence |
| 4 | `hexweaver_curseoffate` | seed | C7 | cultist01-03 (Dark x1.5) in a diamond; poisons big-HP foes in it | Slot 4: staple owned by Ritualist |

- New `ritualist_soul_siphon`: "Soul Siphon"; Spell; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 4 + StealsAbilityCurrency.
- New `ritualist_binding_circle`: "Binding Circle"; Spell; Dark; PickTile, Diamond radius 1, EnemyOnly; BaseDamage 4 + ApplyBuff `silenced`.

Retired from this hero: `fireball`, `frost`, `bolt`, `meteor`, `shock_wave`, `cross_hit`, `poison`, `sleep`, `slow`, `charge_fireball`, `hexweaver_bloodharvest`.

### ronin - charger, hazard and sleep stages: a breath that mends, a draw that staggers, a drifting step, and a stance no sleep or fear breaks

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `focus_breath` | seed | S1 | none in particular (self Regen) | Everyday tool |
| 2 | `ronin_iaido` | new | C10 | Held charges at two tiles: captain/moorcaptain rally, icemauler, templar smite, heavytrooper02-04 | Stagger from the draw |
| 3 | `ronin_drifting_step` | new | C13 | Mire, quicksand, slime trail and death marks: the ronin steps two tiles to a free tile | Hazard ground |
| 4 | `ronin_unbroken_stance` | new | C2 | capling (sleep) and Frightened; braced against shoves and anchor pulls | Slot 4: status immunity on self |

- New `ronin_iaido`: "Iaido"; Skill; Physical; PickActor, SingleActor, EnemyOnly, MaxRange 2; BaseDamage 10 + CastStagger 1.0.
- New `ronin_drifting_step`: "Drifting Step"; Skill; none; PickTile, SingleTile, EmptyOnly, MaxRange 2; IsTeleport.
- New `ronin_unbroken_stance`: "Unbroken Stance"; Skill; none (support); Self, Auto; ApplyBuff `steadfast`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `skirmisher_hitandrun`, `duelist_probingthrust`, `duelist_guardstance`, `duelist_decisivecut`.

### sage - caster, cultist and undead stages: silences a caster, shields and cleanses an ally, harms foes while mending allies, and speaks a hallowed word

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `silence` | seed | C10 | Casters and charges at range: hag, chronomancer, lich, hierarch, cultists | Everyday tool: staple owned by Sage |
| 2 | `warden_spellshield` | seed | C2 | Big blows on one ally Warded, and its debuffs stripped (poison, blind, silence) | Ward plus cleanse |
| 3 | `hexmenders_harmintohope` | seed | C7 | cultist01-03 (Dark x1.5) in a cross while allies in it heal | Staple owned by Sage |
| 4 | `sage_hallowed_word` | new | C6 | Undead (Holy x1.5): undead, ghost, wraithknight, skelepede; lich x1.75, voidsentinel, at any range | Slot 4: Holy reach |

- New `sage_hallowed_word`: "Hallowed Word"; Spell; Holy; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12 + ApplyBuff `slowed`.

Retired from this hero: `heal`, `mass_heal`, `antidote`, `regen`, `rejuvenate`, `quicken`, `sleep`, `charge_fireball`, `hexmenders_thornedhex`, `hexmenders_mirrorcurse`, `meditate`, `disrupt`.

### sellsword - backline-hunter, brute and charger stages: a paid rush, a bodyguard contract, a dirty blade, and a crossbow bolt that breaks a cast

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `adrenaline_rush` | seed | S3 | none in particular (self Empowered) | Everyday tool: the one brute-force slot |
| 2 | `sellsword_bodyguard` | new | C16 | Squishy, Weakest and Caster hunters (ganger, lurker, scorpion, phantom, harpy03): the sellsword intercepts for one ally | Guarded on an ally |
| 3 | `sellsword_dirty_blade` | new | C9 | Big-HP foes: cyclops, oni, minotaur, werewolf00, greymane, demonlord | Not on constructs, golems, cyber zombies |
| 4 | `sellsword_crossbow_bolt` | new | C10 | Held charges at any range: hag miasma, infernalist02/03, harpy02, heavytrooper02-04, lich | Slot 4: ranged stagger |

- New `sellsword_bodyguard`: "Bodyguard"; Skill; none (support); PickActor, SingleActor, AllyOnly, MaxRange 2; ApplyBuff `guarded`.
- New `sellsword_dirty_blade`: "Dirty Blade"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + ApplyBuff `poisoned`.
- New `sellsword_crossbow_bolt`: "Crossbow Bolt"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + CastStagger 1.0.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `duelist_probingthrust`, `duelist_guardstance`, `duelist_decisivecut`.

### shieldmaiden - backline-hunter, sleep and undead stages: a row taunt, a hymn no sleep or fear breaks, the valkyrie's mending, and a spear of dawn

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `warlord_battle_cry` | seed | C16 | A row of hunters (ganger, steppinrazor, lurker, phantom) Taunted onto the shieldmaiden | Everyday tool: staple owned by Shieldmaiden |
| 2 | `shieldmaiden_hymn` | new | C2 | capling (sleep) and Frightened on the shieldmaiden and every ally beside her line; braced against shoves | Party-side status immunity |
| 3 | `shieldmaiden_valkyrie` | seed | S1 | none in particular (large self heal) | The one S-code |
| 4 | `shieldmaiden_dawn_spear` | new | C6 | Undead (Holy x1.5) and lich x1.75, voidsentinel at any range; pins a flier | Slot 4: Holy throw |

- New `shieldmaiden_hymn`: "Shield Hymn"; Skill; none (support); Auto, Cross radius 1 around the caster, AllyOnly; ApplyBuff `steadfast`.
- New `shieldmaiden_dawn_spear`: "Dawn Spear"; Skill; Holy; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12 + ApplyBuff `rooted`.

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `warlord_rally_point`, `warlord_marked_for_warband`.

### sister - poison, big-blow and undead stages: the party heal, a rescue that clears ailments, a sanctuary ward, and a holy light

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `mass_heal` | seed | S1 | none in particular (party heal) | Everyday tool: staple owned by Sister |
| 2 | `skirmishmenders_coveringwithdrawal` | seed | C1 | Poison, blind, silence, slow on one ally (frog, toad00, naga00, ganger, phantom, slime) | Staple owned by Sister; engine check above |
| 3 | `sister_sanctuary` | new | C2 | Big single blows (cyclops, oni, minotaur04) on the sister and every ally around her Warded | Area ward |
| 4 | `sister_holy_light` | new | C6 | Undead in a 3x3 (Holy x1.5): undead, ghost, skelepede packs; lich, voidsentinel; clears poison cloud | Slot 4: Holy area |

- New `sister_sanctuary`: "Sanctuary"; Spell; none (support); Auto, Square radius 1 around the caster, AllyOnly; ApplyBuff `ward`.
- New `sister_holy_light`: "Holy Light"; Spell; Holy; PickTile, Square radius 1, EnemyOnly; BaseDamage 10.

Retired from this hero: `heal`, `antidote`, `regen`, `rejuvenate`, `silence`, `quicken`, `sleep`, `sister_benediction`, `skirmishmenders_guardiansrush`, `aetherist_aetherpour`.

### slasher - plated, line and brute stages: a rending slash, a row sweep, an opened vein, and a cut above the eye

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `slasher_rending_slash` | seed | C11 | soldier, ceramicknight, templar, crystalbrute: Shredded chips a plate pip | Everyday tool |
| 2 | `brawler_wide_cleave` | seed | C12 | A row of foes shoved back into walls, hazards or the next pincer | Staple owned by Slasher |
| 3 | `slasher_open_vein` | new | C9 | Big-HP foes: cyclops, oni, mountaintroll, minotaur, yeti, greatsandmaw | Not on constructs, golems, cyber zombies |
| 4 | `slasher_brow_cut` | new | C17 | Berserker brains (cyclops, oni, werewolf00, minotaur04, holdram) and crit supporters adjacent | Slot 4: blood in the eyes |

- New `slasher_open_vein`: "Open Vein"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `poisoned`.
- New `slasher_brow_cut`: "Brow Cut"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + ApplyBuff `blinded`.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `poison`, `brawler_guard_break`, `brawler_second_wind`.

### speedster - hazard, tempo and harpy stages: a running riot down the row, a blitz, an afterimage decoy, and a static dash

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `skirmisher_runningriot` | seed | C13 | Mire, quicksand, slime trail crossed in one dash down the row, hitting what stands in it | Everyday tool: staple owned by Speedster |
| 2 | `speedster_blitz` | seed | C15 | Haste supporters and Skirmisher brains outpaced: the speedster jumps its own turn forward | Self tempo |
| 3 | `speedster_afterimage` | seed | C16 | Stalker and Squishy hunters (fox, duskstalker, phantom, ganger) strike the decoy, not the backline | Engine check above |
| 4 | `speedster_static_dash` | new | C5 | harpies, minotaurs, heavy troopers and Aquatic foes (x1.5) down a row; Wet foes too | Slot 4: Lightning by friction |

- New `speedster_static_dash`: "Static Dash"; Skill; Lightning; PickDirection, Row, EnemyOnly; BaseDamage 12 (as `skirmisher_runningriot`'s shape; Lightning exploits `wet`).

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `skirmisher_blindside`, `skirmisher_hitandrun`.

### streetfighter - berserker, charger and bar-hungry stages: a blind-side hit, a shakedown, a low blow, and the sucker punch

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `skirmisher_blindside` | seed | C17 | Crit supporters and Berserker brains (cyclops, oni, werewolf00, minotaur04) | Everyday tool: staple owned by Street Fighter |
| 2 | `streetfighter_shakedown` | new | S2 | none in particular (takes bar from an adjacent foe with a hit) | The one S-code; engine check above |
| 3 | `streetfighter_low_blow` | new | C10 | Held charges in melee: icemauler, templar smite, captain rally, heavytrooper02-04 | Stagger |
| 4 | `streetfighter_sucker_punch` | seed | C15 | A Berserker or brute put to Sleep (not the sleep-immune constructs) | Slot 4 |

- New `streetfighter_shakedown`: "Shakedown"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 6 + StealsAbilityCurrency.
- New `streetfighter_low_blow`: "Low Blow"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + CastStagger 1.0.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `berserker_skullrattle`, `skirmisher_hitandrun`, `skirmisher_runningriot`.

## 5.6 Batch 6

GG-T3535 (part of GG-T3510). Same conventions as 5.1: 40 rows, 23 seed actives kept, 17 new, none
re-homed. Batch-local calls: the Thief keeps `steal` (its part 1 staple) and drops `thief_snatch`
(the second S2, a copy of `streetfighter_shakedown`) to keep rule 2; `war_cry` comes to the Warchief
as part 1's new carrier. Names in quotes are Prose name ideas only; GG-T3517 authors names,
descriptions and card text in Prose and sets numbers in a test room.

**What this batch adds to the thin themes.** As asked after 5.5, it leans on the elements. C4 Ice
gets five owners (Swordmaster, Technician, Tinkerer, White Ninja, White Witch): infernalist and
hellspawn stages, mire, quicksand and fire tiles now have eleven parties. C8 Arcane gets five
(Striker, Swordmaster, Technician, White Ninja, White Witch): plated stages get spells and blades that
go around plates. C3 Fire gets two (Tinkerer, Warchief) for wraith knights, ice foes and plants. One
seed is coded C12 (`tinkerer_magnetize`) and one C10 (`fieldeng_mine`); no new C10 or C12 active.

**Owner counts after batches 1-6** (hero owners, from the rule-check script): C1 11, C2 11, C3 10,
C4 11, C5 9, C6 9, C7 9, C8 11, C9 11, C10 17, C11 17, C12 17, C13 11, C14 10, C15 17, C16 13,
C17 9; S1 10, S2 6, S3 9. Every element (C3-C8) is now at nine or more.

**Engine checks for GG-T3517.** `IsTeleport` on `thief_slip_away` and `vampire_mist_form` is the
same check as `ronin_drifting_step` (5.5). `tinkerer_flame_jet` and `technician_cryo_spray` use the
PickDirection Row shape of `speedster_static_dash`. `war_cry` is not on the Warchief today: the apply
ticket adds it. `marked` from a Physical-hit Arcane Skill (`striker_arc_strike`) and `frozen` from a
ranged Spell (`tinkerer_freeze_ray`) are new pairings to confirm in a test room.

**Gaps.** None closed, none found. Note for GG-T3511: C10, C11, C12 and C15 (17 each) are
the crowded themes; batch 7 should prefer C6, C7 and C17 (9 each) where a class fits.

### striker - plated, Wet and harpy stages: a quick opener, three cuts into the opening, an Arcane mark through plate, and a thunder kick

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `opportunist` | seed | S3 | none in particular (fast adjacent hit) | Everyday tool: the one S-code |
| 2 | `striker_arc_strike` | new | C8 | soldier, ceramicknight, templar, captain, crystalbrute: goes around plates and strips Protection and Ward | Marked sets up the pincer |
| 3 | `duelist_exploit_opening` | seed | C11 | Plated and Guardian foes (templar, ceramicknight, icemauler) worn down by three cuts | Staple owned by Striker |
| 4 | `striker_thunder_kick` | new | C5 | harpies, minotaurs, heavy troopers and Aquatic foes (x1.5), Wet foes; kicked one tile back | Slot 4: Lightning |

- New `striker_arc_strike`: "Arc Strike"; Skill; Arcane; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `marked`.
- New `striker_thunder_kick`: "Thunder Kick"; Skill; Lightning; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + Knockback 1.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `skirmisher_blindside`, `skirmisher_hitandrun`, `skirmisher_runningriot`.

### swordmaster - infernal, plated and runner stages: a pinning thrust, a guard stance, a winter cut, and a spirit blade

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `swordmaster_pinning_thrust` | seed | C15 | Skirmisher and Hopper brains (fox, rabbit, wildgoat, frog) Rooted in the pincer | Everyday tool |
| 2 | `duelist_guardstance` | seed | C16 | Squishy and Stalker hunters strike the warded swordmaster first | Staple owned by Swordmaster |
| 3 | `swordmaster_winter_cut` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) adjacent, Slowed | Ice blade |
| 4 | `swordmaster_spirit_blade` | new | C8 | Plated foes at two tiles: soldier, templar, captain, mechaarmor, anchorhulk; ward_engine | Slot 4: Arcane wave through plate |

- New `swordmaster_winter_cut`: "Winter Cut"; Skill; Ice; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `slowed`.
- New `swordmaster_spirit_blade`: "Spirit Blade"; Skill; Arcane; PickActor, SingleActor, EnemyOnly, MaxRange 2; BaseDamage 12.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`, `duelist_decisivecut`, `duelist_probingthrust`.

### tank - backline-hunter, big-blow and plated stages: the taunt, a last stand, an overrun, and a crushing blow

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `taunt` | seed | C16 | Squishy, Weakest and Caster hunters (ganger, lurker, phantom, scorpion) forced onto the tank | Everyday tool: staple owned by Tank |
| 2 | `last_stand` | seed | C2 | Big single blows (cyclops, oni, minotaur04) on the taunting tank: heals and Wards | Taunt's partner |
| 3 | `juggernaut_overrun` | seed | C12 | A kiter or sentinel bulldozed three tiles into a wall, hazard or pincer | Staple owned by Tank |
| 4 | `tank_crushing_blow` | new | C11 | soldier, ceramicknight, templar, crystalbrute, ironbarkgolem: knocks two plate pips off | Slot 4: plate-break |

- New `tank_crushing_blow`: "Crushing Blow"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + SunderPips 2.

Retired from this hero: `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `juggernaut_war_stomp`, `juggernaut_unstoppable_momentum`, `shove`.

### technician - Tech, harpy, infernal and plated stages: the EMP, a shock wave, a cryo spray, and a phase beam

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `technician_emp` | seed | C5 | Tech only: mechaarmor, purpleprototype, techgremlin, cyberzombie, ward_engine silenced and staggered | Everyday tool |
| 2 | `technician_cryo_spray` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) down a row, Slowed; clears fire tiles, mire, quicksand | Ice row |
| 3 | `technician_phase_beam` | new | C8 | A column of plated foes: soldier, templar, mechaarmor, heavytrooper04, holdwright | Arcane through plate |
| 4 | `shock_wave` | seed | C5 | harpies, minotaurs, heavy troopers, Aquatic and Wet foes (x1.5) in a column | Slot 4: staple owned by Technician |

- New `technician_cryo_spray`: "Cryo Spray"; Spell; Ice; PickDirection, Row, EnemyOnly; BaseDamage 8 + ApplyBuff `slowed`.
- New `technician_phase_beam`: "Phase Beam"; Spell; Arcane; PickActor, Column, EnemyOnly; BaseDamage 10 (as `shock_wave`'s shape).

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `fieldeng_mine`, `fieldeng_patch`, `fieldeng_overdrive`.

### thief - templar, hazard and big-HP stages: steals the bar, swipes a boon, slips away, and throws a venom dart

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `steal` | seed | S2 | none in particular (takes bar from foes around the thief) | Everyday tool: the one S-code |
| 2 | `thief_swipeboon` | seed | C11 | templar, captain, cultist03: takes Empowered, Ward, Protection, Blurred or Regen off one adjacent foe | Melee dispel |
| 3 | `thief_slip_away` | new | C13 | Mire, quicksand, slime trail and death marks: the thief steps three tiles to a free tile | Hazard ground |
| 4 | `thief_venom_dart` | new | C9 | Big-HP foes at range: cyclops, oni, mountaintroll, minotaur, yeti, greatsandmaw | Slot 4: not on constructs, golems, cyber zombies |

- New `thief_slip_away`: "Slip Away"; Skill; none; PickTile, SingleTile, EmptyOnly, MaxRange 3; IsTeleport.
- New `thief_venom_dart`: "Venom Dart"; Skill; Physical; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 6 + ApplyBuff `poisoned`.

Retired from this hero: `prone`, `cleave`, `war_cry`, `mug`, `teleport`, `quicken`, `poison`, `thief_snatch`, `duelist_riposte_thrust`, `duelist_exploit_opening`, `duelist_cut_the_casting_hand`.

### tinkerer - kiter, caster, infernal and plant stages: a magnet, the silencing mine, a freeze ray, and a flame jet

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `tinkerer_magnetize` | seed | C12 | Kiters pulled together into a pincer: hag, chronomancer, harpy02/03, infernalist02, cultist02 | Everyday tool |
| 2 | `fieldeng_mine` | seed | C10 | Casters and charges in a 3x3: hag, lich, hierarch, cultists, infernalist02/03 | Staple owned by Tinkerer |
| 3 | `tinkerer_freeze_ray` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) at any range, Frozen | Ice reach |
| 4 | `tinkerer_flame_jet` | new | C3 | wraithknight01-03, icemauler, yeti, hoarfrostpede, plants (Fire x1.5) down a row; burns slime trails and miasma | Slot 4: Fire row |

- New `tinkerer_freeze_ray`: "Freeze Ray"; Spell; Ice; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 8 + ApplyBuff `frozen`.
- New `tinkerer_flame_jet`: "Flame Jet"; Spell; Fire; PickDirection, Row, EnemyOnly; BaseDamage 10 + ApplyBuff `burning`.

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `fieldeng_patch`, `fieldeng_overdrive`.

### vampire - brute, cultist and hazard stages: a draining bite, a dread aura, the soul feast, and a mist form

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `attrition_bloodletting` | seed | C9 | Big-HP foes: cyclops, oni, minotaur, werewolf00, greymane; heals the vampire | Everyday tool: staple owned by Vampire |
| 2 | `attrition_dreadaura` | seed | C7 | cultist01-03 (Dark x1.5) around the vampire, Slowed | Dark area |
| 3 | `attrition_soulfeast` | seed | S1 | none in particular (Dark hit that heals as much) | The one S-code |
| 4 | `vampire_mist_form` | new | C13 | Mire, quicksand, cracking floor and charges aimed at the vampire: it reforms two tiles away | Slot 4: escape |

- New `vampire_mist_form`: "Mist Form"; Skill; none; PickTile, SingleTile, EmptyOnly, MaxRange 2; IsTeleport.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `teleport`, `quicken`.

### warchief - tempo, plant and ice-foe stages: bolsters a hitter, marks a foe, throws a firebrand, and the war cry

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `bolster` | seed | S3 | none in particular (one ally Empowered) | Everyday tool: the one S-code |
| 2 | `warlord_marked_for_warband` | seed | C15 | Skirmisher and Hopper brains and Haste supporters Slowed at range | Staple owned by Warchief |
| 3 | `warchief_firebrand` | new | C3 | wraithknight01-03, icemauler, yeti, hoarfrostpede, plants (Fire x1.5) at three tiles; burns slime and miasma | Fire throw |
| 4 | `war_cry` | seed | C16 | Backline hunters met by an Empowered party that ends them first | Slot 4: staple owned by Warchief (new carrier) |

- New `warchief_firebrand`: "Firebrand"; Skill; Fire; PickActor, SingleActor, EnemyOnly, MaxRange 3; BaseDamage 10 + ApplyBuff `burning`.

Retired from this hero: `taunt`, `shield_bash`, `cleave`, `silence`, `sleep`, `antidote`, `warlord_rally_point`, `warlord_battle_cry`.

### whiteninja - poison, infernal and plated-caster stages: the cleanse, moonlit mending, a snow veil, and a moon slash

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `rejuvenate` | seed | C1 | Poison, blind, silence, slow on one ally (frog, toad00, naga00, ganger, phantom, slime) | Everyday tool: staple owned by White Ninja |
| 2 | `whiteninja_moonlit` | seed | S1 | none in particular (self heal) | The one S-code |
| 3 | `whiteninja_snow_veil` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) around the ninja, Slowed; puts out fire tiles | Ice ring |
| 4 | `whiteninja_moon_slash` | new | C8 | Plated casters adjacent: templar, shardcaller, chainwarden, voidsentinel; Silenced | Slot 4: Arcane through plate |

- New `whiteninja_snow_veil`: "Snow Veil"; Skill; Ice; Auto, Cross radius 1 around the caster, EnemyOnly; BaseDamage 6 + ApplyBuff `slowed`.
- New `whiteninja_moon_slash`: "Moon Slash"; Skill; Arcane; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `silenced`.

Retired from this hero: `heal`, `mass_heal`, `antidote`, `regen`, `silence`, `quicken`, `sleep`, `teleport`, `skirmishmenders_guardiansrush`, `skirmishmenders_flowingcurrent`, `skirmishmenders_coveringwithdrawal`, `meditate`.

### whitewitch - big-blow, plated and infernal stages: a pre-emptive ward, pale fire, a blizzard, and the party barrier

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `aegiswardens_preemptiveward` | seed | C2 | Big single blows (cyclops, oni, minotaur04) on one ally: Warded and healed | Everyday tool: staple owned by White Witch |
| 2 | `whitewitch_pale_fire` | new | C8 | Plated foes at any range: soldier, templar, captain, mechaarmor, crystalbrute; ward_engine | Arcane reach |
| 3 | `whitewitch_blizzard` | new | C4 | infernalist01-04, hellspawn01-04 (Ice x1.5) in a wide diamond, Slowed; clears fire tiles, mire, quicksand | Ice area |
| 4 | `warden_barrier` | seed | C2 | Charges and big blows aimed anywhere: every ally Warded | Slot 4: party ward |

- New `whitewitch_pale_fire`: "Pale Fire"; Spell; Arcane; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12.
- New `whitewitch_blizzard`: "Blizzard"; Spell; Ice; PickTile, Diamond radius 2, EnemyOnly; BaseDamage 6 + ApplyBuff `slowed`.

Retired from this hero: `heal`, `mass_heal`, `antidote`, `regen`, `rejuvenate`, `silence`, `quicken`, `sleep`, `charge_fireball`, `hexmenders_thornedhex`, `hexmenders_harmintohope`, `hexmenders_mirrorcurse`.

## 5.7 Batch 7

GG-T3511. Same conventions as 5.1: 40 rows, 26 seed actives kept, 14 new, none re-homed. Batch-local
calls: the Tactician drops `echo_encore` (it repeats an ally's action and answers no threat; the
Tactician's four seeds plus a Blind need the slot) and it is retired from heroes; `herald_lifegift`
is coded C1 because the apply ticket adds `RemovesDebuffs` (an existing field, as 5.5 did for
`skirmishmenders_coveringwithdrawal`), so the Herald keeps both seeds under rule 2 (`regen` is its
one S-code). Hex Warden and Warden keep their four seeds unchanged. Names in quotes are Prose name
ideas only; GG-T3518 authors names, descriptions and card text in Prose and sets numbers in a test
room.

**What this batch adds to the thin themes.** As asked after 5.6, it leans on C17, C6 and C7 and adds
no new C10, C11, C12 or C15 active (the C15 and C10 rows here are all seeds). C17 Blind gets seven
hero owners (Wild Child, Yellow Ninja, Hex Stalker, Monster Tamer, Druid Brawler, Herald,
Tactician): crit-supporter and berserker stages now have the widest choice of any element-free
theme. C6 Holy gets three (Hex Stalker, Druid Brawler, Herald) for the 20 Holy-weak Undead. C7 Dark
gets three (Hex Sniper, Hex Warden, Monster Tamer) for cultists. C5 Lightning gets two (Wild Child,
Yellow Ninja).

**Gaps.** Gap 9 (burrowing), the hero half: `hexstalker_flare_shot`'s `RevealTiles` already forces
a burrowed foe up early (`BattleRunner.Burrow`), so the Hex Stalker is the prepared answer to the
burrowing scorpion and the card says so; GG-T3534 can close on that or keep the rule half. No new gap
found.

**Engine checks for GG-T3518.** `RemovesDebuffs` added to `herald_lifegift` (a heal Skill with a
LifeCost) is a new pairing to confirm. `blinded` from a Holy Spell (`herald_dazzle`) and from a
damage-free PickTile Skill (`tactician_smoke_signal`) are new pairings. `ward` on Self from a Skill
(`druidbrawler_barkskin`) extends the `last_stand` pairing. No new engine effect.

**Owner counts after batches 1-7, the finished roster** (hero owners, from the rule-check script:
70 heroes, 280 rows, every id unique): C1 14, C2 14, C3 10, C4 11, C5 11, C6 12, C7 12, C8 11, C9 12,
C10 18, C11 17, C12 17, C13 13, C14 14, C15 23, C16 14, C17 16; S1 11, S2 6, S3 10. Every C-code has
at least ten owners and every element (C3-C8) at least ten (rule 4). C15 rose by six through seeds
only (`sprint`, `pinning_shot`, `trapper_pitfall_volley`, `tame`, `druidbrawler_rootbreaker`,
`slow`/`tactician_countermarch`).

### wildchild - flier, hunter-backline and Wet stages: a bramble snare from range, the den mother's ward, a blinding pollen cloud, and a storm call

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `wildchild_bramblesnare` | seed | C14 | Fliers and kiters rooted at range: bat, vulture, harpy01-03, hag, chronomancer | Everyday tool |
| 2 | `primalpack_denmother` | seed | C2 | Big single blows (cyclops, oni, minotaur04) on a hunted ally: healed and Warded | Staple owned by Wild Child |
| 3 | `wildchild_pollen_cloud` | new | C17 | Crit supporters and Berserker brains (cyclops, oni, werewolf00, greymane) in a 3x3 at three tiles, Blinded | Blind area |
| 4 | `wildchild_stormcall` | new | C5 | harpies, minotaurs, heavy troopers, Aquatic and Wet foes (x1.5) at any range | Slot 4: Lightning reach |

- New `wildchild_pollen_cloud`: "Pollen Cloud"; Skill; Physical; PickTile, Square radius 1, MaxRange 3, EnemyOnly; BaseDamage 4 + ApplyBuff `blinded`.
- New `wildchild_stormcall`: "Storm Call"; Spell; Lightning; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12.

Retired from this hero: `quicken`, `slow`, `war_cry`, `silence`, `regen`, `rejuvenate`, `frost`, `antidote`, `wildchild_howl`, `primalpack_challenge`, `primalpack_rally`.

### yellowninja - hazard, crit and Wet stages: the sprint, a teleport over hazard ground, a flash bomb, and a thunder fang

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `sprint` | seed | C15 | Skirmisher and Hopper brains outpaced: the ninja acts sooner | Everyday tool |
| 2 | `teleport` | seed | C13 | Mire, quicksand, slime trail, cracking floor and death marks: steps to any free tile | Staple owned by Yellow Ninja |
| 3 | `yellowninja_flash_bomb` | new | C17 | Crit supporters and Berserker brains in a cross at three tiles, Blinded | Blind throw |
| 4 | `yellowninja_thunder_fang` | new | C5 | harpies, minotaurs, heavy troopers, Aquatic and Wet foes (x1.5) adjacent, two hits | Slot 4: Lightning blade |

- New `yellowninja_flash_bomb`: "Flash Bomb"; Skill; Physical; PickTile, Cross radius 1, MaxRange 3, EnemyOnly; BaseDamage 4 + ApplyBuff `blinded`.
- New `yellowninja_thunder_fang`: "Thunder Fang"; Skill; Lightning; PickActor, SingleActor, EnemyOnly, AdjacentOnly; Hits 2, BaseDamage 6.

Retired from this hero: `cleave`, `war_cry`, `mug`, `steal`, `quicken`, `ninja_fang`, `shadowstep_fade_step`, `shadowstep_smoke_veil`, `shadowstep_vanishing_cut`.

### hexsniper - flier, charger and cultist stages: the quick shot, a pinning shot, a hex round, and the execution shot

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `ranged_quickshot` | seed | C14 | Fliers and kiters at any range: bat, flyingmonkey, vulture, harpy01-03, hag, lich | Everyday tool: staple owned by Hex Sniper |
| 2 | `pinning_shot` | seed | C15 | A charging foe's turn pushed back from range: captain, templar, hag, infernalist02/03 | Staple owned by Hex Sniper |
| 3 | `hexsniper_hex_round` | new | C7 | cultist01-03 (Dark x1.5) at any range | Dark reach |
| 4 | `marksman_execution_shot` | seed | S3 | none in particular (one huge shot) | Slot 4: the one S-code |

- New `hexsniper_hex_round`: "Hex Round"; Skill; Dark; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12.

Retired from this hero: `ranged_calledshot`, `ranged_suppressingfire`, `hex_shot`, `skirmisher_retreat_shot`.

### hexwarden - kiter, cultist and caster stages: the grappling hook, a hex shot, a pitfall volley, and a snare net

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `grappling_hook` | seed | C14 | Kiters and fliers dragged three tiles into a pincer: hag, chronomancer, harpy02/03, lich | Everyday tool: staple owned by Hex Warden |
| 2 | `hex_shot` | seed | C7 | cultist01-03 (Dark x1.5), Slowed | Staple owned by Hex Warden |
| 3 | `trapper_pitfall_volley` | seed | C15 | Hopper and Skirmisher packs (frog, rabbit, wildgoat, fox) Slowed in a 3x3 | Area slow |
| 4 | `trapper_snare_net` | seed | C10 | Casters in a cross: hag, cultists, shardcaller, stormcaller (fair chance of Silenced) | Slot 4: silence net |

Retired from this hero: `ranged_quickshot`, `ranged_calledshot`, `ranged_suppressingfire`, `pinning_shot`.

### hexstalker - flier, berserker, burrower and undead stages: a retreat shot, suppressing fire, the flare, and a dawn arrow

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `skirmisher_retreat_shot` | seed | C14 | Fliers and kiters shot while the stalker steps back from a hunter | Everyday tool: staple owned by Hex Stalker |
| 2 | `ranged_suppressingfire` | seed | C17 | Crit supporters and Berserker brains down a column (fair chance of Blinded) | Staple owned by Hex Stalker |
| 3 | `hexstalker_flare_shot` | seed | C14 | Burrowed scorpion forced up early; hidden marks of Ambusher and death-mark foes shown for good | Closes gap 9's hero half |
| 4 | `hexstalker_dawn_arrow` | new | C6 | The 20 Undead (Holy x1.5; lich x1.75), voidsentinel at any range | Slot 4: Holy reach |

- New `hexstalker_dawn_arrow`: "Dawn Arrow"; Skill; Holy; PickActor, SingleActor, EnemyOnly, any foe in sight; BaseDamage 12.

Retired from this hero: `ranged_quickshot`, `ranged_calledshot`, `hex_shot`, `pinning_shot`.

### monstertamer - berserker, big-HP and cultist stages: the howl, a venom fang, a shadow hound, and the tame

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `wildchild_howl` | seed | C17 | Crit supporters and Berserker brains around the tamer, Blinded | Everyday tool: staple owned by Monster Tamer |
| 2 | `monstertamer_venom_fang` | new | C9 | Big-HP foes adjacent: cyclops, oni, mountaintroll, minotaur, yeti, greymane | Not on constructs, golems, cyber zombies |
| 3 | `monstertamer_shadow_hound` | new | C7 | cultist01-03 (Dark x1.5) at three tiles | Dark reach |
| 4 | `tame` | seed | C15 | A brute or beast turned to the party's side for a few turns | Slot 4: the tamer's signature |

- New `monstertamer_venom_fang`: "Venom Fang"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 8 + ApplyBuff `poisoned`.
- New `monstertamer_shadow_hound`: "Shadow Hound"; Skill; Dark; PickActor, SingleActor, EnemyOnly, MaxRange 3; BaseDamage 12.

Retired from this hero: `primalpack_challenge`, `regen`, `quicken`, `antidote`.

### druidbrawler - runner, berserker, big-blow and undead stages: the rootbreaker, a spore slam, bark skin, and a sun fist

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `druidbrawler_rootbreaker` | seed | C15 | Skirmisher and Hopper brains Rooted; pays off on a Slowed or Rooted foe | Everyday tool |
| 2 | `druidbrawler_spore_slam` | new | C17 | A crit supporter or Berserker (cyclops, oni, werewolf00, minotaur04) adjacent, Blinded | Blind blow |
| 3 | `druidbrawler_barkskin` | new | C2 | Big single blows and charges aimed at the brawler: Warded | Self ward |
| 4 | `druidbrawler_sun_fist` | new | C6 | The 20 Undead (Holy x1.5; lich x1.75), voidsentinel adjacent | Slot 4: Holy fist |

- New `druidbrawler_spore_slam`: "Spore Slam"; Skill; Physical; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 10 + ApplyBuff `blinded`.
- New `druidbrawler_barkskin`: "Barkskin"; Skill; none; Self, Auto; ApplyBuff `ward`.
- New `druidbrawler_sun_fist`: "Sun Fist"; Skill; Holy; PickActor, SingleActor, EnemyOnly, AdjacentOnly; BaseDamage 14.

Retired from this hero: `cleave`, `primalpack_challenge`, `tempoweave_stumble`, `wildchild_howl`.

### herald - poison, crit and undead stages: the regen, the life gift, a dazzling proclamation, and the clarion

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `regen` | seed | S1 | none in particular (heal over time) | Everyday tool: staple owned by Herald, the one S-code |
| 2 | `herald_lifegift` | seed | C1 | Poison, blind, silence on one ally (frog, toad00, naga00, ganger, phantom): healed and cleansed | Apply ticket adds `RemovesDebuffs` |
| 3 | `herald_dazzle` | new | C17 | Crit supporters and Berserker brains in a cross at three tiles, Blinded | Holy blind |
| 4 | `herald_clarion` | new | C6 | Undead swarms (undead, ghost, skelepede, wraithknight; Holy x1.5) in a wide diamond around the herald | Slot 4: Holy area |

- New `herald_dazzle`: "Dazzle"; Spell; Holy; PickTile, Cross radius 1, MaxRange 3, EnemyOnly; BaseDamage 4 + ApplyBuff `blinded`.
- New `herald_clarion`: "Clarion"; Spell; Holy; Auto, Diamond radius 2 around the caster, EnemyOnly; BaseDamage 8.

Retired from this hero: `heal`, `mass_heal`, `antidote`, `rejuvenate`, `silence`, `quicken`, `sleep`, `skirmishmenders_guardiansrush`, `skirmishmenders_flowingcurrent`, `skirmishmenders_coveringwithdrawal`.

### tactician - ailment, tempo and crit stages: the swap, the slow, a smoke signal, and the countermarch

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `tempoweave_swap` | seed | C1 | An ailing ally swapped clear and cleansed (poison, blind, root, slow) | Everyday tool: staple owned by Tactician |
| 2 | `slow` | seed | C15 | Haste supporters and Skirmisher brains Slowed down a row | Staple owned by Tactician |
| 3 | `tactician_smoke_signal` | new | C17 | Crit supporters and Berserker brains in a 3x3 at three tiles, Blinded (no damage) | Covers an advance |
| 4 | `tactician_countermarch` | seed | C15 | A charging foe's turn swapped behind an ally's: captain, hag, lich, demonlord | Slot 4: turn swap |

- New `tactician_smoke_signal`: "Smoke Signal"; Skill; none; PickTile, Square radius 1, MaxRange 3, EnemyOnly; ApplyBuff `blinded`.

Retired from this hero: `quicken`, `war_cry`, `silence`, `regen`, `rejuvenate`, `antidote`, `disrupt`, `echo_encore`, `tempoweave_shortcut`, `tempoweave_stumble`.

### warden - backline-hunter, ailment, pull and big-blow stages: stand guard, the reveille, an anchor stance, and the lantern

| Slot | Active | New? | Code | Answers | Note |
|---|---|---|---|---|---|
| 1 | `warden_stand_guard` | seed | C16 | Squishy, Weakest and Stalker hunters meet a guarded ally | Everyday tool |
| 2 | `warden_reveille` | seed | C1 | Sleep, slow, poison, blind on one ally: cleansed and hastened (capling, slime, frog, ganger) | Wake-up call |
| 3 | `warden_anchorstance` | seed | C13 | anchorhulk anchor pull, tidestrider tide, knockbacks: the warden is not moved | Holds the tile |
| 4 | `warden_lantern` | seed | C2 | Charges and ailments on everyone near: allies in a wide diamond Warded and cleansed | Slot 4: party ward |

Retired from this hero: `taunt`, `shield_bash`, `shove`, `antidote`, `aegisguard_hands_of_mercy`.

## 6. Totals

GG-T3550 (GG-T3511). Numbers from `python tools/ability_roster_check.py` (exits 0): 70 heroes,
280 rows, 280 unique ids: 152 seed, 127 new, 1 re-homed (`sundering_blow`).

### 6.1 New and re-homed actives per batch

These are the ids the apply tickets author in `abilities.json` (Prose names and text, numbers set in
a test room). Code in brackets.

- **5.1, GG-T3512 (17 new + 1 re-homed):** `alchemist_firebomb` C3, `assassain_venom_edge` C9,
  `barbarian_hurl_axe` C14, `basher_home_run` C12, `sundering_blow` C11 (re-homed), `basher_ground_pound`
  C10, `blackninja_shuriken` C14, `blackninja_shadow_stitch` C10, `blackwitch_unravel` C8,
  `bluelion_pounce` C13, `bluelion_thunder_roar` C5, `blueninja_water_shuriken` C14,
  `blueninja_flash_freeze` C4, `blueninja_thunderclap` C5, `bruiser_haymaker` S3, `bruiser_bearhug`
  C15, `chromaninja_crimson_flash` C3, `chromaninja_radiant_star` C6.
- **5.2, GG-T3513 (18):** `cleric_turn_undead` C6, `courier_slingshot` C14, `courier_care_package` C1,
  `darktemplar_umbral_blade` C7, `darktemplar_unmake` C11, `defender_aegis_flare` C6,
  `defender_intercept` C16, `dervish_flame_dance` C3, `dervish_sandstorm` C17, `doctor_toxin` C9,
  `doctor_resuscitate` S1, `drifter_thundersnow` C5, `duelist_open_guard` C11, `duelist_disarm` C10,
  `engineer_shield_projector` C2, `engineer_foam_sprayer` C13, `fencer_bind_blade` C11,
  `fencer_needle_point` C8.
- **5.3, GG-T3514 (19):** `fighter_stagger_blow` C10, `fighter_pommel_crack` C11, `fighter_sand_toss`
  C17, `greenninja_venom_needle` C14, `greenninja_antivenom` C1, `harbinger_eclipse` C17,
  `jadeknight_tether` C16, `jadeknight_jade_cleaver` C11, `knight_javelin` C14, `lancer_skewer` C11,
  `lancer_storm_lance` C5, `machinist_tesla_coil` C5, `martialartist_sweep_kick` C12,
  `martialartist_eye_jab` C17, `martialartist_ki_strike` C8, `monk_radiant_palm` C6,
  `monk_quieting_palm` C10, `myrmidon_phalanx_strike` C10, `myrmidon_spear_cast` C14.
- **5.4, GG-T3515 (22):** `nighthunter_hamstring` C15, `nighthunter_shadow_shot` C7,
  `odachi_bleeding_cut` C9, `odachi_moonless_draw` C7, `operative_cryo_mine` C4, `paladin_holy_smite`
  C6, `paladin_steadfast_oath` C2, `pandagirl_snowball` C4, `pandagirl_tea_ceremony` C1,
  `pandagirl_avalanche` C4, `prizefighter_call_out` C16, `prizefighter_cover_up` C2, `pugilist_hook`
  C11, `pugilist_counter` C10, `pugilist_uppercut` C12, `raider_bola` C15, `raider_torch` C3,
  `raider_strip` C11, `redmage_dispel` C11, `redninja_cinder_star` C14, `redninja_ember_vault` C13,
  `redninja_flash_powder` C10.
- **5.5, GG-T3516 (20):** `ripper_gut` C9, `ripper_hobble` C15, `ritualist_soul_siphon` S2,
  `ritualist_binding_circle` C10, `ronin_iaido` C10, `ronin_drifting_step` C13, `ronin_unbroken_stance`
  C2, `sage_hallowed_word` C6, `sellsword_bodyguard` C16, `sellsword_dirty_blade` C9,
  `sellsword_crossbow_bolt` C10, `shieldmaiden_hymn` C2, `shieldmaiden_dawn_spear` C6,
  `sister_sanctuary` C2, `sister_holy_light` C6, `slasher_open_vein` C9, `slasher_brow_cut` C17,
  `speedster_static_dash` C5, `streetfighter_shakedown` S2, `streetfighter_low_blow` C10.
- **5.6, GG-T3517 (17):** `striker_arc_strike` C8, `striker_thunder_kick` C5, `swordmaster_winter_cut`
  C4, `swordmaster_spirit_blade` C8, `tank_crushing_blow` C11, `technician_cryo_spray` C4,
  `technician_phase_beam` C8, `thief_slip_away` C13, `thief_venom_dart` C9, `tinkerer_freeze_ray` C4,
  `tinkerer_flame_jet` C3, `vampire_mist_form` C13, `warchief_firebrand` C3, `whiteninja_snow_veil`
  C4, `whiteninja_moon_slash` C8, `whitewitch_pale_fire` C8, `whitewitch_blizzard` C4.
- **5.7, GG-T3518 (14):** `wildchild_pollen_cloud` C17, `wildchild_stormcall` C5,
  `yellowninja_flash_bomb` C17, `yellowninja_thunder_fang` C5, `hexsniper_hex_round` C7,
  `hexstalker_dawn_arrow` C6, `monstertamer_venom_fang` C9, `monstertamer_shadow_hound` C7,
  `druidbrawler_spore_slam` C17, `druidbrawler_barkskin` C2, `druidbrawler_sun_fist` C6,
  `herald_dazzle` C17, `herald_clarion` C6, `tactician_smoke_signal` C17.

### 6.2 Actives retired from heroes

31 actives that sit on a hero today and are in no hero's four. They stay in `abilities.json`;
enemies keep any they use. Section 3's 22: `cross_hit`, `shadowstep_fade_step`,
`shadowstep_vanishing_cut`, `charge_fireball`, `berserker_lastmanswinging`,
`skirmishmenders_guardiansrush`, `aegisguard_sacred_challenge`, `aegiswardens_sanctuaryrite`,
`ranged_calledshot`, `skirmishmenders_flowingcurrent`, `tempoweave_shortcut`, `brawler_second_wind`,
`duelist_riposte_thrust`, `fieldcaster_resupplydrone`, `hexmenders_mirrorcurse`,
`hexmenders_thornedhex`, `juggernaut_unstoppable_momentum`, `opportunist_chain_the_opening`,
`primalpack_rally`, `spellblade_followthrough`, `spellblade_quickstrike`, `warlord_rally_point`.
Dropped by the batches (9): `barbarian_reckless`, `guard_stance`, `engineer_overclock` (5.1-5.2,
per-hero uniques), `combobrawler_openingjab`, `raider_plunder` (5.4), `sister_benediction`,
`aetherist_aetherpour` (5.5), `thief_snatch` (5.6), `echo_encore` (5.7).

### 6.3 Final owner counts

Hero owners per code: C1 14, C2 14, C3 10, C4 11, C5 11, C6 12, C7 12, C8 11, C9 12, C10 18,
C11 17, C12 17, C13 13, C14 14, C15 23, C16 14, C17 16; S1 11, S2 6, S3 10. Rules 1-4 hold for every
hero; every C-code has at least ten owners and every element (C3-C8) at least ten. All 17 threat-map
codes are owned by at least three heroes. Section 3's thin elements (C3-C6, C8: 1-3 owners) ended at
10-12 each; the crowded end is C15 (23, six of them seeds) and C10 (18).

### 6.4 Threat coverage by family

The checker names 86 enemy families in section 2's Answers column; 59 are named by three or more
heroes' Answers cells. The other 27 are judged below (GG-T3560) against their `classes.json` traits
(tags, `Resistances`, `Plates`, `Brain`, `Targeting`, `Support`, charge and death rules) and the
tag-level cells (Plated, Tech, Aquatic, Undead, Caster, Berserker, crit supporters, Haste supporters,
held charges, mire/quicksand/cracking floor, Sentinels, kiters, backline hunters) that answer them
without naming them. Verdict: every family but `nagaegg` and `mockingecho` is answered by three or
more heroes; those two stay the known gap 8 (GG-T3533) and no new ticket is filed. Burrowing is
GG-T3534.

| Family (named by) | Traits that matter | Verdict: who answers it |
|---|---|---|
| `arkgravenaga` (0) | Aquatic boss, Lightning 1.5, poison on hit and Coil Venom, 5 segments (swamp-05) | Answered: Aquatic C5 rows (`bolt`, `speedster_static_dash`, `striker_thunder_kick`, `shock_wave`, `wildchild_stormcall`, `yellowninja_thunder_fang`); poison C1 (`antidote`, `greenninja_antivenom`, `pandagirl_tea_ceremony`, `aegiswardens_cleansingvigil`) |
| `corpse` (0) | Remains obstacle, immune to every status, weak Rot Miasma poison (range 1) | Answered: an obstacle, not a threat; any pincer clears it, C1 poison cleansers above take the miasma off |
| `ashfelltyrant` (0) | Huge Commander boss, Hellbrand burning, `charge_fireball`, `infernal_hide` (morrowsshadow-03) | Answered: held-charge C10 at range (`disrupt`, `sellsword_crossbow_bolt`, `ritualist_binding_circle`, `fieldeng_mine`); C1 party cleanse (`aegiswardens_cleansingvigil`); C9 big-HP bosses (`assassain_venom_edge`, `attrition_bloodletting`); C2 wards for the blow |
| `holdmarksman` (0) | Front plate 3, Kiter range 3, Squishy hunter, barricade death mark (greenvalley-04/05/10) | Answered: Plated C8 at range (`harbinger_omen`, `whitewitch_pale_fire`); range-3 kiters C14/C12 (`ranged_quickshot`, `grappling_hook`, `undertow`); Squishy hunters C16 (`taunt`, `knight_oath`, `prizefighter_call_out`); death marks C13 (`teleport`, `thief_slip_away`, `ronin_drifting_step`) |
| `cathedralcolossus` (0) | Huge Guardian construct boss, plates front 5 and sides 3 (back open), poison-immune, Kiln Ward supporter (cathedral-03) | Answered: Plated C8 (Arcane goes around plates: `ninja_fang`, `fencer_needle_point`, `spellblade_overchannel`, `martialartist_ki_strike`); Guardian guard-break C11 (`brawler_guard_break`, `duelist_exploit_opening`); Ward dispel (`blackwitch_unravel`, `fencer_bind_blade`, `striker_arc_strike`, `darktemplar_unmake`); the open back is a pincer lesson |
| `spireburrower` (0) | Burrower brain, cracked-floor trail, `sapper_buried_charge`, front plate (cityruins-04/05) | Answered: cracking floor C13 (`lancer_polevault`, `redninja_ember_vault`, `vampire_mist_form`, `teleport`); Plated C8/C11 rows; burrowing itself is GG-T3534 |
| `pitlurker` (0) | Ambusher, Squishy hunter, crumbling death mark, front plate (cityruins-04/05) | Answered: Ambusher and death marks shown by `hexstalker_flare_shot`, crossed by C13 (`teleport`, `thief_slip_away`, `ronin_drifting_step`); Squishy hunters C16 (`taunt`, `pandagirl_slam`, `sellsword_bodyguard`); Plated rows |
| `reaper` (0) | Weakest hunter, Death Mark crit supporter, lifesteal (cityruins-01..03, morrowsshadow-03..07) | Answered: crit supporters C17 (20 heroes: `shadowstep_smoke_veil`, `fighter_sand_toss`, `herald_dazzle`, `tactician_smoke_signal`, ...); Weakest hunters C16 (`taunt`, `primalpack_challenge`, `jadeknight_tether`) |
| `spireshover` (0) | Berserker brain, `charge_floor_shove`, front plate (cityruins-04/05) | Answered: Berserker brains C17 and Sleep C15 (`berserker_skullrattle`, `slasher_brow_cut`, `sleep`, `combobrawler_knockoutcombo`); held charges C10 (`fighter_stagger_blow`, `pugilist_counter`, `ronin_iaido`); shoves resisted by `warden_anchorstance`, `ronin_unbroken_stance` |
| `sandmaw` (1) | Sandblast blind, quicksand trail, Burrower, berserk (desert, morrowsshadow, swamp-10) | Answered: blind C1 (`antidote`, `doctor_triage`, `rejuvenate`, `herald_lifegift`); quicksand C13/C4 (`engineer_foam_sprayer`, `lancer_polevault`, `teleport`, `frost`, `technician_cryo_spray`); burrowing GG-T3534 |
| `marshshambler` (1) | Bog Grip slow, mire trail, Sluggish (swamp, desert, lanternroad-09) | Answered: slow C1 (`rejuvenate`, `monk_redirectflow`, `warden_reveille`, `tempoweave_swap`); mire C13/C4 (`engineer_foam_sprayer`, `bluelion_pounce`, `skirmisher_runningriot`, `whitewitch_blizzard`) |
| `gravestone` (1) | Remains Sentinel, Grave Chill slow, status-immune | Answered: Sentinels C12 (`basher_home_run`, `shield_bash`, `juggernaut_overrun`); slow C1 rows above |
| `bonepile` (1) | Remains Sentinel, Rattle pushback, status-immune | Answered: Sentinels C12 (`basher_home_run`, `shield_bash`, `juggernaut_overrun`); `warden_anchorstance` holds against the push |
| `nagaegg` (1) | Egg Sentinel healing its boss, immune to every status; placed in no stage today | Gap 8, GG-T3533: pushed off by the Sentinel C12 rows and Lightning 1.5 via Aquatic C5, but nothing stops the heal itself |
| `collector` (1) | Prologue boss, front plate 4 Unyielding, `charge_rally`, Empowered Battle Cry (prologue-bridge-a/b) | Answered: only `sunder` takes the plate, by design; its side is open to any pincer and Arcane C8 goes around the plate; `charge_rally` is a named held charge (`basher_ground_pound`, `fighter_stagger_blow`, `ronin_iaido`, `myrmidon_phalanx_strike`); Empowered dispel (`raider_strip`, `thief_swipeboon`, `darktemplar_unmake`) |
| `gloommender` (1) | Caster, Medic brain, front plate (morrowsshadow-01..07) | Answered: Caster C10 (`deathguard_mana_siphon`, `silence`, `disrupt`, `ritualist_binding_circle`, `fieldeng_mine`, `trapper_snare_net`); Plated rows |
| `mockingecho` (1) | Kiter, Mimicry Haste, `charge_mockingecho_mock` turns a hero's last move back (cityruins-01/02) | Gap 8, GG-T3533: `quicken` and the Haste-supporter C15 rows race it and the C10 held-charge rows stop the mock, but nothing answers the copy itself |
| `mannequin` (1) | Puppet Strings Haste supporter, Sentinel (cityruins-01/02) | Answered: Haste supporters C15 (`stasis`, `slow`, `warlord_marked_for_warband`, `speedster_blitz`); Sentinels C12 |
| `techgremlin` (2) | Tech, Agile, Short Circuit silence or Tinker Boost haste, shock mines, Weakest (desert, cityruins, cave-05) | Answered: silence C1 (`fieldeng_patch`, `doctor_triage`, `courier_care_package`, `rejuvenate`); Haste C15 rows; Weakest C16 rows; mines crossed by `lancer_polevault`. Tech EMP is one hero (`technician_emp`) but the family does not hang on it |
| `purpleprototype` (1) | Tech, Hunter brain, Overclock crit supporter, berserk, Weakest (desert-03..08, cityruins-06/07) | Answered: crit supporters and Hunter brains C17 (20 heroes); Weakest hunters C16 (`taunt`, `primalpack_challenge`, `sellsword_bodyguard`); `technician_emp` |
| `chainwarden` (1) | Guardian, Squishy hunter, `charge_drag_anchor`, front plate (cave-04..07) | Answered: Plated C8/C11 rows and Guardian guard-break (`brawler_guard_break`); held charges C10 (`fighter_stagger_blow`, `pugilist_counter`, `sellsword_crossbow_bolt`); anchor pulls braced by `warden_anchorstance`, `ronin_unbroken_stance` |
| `hookthrower` (2) | Kiter range 3, `charge_hook_line` (true wound), front plate (cave-04..07) | Answered: range-3 kiters C14/C12 (`undertow`, `myrmidon_spear_cast`, `grappling_hook`, `ranged_quickshot`); true-wound charge C13/C10 (`prone`, `disrupt`, `sellsword_crossbow_bolt`); Plated rows |
| `holdwright` (1) | Guardian, `charge_raise_barricade`, front plate (greenvalley-04/05/10) | Answered: Plated C8/C11 rows (`technician_phase_beam` names it) and Guardian guard-break; held charges C10 (`fighter_stagger_blow`, `duelist_disarm`, `ronin_iaido`) |
| `bloatdrowner` (1) | Aquatic and Undead (Holy 1.5, Lightning 1.5), floodwater death mark that hurries the tide, front plate (swamp-05) | Answered: Undead C6 (`cleric_turn_undead`, `paladin_holy_smite`, `sage_hallowed_word`, `herald_clarion`, ...); Aquatic C5 rows; floodwater frozen by `blueninja_flash_freeze`, `pandagirl_avalanche` |
| `swampmistress` (1) | Medic, range 3, Weakest hunter, `charge_mend`, Fen Mending heals (swamp-03, swamp-10) | Answered: range-3 kiters C14/C12 (`undertow`, `grappling_hook`, `ranged_quickshot`); held charges at range C10 (`disrupt`, `sellsword_crossbow_bolt`); Weakest hunters C16 (`taunt`, `primalpack_challenge`) |
| `goblinthug` (2) | Squishy hunter, Cheap Shot crit supporter, caltrops (greenvalley, bloom) | Answered: Squishy hunters C16 (`taunt`, `knight_oath`, `pandagirl_slam`, `sellsword_bodyguard`); crit supporters C17 (20 heroes) |
| `heartwoodcolossus` (1) | PlantBased Heavy boss, Fire 1.5, roots on every hit, Verdant Sap Regen, poison-immune (bloom-10) | Answered: plants C3 (`raider_torch`, `tinkerer_flame_jet`, `warchief_firebrand`, `redninja_cinder_star`); root C1 (`shake_it_off`, `tempoweave_swap`); Regen dispel (`redmage_dispel`, `raider_strip`, `darktemplar_unmake`); Heavy made movable by `drifter_float` |

Only one shared thinness shows up: Tech EMP (`technician_emp`) is a single owner, but no Tech family
depends on it, so no ticket.

### 6.5 Engine checks for the apply tickets

No batch needs a new engine effect; every row is built from fields `abilities.json` already resolves.
What each apply ticket confirms in a test room (if one fails, the active is reshaped from existing
fields or filed then, part-of GG-T3499):

- **GG-T3512 / GG-T3513 (5.1-5.2):** `OnlyVsTag` on an `AllEnemies` shape (`cleric_turn_undead`);
  `SwapsPlaces` + `AllyOnly` + `MaxRange` 3 (`defender_intercept`); `Vaults` on a non-Lancer
  (`bluelion_pounce`); `CastStagger` from an ordinary Skill; `Revives` on a Spell
  (`doctor_resuscitate`).
- **GG-T3514 (5.3):** none beyond existing pairings.
- **GG-T3515 (5.4):** `SwipeBoon.Can` honours `MaxRange` for `redmage_dispel` (one condition; today it
  allows only adjacent targets); `Vaults` on `redninja_ember_vault`; `steadfast` from an ally-pick
  Spell; `poisoned` from a Physical Skill (`odachi_bleeding_cut`).
- **GG-T3516 (5.5):** add `RemovesDebuffs` to `skirmishmenders_coveringwithdrawal`; `steadfast` on
  Self (`ronin_unbroken_stance`) and on an Auto Cross of allies (`shieldmaiden_hymn`);
  `speedster_afterimage` decoy draws attacks (else recode C13); `streetfighter_shakedown` card reads
  apart from `steal`.
- **GG-T3517 (5.6):** `IsTeleport` on `thief_slip_away` and `vampire_mist_form`; PickDirection Row on
  `tinkerer_flame_jet` and `technician_cryo_spray`; add `war_cry` to the Warchief; `marked` from an
  Arcane melee Skill (`striker_arc_strike`); `frozen` from a ranged Spell (`tinkerer_freeze_ray`).
- **GG-T3518 (5.7):** `RemovesDebuffs` on `herald_lifegift` (heal Skill with LifeCost); `blinded`
  from a Holy Spell (`herald_dazzle`) and a damage-free PickTile Skill (`tactician_smoke_signal`);
  `ward` on Self from a Skill (`druidbrawler_barkskin`).

**New engine tickets: none filed.** The one candidate, ranged `StealsBoon`, is a single condition in
GG-T3515 and otherwise falls under GG-T3527 (boon strip). Grounding fliers is GG-T3526, wards vs
true-wound charges GG-T3528, egg healers and commanders GG-T3533, burrowing GG-T3534 (its hero half is
answered by `hexstalker_flare_shot`'s `RevealTiles`, noted on the ticket).

### 6.6 Skill board capacity (GG-T3580)

Every roster active needs an Ability node on the skill board that its hero's Start path reaches.
After batches 1-2 the board (radius 16: 546 Passive, 256 Ability, 15 Open) has no free slot left:
all 15 Open nodes lie on Placed heroes' Start paths. Abilities sit only on `(Q-R) mod 3 == 0`
points, so a Passive node can never be turned into a slot.

**Rule (decided under the owner's delegation; why: freeing what the roster retires costs nothing,
and a slot must never hand an ability to a hero that did not choose it).**

1. A slot is usable when it is **Open**, or an **Ability node whose ability no class lists after the
   roster** (every hero's final four plus its kept Passive/Reactive, enemy classes as they are
   today), and it lies on **no Placed hero's Start path** (a Start node is owned on joining, so
   repointing it would give that hero the new ability; Cut heroes' paths do not count).
2. A hero's own **retired Signature node** may be repointed to that hero's own new active, which
   becomes its Signature (the GG-T3579 precedent for `defender` and `engineer`).
3. An Ability node is **freed by the batch that retires its last current hero holder**; batches
   before that leave it alone. Open slots are free now.
4. Each batch takes the nearest usable slot first (route length through Passive nodes from the
   hero's Start path, appended to the path as GG-T3575/GG-T3579 did).
5. When a batch is short, the board grows: an outer ring of Open slots at `(Q-R) mod 3 == 0`, the
   other ring points Passive (stats copied from the inward neighbour), `Radius` raised by one,
   `validate.py` 0 errors and `sync.py` run. Each ring adds 36 slots.

`python tools/skillhex/capacity.py` applies this rule to the files as they are and prints the
per-batch table; `--batch N` lists the slot each of batch N's new actives would take, `--list`
lists every freeable node and the batch that frees it, `--strict` also keeps nodes another content
file names (tomes, items, quests). Re-run it before each apply ticket.

**Numbers (2026-12-19, after batch 2).** 28 Ability nodes hold an ability no hero lists after the
roster; 1 is kept for an enemy class and 17 sit on Placed Start paths, so 13 are usable.

| Batch | New actives to place | Usable slots by then | Short |
|---|---|---|---|
| 5.3 | 19 | 0 | 19 |
| 5.4 | 22 | 1 (raider's own Signature [2, 11]) | 21 |
| 5.5 | 20 | 5 | 15 |
| 5.6 | 17 | 3 | 14 |
| 5.7 | 14 | 4 | 10 |
| **Total** | **92** | **13** | **79** |

Freeable nodes: [2, 11] at batch 4 (raider only, `raider_plunder`); [-12, 3]
`opportunist_chain_the_opening`, [-6, 12] `brawler_second_wind`, [6, -3] `cross_hit`, [10, -5]
`aetherist_aetherpour` and [9, -6] (sister only, `sister_benediction`) at batch 5; [5, 11]
`warlord_rally_point`, [14, 2] `juggernaut_unstoppable_momentum` and [-15, 15] (thief only,
`thief_snatch`) at batch 6; [-9, -6] `primalpack_rally`, [-5, -2] `ranged_calledshot`, [-2, 4]
`skirmishmenders_flowingcurrent` and [11, -16] `echo_encore` at batch 7.

**Growth needed: 79 slots, so three rings (radius 19, 108 Open slots)**, or two rings (radius 18,
72) if the 17 retired nodes on Placed Start paths are freed by trimming those paths, which the
four-unique validator (GG-T3519) wants anyway since a hero owns every ability on its Start path.
The ring itself is a follow-up to GG-T3580; batch 3 (GG-T3514) waits for it.

**Grown (GG-T3581, 2026-12-19): three rings, radius 19 (1141 points: 762 Passive, 256 Ability, 123 Open).** Decided under the owner's delegation: two rings plus trimming was the first choice, but two rings alone leave batch 5.7 7 short, and of the 17 retired nodes on Placed Start paths most also sit on paths of heroes whose batch is not applied yet, so trimming frees too few now and needs path reroutes; it is split into its own task. `capacity.py` after the growth:

| Batch | New actives | Usable slots | Far routes (> 6 Passive steps) | Short |
|---|---|---|---|---|
| 5.3 | 19 | 108 | 8 | 0 |
| 5.4 | 22 | 90 | 5 | 0 |
| 5.5 | 20 | 73 | 7 | 0 |
| 5.6 | 17 | 56 | 5 | 0 |
| 5.7 | 14 | 43 | 4 | 0 |

Ring passives copy their inward neighbour's Stats (a corner whose inward neighbour is a slot copies the next Passive point inward). Hero Recipe spots stay on the radius-16 core (`validate.py` `HERO_RADIUS`), so no Signature distance warning moved; no placed ability changes `HomeStat` at the new radius.

**Start paths trimmed to the exactly-4 rule (GG-T3582, 2026-12-19, all 70 heroes applied).** `SkillHexProgress.Join` owns every Start node and learns every ability on it, so a retired ability on a Start path was still learned. 52 Ability nodes on Placed Start paths taught 157 hero/ability pairs the heroes no longer keep. Decided under the owner's delegation (why: the cheapest change that keeps every path connected and every kept ability where its holder expects it):

1. **No hero keeps the ability: the node becomes Open** (teaches nothing, keeps the path connected, frees a slot; Open nodes on a Start path were already allowed by `validate.py` and the game). 14 nodes: [14, -1] `aegisguard_sacred_challenge`, [9, -9] `aegiswardens_sanctuaryrite`, [4, 10] `berserker_lastmanswinging`, [-1, 8] `combobrawler_openingjab`, [-13, 14] `duelist_riposte_thrust`, [0, -3] `fieldcaster_resupplydrone`, [6, -15] `hexmenders_mirrorcurse`, [4, -11] `hexmenders_thornedhex`, [-12, 6] `shadowstep_fade_step`, [-11, 1] `shadowstep_vanishing_cut`, [0, 3] `skirmishmenders_guardiansrush`, [14, -16] `spellblade_followthrough`, [10, -11] `spellblade_quickstrike`, [-1, -7] `tempoweave_shortcut`. None is anyone's Start[0] or Signature, and no enemy class uses them (the abilities stay in abilities.json for tomes and tests).
2. **Another hero keeps the ability: the node stays, the extra heroes' paths drop it** and reconnect through the shortest bridge of Passive/Open nodes (or nodes the hero keeps) that avoids every other retired ability. 64 heroes rerouted, 116 nodes dropped; 30 needed no bridge (the node was a leaf or the path stayed connected), the rest added 65 Passive/Open nodes in all, at most 4 per hero, so every reroute counted as cheap and none was left in place. The shared hubs were `cleave` [-2, 7] (kept by basher only; 30 paths dropped it), `heal` [-1, -1] (cleric; 8), `taunt` [5, 2] (tank; 9) and `regen` [-1, 11] (herald; 5). blackninja lost its first Start entry ([-11, 7] `ninja_fang`, chromaninja's); `Start` is a set in the game (`SkillHexBoard.StartOf`), so order does not matter.

`validate.py` now warns, per Placed hero, about any ability its Start path teaches that its class's `Abilities` does not list; after the trim it lists none. `capacity.py` after the trim: 63 Open slots (34 on no Placed Start path), 0 short; its remaining demand (operative 1, technician 2, tinkerer 2) is Cut heroes' roster actives. Heroes that already joined in an old save keep what they learned; dropping a path node changes only new joins.
