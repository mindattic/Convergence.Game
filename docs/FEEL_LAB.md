# Feel lab

GOLDEN RULE: good gameplay is hand-tuned feel in test rooms, not realistic math. The feel lab is where that tuning
happens (epic GG-T3335 decision 7, feature GG-T3347; the host and the dials are GG-T3348).

## Opening a room

    python tools/scenario.py lab:empty

A lab room is a scenario target, `lab:<room>`. `ScenarioBuilder.Resolve` turns it into a `ScenarioKind.Lab` target
over a camp-standing save, and `ScenarioLander` pushes the room's `LabScreen` over the Hub (Back returns there).
`lab:` with no room is `lab:empty`.

Rooms exist only in dev builds and the editor: `App/Dev/Lab/LabRooms.cs`, `LabScreen.cs` and `FeelDialPanel.cs`
compile under `CONVERGENCE_DEV || UNITY_EDITOR`, so a release or store build has no rooms. A release build that is
handed a `lab:` target refuses it. At runtime a room also needs `LabRooms.Allowed`: Developer options on
(`DevOptions.Enabled`, seven taps on the version line) or a `-scenario` launch (`ScenarioMode.Active`, itself a dev
launch flag), so `tools/scenario.py` opens rooms without touching the device's Developer switch.

## The rooms

| Room | Ticket | What it is for |
| --- | --- | --- |
| `lab:empty` | GG-T3348 | The bare frame: a seeded board whose tiles flash on a tap, the dial panel, the readouts. Each new room starts as a copy. |
| `lab:turn` | GG-T3351 | 3 heroes vs 3 foes under either arm (Today / Momentum): taps and seconds per party turn, latency, the Momentum dials. See [Turn Lab](#turn-lab). |
| `lab:hit` | GG-T3349 | Hit feel: a hero pair, a fire-weak, an Agile and a plated dummy; buttons fire a pincer, a multi-hit, a weak hit, a resisted hit, a pip strip, a wall break and a kill. See [Hit Lab](#hit-lab). |
| `lab:cast` | GG-T3633, GG-T3688 | The cast cinematic: the board tips back in 3D, the camera flies a shot, and the caster and its targets rise as holograms and become themselves. See [Cast Lab](#cast-lab). |
| `lab:prop` | GG-T3690 | The cast props: every low-poly prop spins on its own tile; buttons play each motion with the picked one. See [Prop Lab](#prop-lab). |

Planned: Grid Lab (GG-T3381) and Reveal Lab
(GG-T3405). To add a room, subclass `LabRoom` and add one line to `LabRooms.Rooms`.

## The room frame

Every room sits in the same frame (`LabRoomFrame`):

- **Board.** A fixed small board, `Cols` by `Rows` tiles (4 by 4 by default), shaded from the room's `Seed`. The same
  seed gives the same board after every Reset and on every device. The room puts its pieces on it in `Build`.
- **Reset.** Rebuilds the board from the seed, zeroes the tap counter and the latency samples, and runs `Build` again.
- **Tap counter.** Counts every pointer-down on the board since the last Reset.
- **Latency readout.** The time from a tap to the first visible response to it: the last tap, the mean, the worst and
  the sample count. The clock starts at the tap's pointer-down. The room calls `LabRoomFrame.Responded()` when it puts
  its first visible change on screen (`Flash` does this for you), and the clock stops at the end of the frame that
  draws it. It measures the game's side only. The OS, the touch panel and the display add their own lag on top, so
  compare rooms and dial settings on the same device.

## Feel dials

`FeelDials` (`App/Dev/Lab/FeelDials.cs`) is the one table of named dials. Each dial has an id, a label, a min, a max,
a step, a default (the shipped constant), the constant's name in code, and a line on what it drives.

- **Reading.** Presentation code reads `FeelDials.Get(id)` where it used to read the constant. The constant stays in
  code as the dial's default. With no tuned value, or in a build where the dials are off (`FeelDials.Live` is false in
  release and store builds), `Get` returns that constant. `Get(id, fallback)` names the value for an unknown id.
- **Storing.** Tuned values live in this device's dev prefs (`PlayerPrefs`, `convergence.dev.dial.<id>`), never in a
  save. Setting a dial back to its shipped value clears the pref. Every value is clamped to the dial's range and
  snapped to its step when it is set and again when it is read.
- **The dial panel.** The room header's **Dials** button slides the panel in from the right. The room stays live on
  its left, so you can turn a dial and feel the change at once. Each dial has a label (tap it for what it drives, its
  range and its shipped value), a − / + stepper and a slider track; a tick on the track marks the shipped value, and a
  tuned value shows in gold. **Shipped** puts every dial back. **Close** or Back slides the panel away.
- **Copy values.** Puts the current set on the clipboard and in the log (`[FeelDials] Copy values`) as C#, one line
  per dial, tuned dials first:

      // Feel dials from lab:empty, 2026-12-17 14:02 (GG-T3348 Copy values)
      LabTiming.ResponseFlashSeconds = 0.2f; // lab.response-flash (shipped 0.12f)
      BattleConfig.PincerPushbackSeconds = 1.5f; // core.pincer-pushback (shipped)

  Paste each tuned line over its constant.

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `lab.response-flash` | Presentation | 0.02 to 0.5 (0.01) | `LabTiming.ResponseFlashSeconds` 0.12 | How long a lab tile stays lit after a tap: the frame's own response, the one the latency readout times. |
| `core.pincer-pushback` | Core | 0 to 4 (0.1) | `BattleConfig.PincerPushbackSeconds` 1.5 | How far back on the bar a pincer pushes every foe it hits. |

To add a dial, add one line to `FeelDials.All` and read it with `FeelDials.Get`.

### Core dials: the dev-only override table

Some dials drive Core numbers, such as Momentum fill and costs in `BattleConfig`. The decision (GG-T3348): Core dials
use **a dev-only override table read only in labs**. They do not use `CONVERGENCE_TUNE`.

- `CONVERGENCE_TUNE` is an environment variable that only the test soaks read (`AbilityUsageSoak`,
  `TimelineTuningSoak`). The player never reads it, and on a phone it cannot be set at all.
- A Core dial names a `BattleConfig` static field. When a room opens, `FeelDials.ApplyCore()` writes the tuned values
  into those fields, and a dial turned while the room is open writes straight through. When the room closes,
  `FeelDials.RestoreCore()` puts back the values the fields held before. Outside a lab, the engine always plays the
  shipped numbers, even on a device with tuned dials.
- A Core dial needs a field that is `static` and neither `const` nor `readonly`, of type float, int or bool. The
  Momentum numbers became `static` fields in the Turn Lab (GG-T3351), as GG-T306 did for the pushback numbers;
  `AbilityCurrencySegmentPoints` stays a `const` (it is also the 100-point grant unit) and `MaxAbilityCurrencyCost` now
  follows `AbilityCurrencySegments`.

## Side-by-side replay

`tools/feel_capture.py` (GG-T3350) plays one recorded battle twice, once per arm, and puts the two runs next to each
other. An arm is an action economy (`--arms Today,SharedBar`, SharedBar being Momentum) or a dial set
(`--dials-a id=v,... --dials-b id=v,...`); `--record-b` gives arm B its own record.

    python tools/feel_capture.py play RECORD.json --arms Today,SharedBar --every 2 --dry-run
    python tools/feel_capture.py compose FRAMES_A FRAMES_B --labels Today,SharedBar
    python tools/feel_capture.py selfcheck

- **Input.** A `BattleRecorder` record, or a spec with `stage`, `seed`, `actionEconomy`, `turnMode` and `commands`
  (the record's `command` objects, CommandCodec's shape).
- **Replay.** The automation server's `replay` route (dev builds only): `op=start` builds the record's stage, seed,
  turn mode and economy on the loaded save and turns the arm's dials (Core dials reach `BattleConfig` as in a lab);
  `op=cmd` commits one command and waits for it to play out; `op=end` puts the dials back. The party is the save's,
  not the record's, so both arms fight with the same heroes. A command the replay refuses is logged and skipped.
- **Frames.** A frame after the opening, every `--every` commands and the last one (`--max-steps` stops early).
- **Output.** `artifacts/feel/<date>/<name>/`: each arm's frames, `pairs/` (A left, B right, labelled), `strip.png`
  (every pair, one row each) and `side-by-side.mp4` when ffmpeg is on PATH.
- `--dry-run` prints each arm and the frames it would take and launches nothing. A real run launches a player, so it
  is the owner's to run (or a scenario run the owner asks for).

## Turn Lab

    python tools/scenario.py lab:turn

`lab:turn` (`App/Dev/Lab/TurnLabRoom.cs`) compares the two arms of the action economy on one fixed battle. The board
previews it: the three foes on the top row, the three heroes on the bottom one.

- **The battle.** `TurnLab.Setup`: the save's first three heroes, built by `BattleFactory` as a real battle builds them,
  against the first campaign wave that fields three foes at once (its first three), on a one-wave copy of that stage
  (`lab-turn`, in memory only) at its recommended level, seed 3351. No wanderer, bounty, shard, carried mana, guest or
  recruitable, so only the arm and the dials change between Plays. It never touches the save.
- **Arm.** Today or Momentum (`ActionEconomy.SharedBar`), the same Developer setting as Settings > Developer > Action
  economy. **Play** opens the battle under the arm shown in gold.
- **Overlay.** The battle carries a readout at its top left: the arm and its running averages, the open turn's taps,
  seconds and actions, the bar (Momentum as `segments / of (+points)`, Today as mana points), the latency, and the
  "Turn continues" cue.
- **What counts.** A party turn starts on the first frame the player may command after the battle opens or a turn
  boundary passes, and ends at its last action (`BattleResults.ActionsTaken`), so the foes' playback after it is not the
  player's time. Its taps are the pointer-downs on the battle screen between the two; a turn with no action is not
  counted. The latency is pointer-down to the end of the first frame drawn after it, every tap in the battle.
- **Stats.** Taps and seconds per turn and the latency, per arm, kept while the app runs; **Clear stats** zeroes them.
  The room's own Reset rebuilds the preview board only.

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `core.momentum-segments` | Core | 4 to 24 (1) | `BattleConfig.AbilityCurrencySegments` 12 | Segments in the bar; also the price cap. |
| `core.momentum-start` | Core | 0 to 12 (1) | `BattleConfig.AbilityCurrencyStartSegments` 1 | Segments a battle opens with. |
| `core.momentum-pincer` | Core | 0 to 4 (0.1) | `BattleConfig.AbilityCurrencyPincerChargeScale` 1 | Scale on a pincer's charge under Momentum. |
| `core.momentum-kill` | Core | 0 to 200 (5) | `BattleConfig.AbilityCurrencyKillCharge` 15 | Points a kill pays under Momentum (Today keeps `KillCharge`). |
| `core.momentum-weak-hit` | Core | 0 to 200 (5) | `BattleConfig.WeakHitCharge` 50 | Points a weak hit pays (Momentum only). |
| `core.momentum-guard` | Core | 0 to 5 (0.1) | `BattleConfig.AbilityCurrencyGuardChargeScale` 1 | Scale on what Guard banks under Momentum. |
| `core.momentum-cost-skill` / `-spell` / `-item` | Core | 0 to 12 (1) | `BattleConfig.AbilityCurrencyCost{Skill,Spell,Item}` 0 | A flat price per kind; 0 keeps each ability's content price. |
| `momentum.turn-continues` | Presentation | 0.1 to 2 (0.05) | `MomentumTiming.TurnContinuesCueSeconds` 0.6 | How long the "turn continues" cue holds. |
| `momentum.segment-fill` | Presentation | 0.05 to 1.5 (0.05) | `MomentumTiming.SegmentFillSeconds` 0.25 | Seconds a gain takes to fill in. |
| `momentum.segment-drain` | Presentation | 0.05 to 1.5 (0.05) | `MomentumTiming.SegmentDrainSeconds` 0.7 | Seconds a spend takes to drain out. |

The Core dials reach the engine through `TurnRules.EarnedCharge` and `TurnRules.AbilityCurrencyPrice`, and change
nothing at their shipped values or under Today. A Core dial applies to the next Play (the bar's segments and start are
read when a battle opens). The `momentum.*` dials drive the lab's readout now; the segmented bar (GG-T3358) reads the
same ones. Core.Tests `MomentumDialTests` cover the dials' reach.

## Hit Lab

    python tools/scenario.py lab:hit

`lab:hit` (`App/Dev/Lab/HitLabRoom.cs`) is a three-row strip of a real board: a hero pair (Fighter, Fencer) flanks a
fire-weak dummy (it shrugs off ice) and an Agile dummy (it dodges a pincer blow), and a plated dummy with a front and a
side wall (`UnitView.SetWalls`) stands under the Fighter.

- **Blows.** One button each: a pincer (Major tier; the Agile dummy dodges the Fencer's blow), a multi-hit (dagger), a
  weak hit (fire), a resisted hit (ice), a pip strip (two studs off the front wall), a wall break and a kill (with
  OVERKILL). **Repeat** fires the last one again and again; a tap on the board fires it too and is timed. A press while
  a blow plays queues it. The dummies stand back up, at full HP with their walls whole, before every blow.
- **What plays.** The battle's own pieces: the hit-fx profile through `HitFxPlayer`, the number through `CombatText`,
  the tier's shake and hit-stop from vfxstyle.json, and the `HitFeel` dials on top, read as the blow lands. The readout
  under the buttons shows the dials the selected blow reads.
- **The battle reads the same dials** (`App/Battle/HitFeel.cs`): `DamageAnim` (stop and gain by the blow's kind, the
  shake), the death cry (kill gain), `CombatText`'s slam (pop scale and hold), `HitFxPlayer` (stroke spacing) and the
  plate beats in `BattleScreen.Fx` (pip strip and wall break stop and gain, the strip's rhythm, the break's shake). A
  blow's kind is a kill over a weak hit over a multi-stroke blow over a plain one (`HitFeel.KindOf`). Damage-over-time
  ticks read none of them. Every shipped value but the weak hit's (GG-T3404) plays the battle as it was before the dials.

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `hit.stop.<kind>` | Presentation | 0 to 250 ms (5) | `HitFeel.<Kind>StopMs` 0, weak 90 (GG-T3404) | Extra hit-stop on top of the tier's and the profile's, for `normal`, `weak`, `multi-step` (once per stroke after the first), `pip-strip`, `wall-break` and `kill`. Reduce Motion skips it. |
| `hit.shake` | Presentation | 0 to 3 (0.05) | `HitFeel.ShakeScale` 1 | Scale on a hit's screen shake and a wall break's. |
| `hit.pop-scale` | Presentation | 1 to 3 (0.05) | `HitFeel.PopScale` 1.45 (`Impact.StrikeScale`) | How big a damage number slams in; a crit keeps its ratio over it. |
| `hit.pop-hold` | Presentation | 0 to 3 (0.05) | `HitFeel.PopHoldScale` 1 | Scale on how long a slammed number holds before it drops. |
| `hit.multi-spacing` | Presentation | 0 to 3 (0.05) | `HitFeel.MultiHitSpacingScale` 1 | Scale on the gap between a multi-hit's strokes (hitfx.json Stagger) and a pip strip's studs. |
| `hit.gain.<kind>` | Presentation | 0 to 2 (0.05) | `HitFeel.<Kind>Gain` 1 | Gain on each kind's sound (the kill gain also drives the death cry, the weak gain the `battle.weak` ring). |
| `hit.weak-callout-scale` | Presentation | 0.5 to 2.5 (0.05) | `HitFeel.WeakCalloutScale` 1.3 | Scale on the "Weak!" callout's size (GG-T3404). |
| `hit.weak-callout-seconds` | Presentation | 0.3 to 2.5 s (0.05) | `HitFeel.WeakCalloutSeconds` 1 | How long "Weak!" stays up. It never holds the battle. |
| `reveal.flip-seconds` | Presentation | 0 to 2 s (0.05) | `HitFeel.RevealFlipSeconds` 0.5 | How long a foe's "?" takes to flip into its weak elements. The **Reveal** button plays it. |
| `reveal.chime-gain` | Presentation | 0 to 2 (0.05) | `HitFeel.RevealChimeGain` 1 | Gain on the flip's chime (`battle.reveal`). |
| `hit.wall-thickness` | Presentation | 24 to 56 px (1) | `HitFeel.WallThickness` 36 | Thickness of an armor wall on its tile's edge (a tile is 180). |
| `hit.shrapnel-size` | Presentation | 0.5 to 2.5 (0.05) | `HitFeel.ShrapnelScale` 1 | Scale on the plates a wall breaks into (`WallBurst`). |
| `hit.shrapnel-seconds` | Presentation | 0.3 to 2 s (0.05) | `HitFeel.ShrapnelSeconds` 0.95 | How long the shrapnel flies. It never holds the battle. |
| `hit.push-callout` | Presentation | 0 to 2 s (0.05) | `PushPincerTiming.CalloutSeconds` 0.25 (`Timing.Standard`) | How long the callout stands when a push drops a foe into a pincer (GG-T3388). |
| `hit.push-pause` | Presentation | 0 to 2 s (0.05) | `PushPincerTiming.PauseSeconds` 0.15 (`Timing.Quick`) | The breath held after it, before the chained pincer draws. Reduce Motion skips it. |
| `results.combo-reveal` | Presentation | 0 to 2 s (0.05) | `ComboBonusLine.RevealSeconds` 0.6 | Wait before the results screen's combo bonus line appears (GG-T3407). |
| `results.combo-count-up` | Presentation | 0 to 2 s (0.05) | `ComboBonusLine.CountUpSeconds` 0.5 | How long that line counts up. Reduce Motion shows the final numbers at once. |

The **Combo bonus** button plays that line under the readout, as the results screen does.

App EditMode `HitFeelTests` cover the dials' shipped values, their reach and the kind order.

The aura ribbons (`AuraRibbon`, GG-T3240) that a pincer's supporters and shards send have no room of their own yet. Set
these from any room's dial panel, then play a pincer with a supporter:

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `aura.width` | Presentation | 16 to 100 px (2) | `AuraRibbon.BandWidth` 46 | Width of the ribbon at its middle. |
| `aura.wave` | Presentation | 0 to 50 px (2) | `AuraRibbon.WaveSwing` 16 | How far its wave swings each side. 0 = straight. |
| `aura.opacity` | Presentation | 0.2 to 1 (0.02) | `AuraRibbon.BandOpacity` 0.78 | How solid it is. |
| `aura.step` | Presentation | 0.08 to 0.8 s (0.02) | `AuraRibbon.StepSeconds` 0.24 | Seconds a ribbon takes to arrive, when the next supporter starts. |
| `aura.pitch` | Presentation | 0 to 5 semitones (0.5) | `AuraRibbon.PitchSemitones` 2 | How far each supporter's charge sound climbs (14 at most in all). |

The hero page's loadout profiles (`ProfileTiming`, GG-T3397) have no room either. Set these from any room's dial panel, then
tap a profile on a hero's page (Heroes, then the hero):

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `profile.apply-pop` | Presentation | 0 to 1 s (0.05) | `ProfileTiming.ApplyPopSeconds` 0.2 | How long the applied profile's button pops. Reduce Motion skips it. |
| `profile.toast` | Presentation | 0.5 to 6 s (0.1) | `ProfileTiming.ToastSeconds` 1.8 | How long the toast stays up when nothing was left out. |
| `profile.toast-per-skip` | Presentation | 0 to 3 s (0.1) | `ProfileTiming.ToastPerSkipSeconds` 0.8 | What each thing left out adds to it. |

## Cast Lab

    python tools/scenario.py lab:cast

The cast cinematic (owner 2026-12-19: "casting tips the board flat, and the affected characters spawn as holographs out
of their actor tiles"). Every battle plays it: `cast.cinematic` ships at 1.

- **Kept (owner 2026-12-19).** "yes, keep cinematic its awesom! game changer!": it is a shipped part of casting, no
  longer a prototype to take out (GG-T3688).
- **What plays.** When a skill, spell or item resolves, the whole board tips back in real 3D and the camera flies one
  of the shots below. The caster and every unit it touched rise out of their tiles as holograms that resolve into the real characters before the ability goes off (GG-T3859; tiles with no part in it fade away), the caster
  first and each target `cast.stagger` later. Each hologram is the unit's own portrait, tinted toward the ability's
  colour, with scanlines, a thin-film band like ShardCrystal's and a bright seam at the rise line. The effect plays on
  them: a flash, sparkles drifting up each target, motes swirling round the caster and the cast's number over each
  target. Then the holograms sink, and the camera and the board ease back to the flat board. It runs about 1.7 s at the
  shipped dials (0.4 s in, `cast.hold` 0.9 s, 0.4 s out), and a tap anywhere skips it.
- **Shots (GG-T3688).** Each shot is a camera path (position, look-at, FOV and roll) over the beat, framed on the box
  round every involved unit's feet and head on the tipped board, so a far target is never small or off screen. The
  camera's pose is blended from the flat pose (the one that frames the live board exactly) to the shot's path and back
  with a smoothstep weight, so every shot starts and ends on the flat board with no jump.

  | Shot | Move | Played for |
  | --- | --- | --- |
  | Push-in | From over the caster's shoulder, pushing toward the first target. | One foe; an ally sometimes |
  | Arc | A swing of `cast.orbit` degrees round the action's centre. | The second shot of every shape |
  | Crane | Climbs from low to high and pulls back over the whole area. | An area or several targets |
  | Low orbit | Low and slow round the caster. | Self casts, one ally, an item's second shot |
  | Snap zoom | A quick FOV punch in on the item's user, then a slow drift. | Items |
  | Dutch tilt | A camera roll of `cast.dutch` degrees added to any shot. | About one cast in three |

  The shot rotates through its shape's list by a hash of the battle seed, the actions taken and the caster, so a
  replay picks the same shot and one ability does not always look alike. The orbit's direction and the Dutch tilt come
  from the same hash.
- **Numbers.** The cast's damage and heal events are already resolved later in the action's event list. The cinematic
  sums them per target (the caster's own hits and heals on the units it touched, up to the next action, cast, pincer
  or attack) and shows them over the holograms. Those events then play without their own floating number, so none
  shows twice; their HP bars, sounds and feed lines still play.
- **Crowding.** With more than three figures, every target stands at 0.78 of the usual height and the numbers are
  smaller and alternate rows. The caster stands 1.1 times taller, rises first and draws on top.
- **Capture.** The cast's marks and its ghost are cleared, then one frame passes for the panel to repaint before the
  screen is captured, so the tipped board shows no leftover targeting ring.
- **Length.** With `cast.windup-skip` at 1, a cast that plays the cinematic skips the caster's portrait cut-in, so a
  cast is not much longer with the cinematic than without it.
- **How (`App/Battle/CastCinematic.cs`, `Resources/Shaders/CastHologram.shader`).** The board is UI Toolkit, so at the
  end of a frame the screen is captured into a texture (`ScreenCapture.CaptureScreenshotIntoRenderTexture`). The
  board's rectangle of that capture goes on a quad in a small 3D rig far off on layer 27. A perspective camera
  (30 degree FOV) frames the quad exactly where the board sits on screen, so the first frame matches the live board.
  The quad then rotates about its horizontal axis. Each hologram is an upright billboard turned to the camera, with its
  feet on its tile's 3D point on the tipped plane. The camera renders into a screen-sized texture, which one overlay
  element shows over the whole panel while the real board is hidden. The overlay also holds the numbers and sparkles,
  placed at the figures' projected points. The last frame is the flat board with no holograms, rendered once before
  the live board comes back. The tipped board is a still picture of the frame before the cast, which is right for a
  beat that pauses play.
- **Pillars.** It plays inside the battle's playback coroutine, like the caster cut-in, so the battle waits on it like
  any other beat. A tap skips it, and automation (`Tween.Instant`) never sees it. Under Reduce Motion there is no tip,
  no rise and no camera move: the holograms fade in flat over their tiles for the beat, then fade out.
- **The room.** A Cleric, a Red Mage, a Fighter and a wolf face two frogs. The first row plays Heal (the Cleric heals
  the wolf, +20, the owner's sketch), Fire (the Mage hits both frogs), Rally (a Fighter skill on itself and the wolf),
  Potion (an item on the Fighter), Bolt (the Mage hits one frog) and Mass Heal (the Cleric heals all four heroes). The
  second row picks the shot (Auto, or one shot forced) and replays the selected cast; Dutch cycles the tilt through
  auto, on and off. A board tap replays the selected cast. The room always plays the cinematic. Its readout names the
  shot and says whether battles play it too.
- **Words.** The cinematic shows no words, only the numbers. The room's buttons and readout are dev text, English only,
  and never ship.

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `cast.cinematic` | Presentation | 0 to 1 (1) | `CastCinematic.Enabled` 1 | 1 plays the cinematic on every skill, spell and item in battle; 0 turns it off. |
| `cast.tip` | Presentation | 0 to 80 (1) | `CastCinematic.TipDegrees` 58 | Degrees the board tips back from facing the player. |
| `cast.hold` | Presentation | 0.2 to 2 (0.05) | `CastCinematic.HoldSeconds` 0.9 | Seconds the shot holds on the figures between the camera's move in and its move out. |
| `cast.shot` | Presentation | 0 to 5 (1) | `CastCinematic.ShotChoice` 0 | 0 picks the shot from the cast's shape; 1 push-in, 2 arc, 3 crane, 4 low orbit, 5 snap zoom forces one. |
| `cast.zoom` | Presentation | 0.5 to 2 (0.05) | `CastCinematic.ZoomStrength` 1 | How close the shot frames its units: 1 fits them all with a margin, higher is closer. |
| `cast.orbit` | Presentation | 0 to 90 (1) | `CastCinematic.OrbitDegrees` 40 | Degrees the arc and low orbit swing round the action. |
| `cast.stagger` | Presentation | 0 to 0.15 (0.01) | `CastCinematic.RiseStagger` 0.07 | Seconds between one hologram's rise and the next (capped at 0.3 s in all). |
| `cast.dutch` | Presentation | 0 to 20 (1) | `CastCinematic.DutchDegrees` 8 | Degrees of roll on a Dutch-tilted shot; 0 never tilts. |
| `cast.floor-fade` | Presentation | 0 to 1 (0.05) | `CastCinematic.FloorFade` 1 | How much of the floor and grid fades out as the board tips back, returning as it tips up; unit tiles stay. |
| `cast.windup-skip` | Presentation | 0 to 1 (1) | `CastCinematic.WindUpSkip` 1 | 1 skips the caster's portrait cut-in when the cinematic plays; 0 plays both. |

## Prop Lab

    python tools/scenario.py lab:prop

Low-poly props for the cast cinematic (owner 2026-12-19: "now that it has some 3d elements might needs some simple low
poly models for daggers and shurikens and clouds and stuff like that to augment the effect of the ability"). They are
built for the cinematic to call; the per-ability cinematic spec (GG-T3689) names which prop and motion each ability uses.

- **Props (`App/Battle/Cinematic/CastProps.cs`).** Every mesh is built in code, with no imported models: flat-shaded,
  about 12 to 250 triangles, centred on its bounds, its longest side a set size in board tiles (a tile is 1 unit; a
  dagger is 0.6, a sword 0.95, a cloud 0.9). A blade or shaft points up +Y and a flat prop faces -Z. Vertex colours
  give each prop its own dark and light parts (a darker grip, a brighter potion), and the material gives the tint.
  `CastProps.Build(id)` makes a new mesh, `Shared(id)` keeps one per id, `Spawn(id, parent, material, layer, tile)`
  makes the object and `NewMaterial(tint)` its material. `CastProps.Ids` lists them all: `dagger`, `sword`,
  `shuriken`, `arrow`, `axe`, `hammer`, `spear`, `cloud`, `flame`, `bolt`, `ice`, `rock`, `leaf`, `droplet`, `wave`,
  `orb`, `shield`, `potion`, `star`, `sparkle`, `skull`, `feather`, `note`, `chain`, `gear`,
  `fist`, `boot`, `claw`, `bomb`, `net`, `trap`, `parcel`, `coin`, `crystal`, `thorn`, `lantern`, `bell`, `heart`,
  `eye`, `hook`, `scythe`, `banner`, `mask`, `hourglass`, `bullet`, `snowflake`, `book`, `wing`, `paw`, `card`. The
  list equals `CastEffectSheet.Props` in Core, id for id (`CastPropsTests`).
- **Material (`Resources/Shaders/CastProp.shader`).** One unlit URP pass in the CastHologram look: the tint times the
  vertex colour, lit by a light fixed to the camera's upper left on the face normal (taken from screen derivatives, so
  every facet reads whatever the mesh's winding), a fresnel rim of `prop.rim`, CastHologram's scanlines and flicker,
  a `_Flash` wash and an `_Alpha` fade. It depth-tests against other props, so a prop hides its own far side.
- **Motions (`App/Battle/Cinematic/PropMotion.cs`).** `PropMotion.Evaluate` gives a prop's pose from its share of the
  run, the from and to points, its place in a volley and a seed. It is a pure function, so a replay plays alike;
  `Run` plays it on the tween clock and jumps to the end under `Tween.Instant`. Distances are in tiles times a `tile`
  size, so a motion reads alike in this room and in the cinematic's rig.

  | Motion | What it does |
  | --- | --- |
  | `fly-to` | From to to on an arc `prop.arc` tiles high, spinning end over end; fades as it lands. |
  | `orbit` | Circles to at from's distance, a volley spaced round the ring. |
  | `rain` | Falls onto to from above (from, or 3 tiles over to), a volley scattered and staggered. |
  | `burst` | Flies outward from from, as far as to, a volley spread round it. |
  | `hover-bob` | Glides from from to to and bobs there, turning slowly. |
  | `rise` | Rises from from (or a tile under to) to to, growing in and fading out. |
  | `slam` | Lifts high over to and tips back, then drops onto to and squashes. |

- **The room.** A square grid of every prop, as many tiles a side as they need (8 for 50), each spinning on
  its own tile in a tint of its own, rendered by a small
  rig far off on layer 27 into a texture over the board. A tap on a tile picks that prop. Each motion button plays the
  motion with the picked prop on a tilted stage, over and over, so the dials can be turned while it plays (a volley
  motion flies several). Grid goes back. The readout names the prop, its triangle count and size, the motion and the
  dials. Dev text, English only, never shipped. A `prop.scale` change shows on the grid after Reset.

| Dial | Kind | Range (step) | Shipped | Drives |
| --- | --- | --- | --- | --- |
| `prop.scale` | Presentation | 0.25 to 3 (0.05) | `CastProps.PropScale` 1 | Scale on every prop's size. |
| `prop.rim` | Presentation | 0 to 3 (0.05) | `CastProps.RimStrength` 1 | Strength of a prop's fresnel rim; 0 is none. |
| `prop.spin` | Presentation | 0 to 1800 (30) | `PropMotion.SpinDegrees` 720 | Degrees a second a spinning prop turns. |
| `prop.fly` | Presentation | 0.1 to 3 (0.05) | `PropMotion.FlySeconds` 0.6 | Seconds a motion runs when the cast names no time. |
| `prop.arc` | Presentation | 0 to 3 (0.05) | `PropMotion.ArcTiles` 0.6 | Tiles a fly-to arcs up at its middle. |

## Ticking "tuned in lab, owner signed off"

A feel task's acceptance box "tuned in lab, owner signed off" is ticked like this:

1. The agent lands the room and the dials, with their shipped values as the defaults.
2. The owner opens the room (`python tools/scenario.py lab:<room>`), plays it and turns the dials until it feels
   right, then taps **Copy values**.
3. The pasted values go over the constants in one commit naming the task. Each tuned line from the snippet becomes
   the constant's new value, so the snippet then reads `(shipped)` throughout.
4. A ticket note records the values and the device they were tuned on, for example
   `tickets ticket note GG-Txxxx "tuned in lab:hit on Pixel 8: LabTiming.ResponseFlashSeconds = 0.2f; ..."`.
   The box is ticked only when that note is there and the owner said it feels right.

An agent never ticks the box on its own judgment. The lab only gives the owner the room to decide in.

## Tests

`App/Tests/EditMode/FeelDialsTests.cs` checks that every dial is well formed, that values clamp and snap, that an
untuned or switched-off dial falls back to the shipped constant, that Core dials reach `BattleConfig` only between
`ApplyCore` and `RestoreCore`, and the shape of the Copy values snippet. The tests swap in a `MemoryFeelDialStore`,
so they never touch the device's prefs.
