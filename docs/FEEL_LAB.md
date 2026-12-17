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

Planned: Hit Lab (GG-T3349), Turn Lab (GG-T3351), Grid Lab (GG-T3381) and Reveal Lab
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
  Momentum constants (`AbilityCurrencySegments`, `WeakHitCharge` and the rest) are `const` today. Turn one into a
  `static` field in the ticket that first tunes it (the Turn Lab), as GG-T306 did for the pushback numbers.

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
