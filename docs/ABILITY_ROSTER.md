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

1. **Amphibians are not weak to Lightning.** The owner's own example. `frog`, `toad00`, `naga00`,
   `arkgravenaga`, `tidestrider`, `stormcaller`, `bloatdrowner` (Aquatic tag) author no Lightning
   weakness; only a Wet target takes ×1.5. Recommendation: Aquatic foes start Wet or author
   Lightning 1.5 (GG-T3522).
2. **Undead are not weak to Holy.** Only the `lich` (and the Construct `voidsentinel`) fear Holy; the other 18
   Undead (`undead`, `ghost`, `wraithknight`, `skelepede`, `cyberzombie`, `bloatdrowner`,
   `hoarfrostpede`) do not. And C6 has one staple owner (Knight). Batches must add Holy actives.
3. **Ice foes are not weak to Fire.** `icemauler` (IceAffinity), `yeti`, `hoarfrostpede` author no
   Fire weakness; only wraith knights do.
4. **Plants are not weak to Fire.** `treegolem`, `ironbarkgolem`, `heartwoodcolossus` (PlantBased)
   resist poison but fear nothing; bloom has no elemental lever.
5. **Flying means nothing in rules.** The Flying tag only goes with Erratic/Skirmisher brains and
   move 2. C14 answers them by reach, but no rule makes a flier fear a shot or a hook. Recommendation
   (GG-T3522): a flier hit by a C14 active or pulled by `grappling_hook` is grounded for its next turn.
6. **No dispel staple.** 29 foes lend Protection, 6 Ward, 6 Regen, 6 Empowered, 8 heal and 4
   cleanse (templars, `cultist03`). Only `thief_swipeboon` takes a boon off a foe. Batches should
   add 2-3 dispel actives (a C11 or C8 owner is the natural home).
7. **True-wound charges ignore wards.** `charge_soulfire` (lich), `charge_hellfire` (infernalist02)
   and `charge_hook_line` skip C2 entirely; only C10 interrupt answers them. Fine by design, but each
   stage with one must field an interrupt-friendly layout.
8. **Commanders and egg healers.** `nagaegg` heals its boss and is immune to every status; it is
   answered only by damage (S3) or Arcane/element reach. `duskmimic` and `mockingecho` copy or haste
   and have no specific counter.
9. **Burrowing.** `scorpion_burrow` makes the scorpion untargetable; area hits on its marked tile
   are the only answer and no active says so on its card.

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
| 47 | `combobrawler_openingjab` | Skill | 4 | **pugilist** | S3 | Sets up onetwoflurry; the two together are the Pugilist's chain |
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
| raider | `raider_plunder` | `mug` | 2 |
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
