# Sound effects: coverage audit (GG-T465)

Bible §12.0: every event gets a sound. This is the map from every event the player sees to the cue it plays, made
2026-11-20 by reading every `Audio.Sfx` call (battle playback, camp screens, widgets). The SFX library import
(GG-T464) uses it as its mapping list: the **Wants** column says what a library sound should replace, where the cue
today is a borrowed or synthesized stand-in.

Which battle events have no sound or no visual effect today is generated from the code into
[EVENT_COVERAGE.md](EVENT_COVERAGE.md) (`python tools/event_coverage.py --write`, GG-T3140).

How cues work: game code calls `Audio.Sfx("<group>.<name>")`; the file is the key's words joined by hyphens plus the
variant `-00`, the asset naming rule (GG-T561/GG-T562, `Core/Content/AssetNames`): `camp.repair` →
`Resources/Audio/Sfx/camp-repair-00.ogg`, `battle.crucible_wave` → `battle-crucible-wave-00.ogg`. `battle.move` /
`battle.hit` pick one of 6 / 7 separate sounds at random, numbered as variants (`battle-move-00..05`,
`battle-hit-00..06`); `ui.back` shares `ui-click-00`. Files come from `Convergence.Studio/tools/make_sfx.py` (MindAttic's own) or from CC0 sounds
([ASSET_LICENCES.md](ASSET_LICENCES.md) lists each one; all normalised to
−16 LUFS, ≤ −1 dBTP). Groups: `ui.*`, `battle.*`, `element.*`, `status.*`, `story.*`, and since GG-T465 `camp.*`.

**Private library sounds (GG-T2906).** Licensed library SFX (Sonniss GDC bundles and the like) may ship inside the
game but not sit in this public repo. `tools/sfx_import.py` (GG-T2902) processes them into the private repo
`MindAttic.Assets` (`Sfx/<pack>/<stem>-NN.ogg`, Git LFS, `SOURCES.md` per pack), cloned next to this one. Every build
copies them in first: `tools/build.ps1` and the Unity build hook (`ConvergenceBuild.SyncPrivateAssets`, also on
File > Build) run `tools/private-assets.ps1`, which copies `Sfx/**/*.ogg` flat into `Resources/Audio/Sfx/` and writes
a self-ignoring `.gitignore` there listing exactly the copied files and their `.meta`s, so git never sees them. A
name the repo already tracks (a synthesized placeholder) wins and the private copy is skipped with a warning: `git rm`
the placeholder to switch that cue over. Files dropped from MindAttic.Assets are deleted on the next run. Without the
checkout the build stops with instructions; `-SkipPrivateAssets` / `GG_SKIP_PRIVATE_ASSETS=1` builds on the tracked
placeholders only, `MINDATTIC_ASSETS` points elsewhere, `-DryRun` lists what would change. Run it by hand
(`pwsh tools/private-assets.ps1`) to hear new imports in the editor. What the Sonniss dry run picks for each cue, to
listen through before the first import: [SFX_SONNISS_PICKS.md](SFX_SONNISS_PICKS.md) (GG-T2909).

## Cue inventory (GG-T2898, 2026-12-17)

Every cue the game code fires and what plays for it now, read from the code (`Audio.Sfx("...")` literals, the style
and support tables in `Audio`, `Cue = "..."` in the VFX styles) plus the ten typed hits `battle.hit.<type>`, whose
keys are built from `Content/attacktypes.json` (`BattleScreen.HitFx`). "Plays now" is the `Resources/Audio/Sfx`
files the cue resolves to (`Audio.Cue`): every cue picks one of its `-NN` variants at random and each play adds
±5% pitch and ±2 dB gain jitter (`Audio.PitchJitter`, `Audio.GainJitterDb`). "(shared)" means the cue borrows
another cue's files (`Audio.Cue`'s switch, `tools/check_assets.py` `SPECIAL`). Sounds that are not synthesized
(CC0 downloads) are listed file by file in `tools/sfx_src/SOURCES.md` and its siblings (`hits_cc0_sources.md` for the typed hits). Not listed: `combo.rank.<rank>` (keys built
at runtime, synthesized by `tools/sfx_src/combo_rank_synth.py`, see the battle table) and the travel bed's own player (see Caravan travel bed below).

| Cue | Plays now | Fired from (App/) |
|---|---|---|
| `battle.boss` | `battle-boss-00`..`-01` (2) | BattleScreen |
| `battle.cast` | `battle-cast-00`..`-03` (4) | Audio, BattleScreen.CutIns, BattleScreen.Fx, BattleScreen.PincerBeats ... |
| `battle.channel` | `battle-channel-00`..`-01` (2) | Audio, BattleScreen.Choir, BattleScreen.EnemyBeats, BattleScreen.Fx ... |
| `battle.clang` | `battle-clang-00` | Audio, BattleScreen.AnchorStance, BattleScreen.Fx, BattleScreen.Playback.Combat ... |
| `battle.clank` | `battle-clank-00` | BattleScreen.AnchorStance, BattleScreen.Region, BattleScreen.Sabotage |
| `battle.clutch` | `battle-clutch-00`..`-01` (2) | BattleScreen.Playback.Spells |
| `battle.crit` | `battle-crit-00`..`-03` (4) | Audio, BattleScreen.Playback.Combat, BattleScreen.Playback.Move, BattleScreen.Playback.Waves ... |
| `battle.crucible_best` | `battle-crucible-best-00` | Audio, PostBattleScreen |
| `battle.crucible_enter` | `battle-crucible-enter-00` | Audio, CrucibleLauncher |
| `battle.crucible_wave` | `battle-crucible-wave-00` | Audio, BattleScreen.Playback.Waves |
| `battle.dash` | `battle-dash-00` | Audio, BattleScreen.Choir, BattleScreen.CutIns, BattleScreen.Fx ... |
| `battle.death` | `battle-death-00` | Audio, BattleScreen.Playback.Combat |
| `battle.defeat` | `battle-defeat-00` | Audio, BattleScreen.Playback |
| `battle.explosion` | `battle-explosion-00` | Audio, BattleScreen.Playback.Waves, BattleScreen.Region, BattleScreen.RuleBreak ... |
| `battle.fizzle` | `battle-fizzle-00` | Audio, BattleScreen.Emp, BattleScreen.Playback, BattleScreen.Region |
| `battle.focus.clear` | `battle-fizzle-00` (shared) | Audio, BattleScreen.Orders |
| `battle.focus.mark` | `battle-focus-mark-00`..`-02` (3) | BattleScreen.Orders |
| `battle.glass` | `battle-glass-00` | Audio, BattleScreen.Fx, BattleScreen.Shards |
| `battle.glug` | `battle-glug-00` | Audio, BattleScreen.Fx, BlacksmithScreen |
| `battle.heal` | `battle-heal-00`..`-03` (4) | Audio, BattleScreen.Playback.Combat, BattleScreen.Playback.Spells, HubScreen |
| `battle.hit` | `battle-hit-00`..`-06` (7) | Audio, BattleScreen.HitFx, BattleScreen.Playback.Combat, BattleScreen.Substitution ... |
| `battle.hit.bite` | `battle-hit-bite-00..02` (3, CC0) | attacktypes.json via HitFx |
| `battle.hit.blunt` | `battle-hit-blunt-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.claw` | `battle-hit-claw-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.lash` | `battle-hit-lash-00..02` (3, CC0) | attacktypes.json via HitFx |
| `battle.hit.magic` | `battle-hit-magic-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.pierce` | `battle-hit-pierce-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.projectile` | `battle-hit-projectile-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.slam` | `battle-hit-slam-00..02` (3, CC0) | attacktypes.json via HitFx |
| `battle.hit.slash` | `battle-hit-slash-00..03` (4, CC0) | attacktypes.json via HitFx |
| `battle.hit.sting` | `battle-hit-sting-00..02` (3, CC0) | attacktypes.json via HitFx |
| `battle.ko` | `battle-ko-00`..`-03` (4) | BattleScreen.Playback.Combat |
| `battle.miss` | `battle-miss-00` | Audio, BattleScreen.Fx, BattleScreen.Playback.Combat, BattleScreen.Tame |
| `battle.move` | `battle-move-00`..`-05` (6) | Audio, BattleScreen.Input, BattleScreen.Playback, BattleScreen.Playback.Move ... |
| `battle.orb` | `battle-orb-00` | Audio, BattleScreen.Fx, BattleScreen.Playback.Combat, BattleScreen.Playback.Move ... |
| `battle.order.focus` | `battle-taunt-00` (shared) | Audio |
| `battle.order.hold` | `battle-clang-00` (shared) | Audio |
| `battle.order.rally` | `battle-warcry-00` (shared) | Audio |
| `battle.order.refused` | `ui-error-00` (shared) | Audio, BattleScreen.Orders |
| `battle.order.regroup` | `battle-whoosh-00` (shared) | Audio |
| `battle.pickup` | `battle-pickup-00` | Audio, BattleScreen.Bounty, BattleScreen.CutIns, BattleScreen.Fx ... |
| `battle.pincer` | `battle-pincer-00`..`-03` (4) | Audio, BattleScreen.Playback.Move |
| `battle.powerup` | `battle-powerup-00`..`-03` (4) | PassivesPage, Audio, BattleScreen.Choir, BattleScreen.Combo ... |
| `battle.resist` | `battle-resist-00`..`-01` (2, synthesized by `tools/sfx_src/weakness_synth.py`) | BattleScreen.Playback.Combat, HitLabRoom (GG-T3404) |
| `battle.reveal` | `battle-reveal-00` (synthesized, same script) | BattleScreen.Hud, HitLabRoom (GG-T3404) |
| `battle.revive` | `battle-revive-00`..`-02` (3) | BattleScreen.Playback.Waves |
| `battle.shatter` | `battle-shatter-00` | Audio, BattleScreen.Afterimage, BattleScreen.Fx, BattleScreen.Playback ... |
| `battle.slide` | `battle-slide-00` | Audio, BattleScreen.Afterimage, BattleScreen.Choir, BattleScreen.Input ... |
| `battle.slosh` | `alchemist-slosh-00` (shared) | Audio, BattleScreen.Region |
| `battle.squish` | `slime-squish-00` (shared) | Audio, BattleScreen.Region, BattleScreen.Shards |
| `battle.taunt` | `battle-taunt-00` | Audio, BattleScreen.Fx, BattleScreen.Intimidate |
| `battle.trap` | `battle-trap-00` | Audio, BattleScreen.Playback, BattleScreen.Playback.Waves, BattleScreen.Region |
| `battle.turn` | `battle-turn-00`..`-03` (4) | Audio, BattleScreen.Fx, BattleScreen.Playback.Spells |
| `battle.victory` | `battle-victory-00`..`-01` (2) | Audio, BattleScreen.Playback, BattleScreen.Recruit, PostBattleScreen ... |
| `battle.vomit` | `slime-vomit-00` (shared) | Audio, BattleScreen.Region |
| `battle.wall.break` | `battle-wall-break-00`..`-01` (2) | BattleScreen.Fx, HitLabRoom (GG-T3297) |
| `battle.wall.hit` | `battle-wall-hit-00`..`-02` (3) | BattleScreen.Fx, HitLabRoom (GG-T3297) |
| `battle.warcry` | `battle-warcry-00` | Audio, BattleScreen.Bounty, BattleScreen.Fx, BattleScreen.Intimidate ... |
| `battle.wave` | `battle-wave-00`..`-01` (2) | BattleScreen.Playback.Waves |
| `battle.weak` | `battle-weak-00`..`-01` (2, synthesized by `tools/sfx_src/weakness_synth.py`) | BattleScreen.Playback.Combat, HitLabRoom (GG-T3404) |
| `battle.whoosh` | `battle-whoosh-00` | Audio, BattleScreen.AnchorStance, BattleScreen.Bramble, BattleScreen.Float ... |
| `battle.wipe` | `battle-wipe-00`..`-01` (2) | BattleScreen.Playback.Combat |
| `camp.bump` | **no file**: silent or a coded stand-in | Audio |
| `camp.caravan` | `camp-caravan-00` | CaravanScreen |
| `camp.repair` | `camp-repair-00` | BlacksmithScreen |
| `camp.summon` | `camp-summon-00` | BattleScreen.Choir, SummonReveal, VariantPicker |
| `camp.travel` | **no file**: silent or a coded stand-in | Audio |
| `cast.arcane` | `cast-arcane-00`..`-02` (3) | BattleScreen.Playback.Spells |
| `cast.fire` | `cast-fire-00`..`-02` (3) | BattleScreen.Playback.Spells |
| `cast.holy` | `cast-holy-00`..`-01` (2) | BattleScreen.Playback.Spells |
| `cast.ice` | `cast-ice-00`..`-02` (3) | BattleScreen.Playback.Spells |
| `cast.lightning` | `cast-lightning-00`..`-02` (3) | BattleScreen.Playback.Spells |
| `cast.poison` | `cast-poison-00`..`-02` (3) | BattleScreen.Playback.Spells |
| `cast.shadow` | `cast-shadow-00`..`-01` (2) | BattleScreen.Playback.Spells |
| `element.arcane` | `element-arcane-00`..`-03` (4) | Audio, BattleScreen.Choir, BattleScreen.GravityWell, BattleScreen.Link ... |
| `element.crackle` | `element-crackle-00`..`-01` (2) | BattleScreen.Region |
| `element.fire` | `element-fire-00`..`-03` (4) | Audio, BattleScreen.Region |
| `element.ice` | `element-ice-00`..`-03` (4) | Audio |
| `element.lightning` | `element-lightning-00`..`-03` (4) | Audio, BattleScreen.Emp, BattleScreen.Magnet, BattleScreen.Sabotage |
| `element.poison` | `element-poison-00`..`-02` (3) | Audio |
| `element.steam` | `element-steam-00`..`-02` (3) | BattleScreen.Playback, BattleScreen.Rage |
| `element.water` | `element-water-00`..`-02` (3) | Audio, BattleScreen.Fx, BattleScreen.Playback.Spells, BattleScreen.Region |
| `minotaur.steamtrain` | **no file**: silent or a coded stand-in | BattleScreen.Rage |
| `road.arrive` | `road-arrive-00`..`-02` (3) | RegionTravelScreen.Dots |
| `road.camp` | `road-camp-00`..`-01` (2) | RegionScreen |
| `road.rest` | `road-rest-00`..`-01` (2) | RegionScreen |
| `road.step` | `road-step-00`..`-04` (5) | RegionTravelScreen.Dots |
| `status.bubble` | `status-bubble-00`..`-02` (3) | Audio |
| `status.buff` | `status-buff-00`..`-03` (4) | BattleScreen.Fx, vfxstyle.json Statuses (GG-T3473) |
| `status.debuff` | `status-debuff-00`..`-02` (3) | Audio, BattleScreen.Fx, BattleScreen.Link, BattleScreen.Playback.Combat ... |
| `status.expire` | `status-expire-00`..`-02` (3) | BattleScreen.Playback.Status (GG-T3473) |
| `status.sleep` | `status-sleep-00` | BattleScreen.Playback |
| `story.level_up` | `story-level-up-00`..`-02` (3) | LevelUpScreen |
| `story.quest_accept` | `story-quest-accept-00` | Audio, QuestScreen |
| `story.quest_complete` | `story-quest-complete-00` | Audio, QuestScreen |
| `story.skill_find` | `story-skill-find-00`..`-01` (2) | PostBattleScreen |
| `ui.back` | `ui-click-00`..`-04` (5) (shared) | Audio, BattleScreen.AbilitySheet, EnchantressScreen |
| `ui.buy` | `ui-buy-00`..`-01` (2) | AetheristScreen, BattleScreen.Playback.Status, BattleScreen.Playback.Waves, CharacterSelectScreen ... |
| `ui.cancel` | `ui-cancel-00`..`-02` (3) | ArtPreview, BattleScreen, BattleScreen.InfoModal, BattleScreen.Inspect ... |
| `ui.click` | `ui-click-00`..`-04` (5) | ArtPreview, Audio, BattleScreen.InfoModal, BattleScreen.Input ... |
| `ui.confirm` | `ui-confirm-00`..`-02` (3) | BattleScreen, BattleScreen.TapMove, CreditsScreen, DialogueScreen ... |
| `ui.diamond` | `ui-diamond-00` | AetheristScreen, BattleScreen.Combo, DiamondStoreScreen, SeasonPassScreen ... |
| `ui.equip` | `ui-equip-00`..`-02` (3) | EquipTab, EquipSlotPage, EquipItemPage, PioneerCardScreen, WardrobeScreen |
| `ui.error` | `ui-error-00` | AetheristScreen, Audio, BattleScreen, BattleScreen.AbilitySheet ... |
| `ui.hex.add` | `ui-hex-add-00`..`-02` (3) | none (SkillHexScreen removed, GG-T3634) |
| `ui.hex.buy` | `ui-hex-buy-00`..`-01` (2) | none (SkillHexScreen removed, GG-T3634) |
| `ui.menu.close` | `ui-menu-close-00`..`-02` (3) | Ui.Overlays, BattleScreen (pause menu) |
| `ui.menu.open` | `ui-menu-open-00`..`-02` (3) | Ui.Overlays, BattleScreen (pause menu) |
| `ui.press` | `ui-press-00` | MercenaryScreens, Ui |
| `ui.select` | `ui-select-00`..`-04` (5) | ArrangePage, BattleScreen, BattleScreen.AbilitySheet, BattleScreen.Input ... |

## New cues (GG-T465)

| Cue | Sound | Plays on |
|---|---|---|
| `ui.equip` | buckle-and-plate "shink" | equipping or removing gear (was the coin) |
| `camp.repair` | three hammer taps on the anvil | a repair at the Blacksmith (was the coin) |
| `camp.caravan` | wooden knocks, a bell, a rising pair | buying a Caravan upgrade (was the coin) |
| `camp.summon` | shimmering swell into a held chord, sparkles | a summoned hero steps out of the circle (was `battle.powerup`) |
| `ui.diamond` | quick crystalline run | **not wired yet**: for the Diamond Store / exchange (Payments epic owns `DiamondStoreScreen`, which plays `ui.confirm` today) |
| `battle.fizzle` | sputtering downward sweep | a queued spell cancelled (its caster fell, was rooted or tamed) or fizzling; hits only delay a cast (GG-T3435) |
| `element.steam` | soft hiss | a status washed off as steam (was silent) |
| `battle.wave` | two war drums and a short horn | a campaign wave arriving (was banner only; the Crucible keeps `battle.crucible_wave`) |
| `status.sleep` | two soft falling tones | a turn skipped asleep (was silent; other skips play a soft `ui.cancel`) |

Also given a cue from the existing set: **Respite** (the pincer-pair spin) plays `battle.whoosh`.

## Placeholder cues (no file yet)

Called by the game already; `Audio.Sfx` skips a cue with no file, so each also plays the stand-in listed until its
sound exists (`Resources/Audio/Sfx/<group>-<name>-00.ogg`).

| Cue | Wants | Plays on | Stand-in |
|---|---|---|---|
| `battle.vomit` | a wet retching heave and a gloopy launch | a slime lobs its Vomit Glob (GG-T895, §14.23) | `element.water` low |
| `battle.squish` | a juicy squelch underfoot | a hero squishes a slime glob (SquishedEvent, GG-T895) | `battle.slide` low |
| `element.crackle` | a dry crackle of flames catching | a firewall (or fire trail) is painted, and each burn it deals on entering or ending a turn on it (GG-T933, §7) | `element.fire` low |
| `battle.slosh` | a glass flask shattering into a thick, glugging slosh of oil | the Alchemist's Oil Flask bursts on its pool (GG-T886, §7) | `element.water` low |
| `battle.clank` | a wooden crate slammed down, iron bands clanking | the Machinist's barricade drops in, takes a hit or comes down (GG-T935, §14.23) | `battle.shatter` high |
| `minotaur.steamtrain` | a steam-train whistle into chugging | a minotaur takes Raging (the RAGE card venting steam) and each step of its raging Bull Rush run (RampagedEvent) (GG-T898, §14.18) | `element.steam` (low hiss on rage, high whistle as the run starts, a soft chuff per step) with `battle.warcry` low on rage and `battle.dash` low per step |

## Battle events (`Core/Battle` events → `App/Battle/BattleScreen.*`)

| Event | Cue(s) | Wants (GG-T464) |
|---|---|---|
| SteppedEvent | `battle.move` (6 variants) | footsteps by terrain |
| DisplacedEvent | `battle.slide` | |
| TeleportedEvent | `element.arcane` | blink / warp |
| PincerFormedEvent | `battle.pincer`, `battle.dash` (cut-ins) | |
| RespiteEvent | `battle.whoosh` (GG-T465) | |
| AttackEvent | `element.arcane` (spell bolt) + the hit's damage cue | |
| SupportActionEvent | per effect (`SupportSfx`); in Prep, `battle.orb` rising two semitones a step (GG-T3240); `battle.pickup` card pop outside it | |
| DamagedEvent | physical: `battle.hit.<type>` by weapon / foe / skill (docs/AUDIO_ATTACK_TYPES.md, CC0 files since GG-T2898); else the ability style's cue / `battle.crit` / `status.debuff` (DoT) / `battle.miss`; over it `battle.weak` on a weakness and `battle.resist` on a resistance (GG-T3404) | |
| HealedEvent, ClutchEvent, RevivedEvent | `battle.heal` | |
| DiedEvent | `battle.death` | per-family death cries |
| LootEvent, WaveClearedEvent | `ui.buy` (coin burst) | coins scatter |
| RemainsLeftEvent | `battle.shatter` | bones / debris |
| GuestJoinedEvent, RecruitableAppearedEvent, EggLaidEvent | `battle.pickup` | egg squelch |
| RecruitOfferedEvent | `ui.click` | |
| RecruitJoinedEvent | `battle.victory` | short "joins" jingle |
| TamedEvent | `battle.powerup` | |
| TameFailedEvent | `battle.miss` | |
| BondGrewEvent, TrustGrewEvent | `ui.select`, `battle.warcry` when full | |
| TameEndedEvent, RoseAgainEvent | `status.debuff` | undead rise |
| WandererJoinedEvent | `battle.pickup` | |
| AmplifierSpawnedEvent, ManaGainedEvent | `battle.orb` | |
| AmplifierMovedEvent, PickupMovedEvent, PushedBackEvent, CastStaggeredEvent | `battle.slide` | |
| AmplifierUsedEvent, EggHatchedEvent | `battle.crit` | shell crack |
| SpellManaSpentEvent, siphon ManaGainedEvent, AbilityResolvedEvent | `battle.cast` + the ability's VFX cues | per-element casts |
| TimelineAdvancedEvent | `battle.whoosh` (slot change), `battle.channel` (last seconds) | |
| HastenedEvent | `battle.slide` high (GG-T3743) | |
| BurrowedEvent | `battle.slide` low (GG-T3743) | earth closing over a body |
| SurfacedEvent | `battle.explosion` and `battle.slide`, both low (GG-T3743) | the ground bursting open |
| ChargeReplannedEvent | `battle.whoosh` (GG-T3743) | a heavy aim swinging round |
| TempoChangedEvent | `battle.powerup` / `status.debuff` | |
| TurnStartedEvent | `battle.turn` | |
| TurnSkippedEvent | `status.sleep` asleep, else `ui.cancel` (GG-T465) | |
| CastQueuedEvent | `battle.cast`, `battle.channel` | |
| CastCancelledEvent | `battle.fizzle` (GG-T465) | |
| AbilityRefusedEvent | `ui.error` | |
| ItemUsedEvent | the item's VFX: `battle.pickup` / `battle.glug` / `battle.whoosh` / `battle.glass` | |
| PlateHitEvent | `battle.wall.hit` | |
| PlateBrokenEvent | `battle.wall.break` | |
| WeaponShatteredEvent, ArmorBrokenEvent | `battle.shatter` | metal snap for weapons |
| PickupDroppedEvent, PickupCollectedEvent | `battle.powerup` | |
| PickupExpiredEvent | `battle.miss` | |
| BuffAppliedEvent | the status's cue (buffs `status.buff`, GG-T3473) / `status.debuff` / `battle.taunt` | per-status cues |
| BuffRemovedEvent | `element.steam` when steam (GG-T465); otherwise a quiet `status.expire` with the slashed badge (GG-T3473) | |
| TriggeredEvent | the passive's cue | |
| DodgedEvent | `battle.whoosh` | |
| TrapPlacedEvent, TrapTriggeredEvent, TrapClearedEvent | `battle.trap` | |
| RegionRuleEvent | `battle.whoosh` | |
| RegionTilesEvent | `battle.slide` / `battle.trap` | |
| SquishedEvent | `battle.slide`; a slime glob adds `battle.squish` (GG-T895) | |
| RegionAnchorEvent | `battle.dash` | |
| RegionFlagEvent, HazardQueuedEvent | `battle.channel` | |
| HazardRetimedEvent | `battle.slide` | |
| HazardLandedEvent | `battle.shatter` | per-hazard impacts |
| FellEvent | `battle.slide`, `battle.shatter`, `battle.dash` | falling wail |
| WeaponSwappedEvent | `battle.dash` | weapon draw |
| BossPhaseEvent | `battle.explosion` | |
| RuleBrokenEvent | `battle.warcry` arrival, then per rule (`battle.dash`, `battle.clang`/`battle.shatter`, `battle.whoosh`, `battle.explosion`, `battle.powerup`) | |
| BountyTargetEvent | `battle.warcry`, `battle.pickup` | |
| WaveStartedEvent | `battle.wave` (GG-T465); Crucible `battle.crucible_wave` | |
| ReinforcementsArrivedEvent | entrance cues (`battle.trap`, `battle.dash`, `status.debuff`, `battle.shatter`); a slime hatching from its glob `battle.crit` high + `element.water` (GG-T895) | |
| BattleEndedEvent | `battle.victory` / `battle.defeat` / `battle.dash` (escaped) | |
| ComboChangedEvent | `battle.powerup` on a rank-up, pitch rising with the rank (GG-T851) | a rising sting per rank |
| ComboEndedEvent | `combo.rank.d` / `combo.rank.c` / `combo.rank.b` / `combo.rank.a` / `combo.rank.s` / `combo.rank.ss` / `combo.rank.sss` with the rank callout banner (GG-T852), plus `ui.diamond` at S and above | `combo-rank-<rank>-00` (synthesized chord stabs, `tools/sfx_src/combo_rank_synth.py`): an announcer-style stab per rank, hotter from D up to SSS |

Silent by design (each rides on a neighbour that has its own cue, or has nothing on screen): ActionBeganEvent (the
action's own cues follow), StepBlockedEvent, FacingChangedEvent (part of a turn), BuffTickedEvent (its
DamagedEvent sounds), WeaponWornEvent (nothing shown; the break is `battle.shatter`), AnnounceEvent (a banner over
an event with its own cue), PlayerControlEvent (input reopens), TileConflictEvent (dev-only error).

Battle input: press `ui.click`, drag start `battle.pickup`, path steps `battle.move` / `battle.dash`, preview
`battle.slide`, out of time `ui.error`, select `ui.select`, confirm `ui.confirm`, cancel `ui.cancel`.

## Caravan travel bed (GG-T2470)

Two cues that do not go through `Audio.Sfx`. Both are on the SFX bus: the SFX volume setting, the master volume, the
mute-when-unfocused setting and the cut-in / dialogue duck all apply.

| Cue | File | Format | Wants | Plays on |
|---|---|---|---|---|
| `camp.travel` | `Assets/Convergence/Resources/Audio/Sfx/camp-travel-00.ogg` | OGG, mono, 44.1 kHz, a **seamless loop** (no fade at either end), a few seconds or longer | horse and cattle hooves at a walk, rolling wheels, the odd creak; quiet, it sits under the music | `Audio.TravelLoop(bool)`: loops on its own source behind the Camp hub while the caravan is on the road (`TravelRules.OnTheRoad`) and the hub is the shown screen. Fades in and out over `Audio.TravelFadeSeconds`; level `Audio.TravelLevel` (0.35) |
| `camp.bump` | `Assets/Convergence/Resources/Audio/Sfx/camp-bump-00.ogg` | OGG, mono, 44.1 kHz, one-shot, under half a second | a wheel dropping off a stone: a short soft thump with a little wood creak | `Audio.TravelBump()`: one shot at the moment the scrolling backdrop jolts (GG-T2469), only while the travel bed is on; level `Audio.BumpLevel` (0.5) |

**Both are placeholders today: neither file exists.** Until a file is there, `Audio` plays a stand-in it synthesizes
at runtime with `AudioClip.Create` (`Audio.TravelPlaceholder`): for the bed a 4.8 s loop of three animals walking out
of step, a low wheel rumble and one creak, built from seeded noise and parts that repeat exactly over the loop so the
loop point is clean; for the bump a falling thump, a settle knock, a gravel scuff and a short creak. Drop the real
file at the path above and it plays instead, with no code change; then delete the matching maker in
`Audio.TravelPlaceholder`. `Convergence.Studio/tools/make_sfx.py` fades each cue's tail, so the loop needs its own
seamless export there. `tools/check_assets.py` asks for files only for literal `Sfx("...")` calls, so it does not ask
for these two.

## Camp, menus and meta

| Event | Cue | Wants (GG-T464) |
|---|---|---|
| Any button press / tappable | `ui.press` / `ui.click` | |
| Tabs, rows, inspect cards, camp tips | `ui.select` | |
| A refused action anywhere | `ui.error` | |
| A purchase / sale / generic camp action (`HubPage.Done`) | `ui.buy` | coin pouch |
| Equip / remove gear | `ui.equip` (GG-T465) | armour rustle |
| Repair | `camp.repair` (GG-T465) | real anvil |
| Caravan upgrade | `camp.caravan` (GG-T465) | cart and cheer |
| Facility built at a station | `ui.buy` + `battle.clang` (Forge) / `battle.glug` (others) | construction |
| Crafting | `ui.buy` + station cue; lucky craft `element.arcane` then `battle.powerup` (masterwork) / `battle.clang` | |
| Summon reveal | `camp.summon` (GG-T465), then `battle.victory` | |
| Diamond Store / exchange / packs | `ui.confirm` / `ui.error` (`ui.diamond` ready, see above) | gem chime |
| Paywall (Rested refill, skip) | `ui.buy`, `ui.confirm` / `ui.error` | |
| Tome read (a skill learned) | `battle.powerup` | page turn |
| Chest opened | `battle.pickup` | lid creak |
| Rest at the inn | `battle.heal` | |
| Quest accepted / handed in | `story.quest_accept` / `story.quest_complete` | |
| Mercenary haggle | `ui.press`, then `ui.buy` / `ui.select` / `ui.error` | |
| Dialogue: line advance, speaker change, choice, standing change | `ui.select`, `battle.slide`, `ui.confirm`, `battle.powerup` / `status.debuff` | |
| Level-up screen | `battle.crit` per level, `battle.orb`, `battle.shatter` | |
| Results: rewards, retry, Crucible best | `battle.victory`, `ui.confirm`, `battle.crucible_best` | |
| Crucible entered | `battle.crucible_enter` | |
| Claimed timed job (purse) | `battle.pickup` | |
| Window theme editor save | `ui.confirm` / `ui.error` | |

## Library choice (GG-T463, research 2026-11-24; OWNER MUST BUY)

**Recommendation: Universal Sound FX by Imphenzia** (Unity Asset Store, package 17256). An agent cannot buy it;
the owner purchases it, then GG-T464 imports it.

| Fact | Finding (Asset Store page, checked 2026-11-24) |
|---|---|
| Price | $24.97 at the current 50% sale (list $49.95), plus tax at checkout |
| Licence | Standard Unity Asset Store EULA, Extension Asset. Royalty-free use in commercial games, mobile included; the sounds may not be redistributed as a standalone sound library. Pick **Single Entity** (individuals and small businesses) |
| Size | 1.4 GB download; import only the groups the mapping list needs, and ship ogg, so the build is not affected |
| Version | 1.6 (2025-02-28), requires Unity 2021.3+ |
| Reviews | ~1,070 ratings, ~5,900 favourites. Recent reviews (v1.6) positive on selection and quality |
| Tags | Fantasy, UI, power-up, sci-fi, 8-bit, voice, loops |

Coverage against the Wants column above: strong for UI, pickups, power-ups, whooshes, casts and magic; fantasy tags
fit the game. Weaker or unconfirmed: weapon-specific hits (sword, axe, bow, claw), per-family death cries, footsteps
by terrain, shell crack and egg squelch. The page states no file count or category list for these, so check the
package contents (Asset Store preview or after purchase) before relying on them. Anything missing stays on the
current synthesized `make_sfx.py` cue, as GG-T464 already plans.

Risks from the reviews: one reviewer reports mono files, abrupt cut-off endings and a muffled sound; others
disagree, and no recent review repeats it. A few note too many whooshes (over 30). Mitigation: audition the
candidates for the Wants rows before committing, trim tails and apply the -16 LUFS normalisation on import, and
refund is available under the Unity refund policy if the pack fails the audition.

Alternatives considered (not researched in depth, cheaper or narrower): generic $20-25 "Universal Sound Effects" and
"Universal Audio FX" packs (different publishers, smaller). Not recommended as the single source.

**Owner action:** buy Universal Sound FX (Single Entity licence) from the Asset Store, then unblock GG-T464.
GG-T463 stays open until the purchase is made.
