# Technology

> The architecture, the data, saves, tools, telemetry, tests and performance budgets.
>
> Part of the [game design document](../GDD.md).

## Architecture

The game is built with Unity 7 (`7000.0.0b1`, `ProjectSettings/ProjectVersion.txt`), the Universal Render Pipeline and
UI Toolkit. It is four assemblies under `Assets/Convergence/`. A reference only points down the list.

| Assembly | Folder | Holds | Unity | References |
|---|---|---|---|---|
| `Convergence.Core` | `Core/` | battle rules, bot, content types, loaders, validators, world time and weather | none (`noEngineReferences`) | `Unity.Shared.Core` |
| `Convergence.Meta` | `Meta/` | save model, progression, economy, quests, road, wallet, cloud-save decisions, release switches | none (`noEngineReferences`) | Core |
| `Convergence.App` | `App/` | boot, screens, battle view, audio, saving to disk, dev tools, automation | yes | Core, Meta, Input System, `MindAttic.Media.Capture`, `MindAttic.Telemetry`, Unity.Shared, Unity Purchasing |
| `Convergence.Editor` | `Editor/` | build, import rules, iOS and Android post-build steps | editor | all three, URP |

Core and Meta also build with plain `dotnet` (`Tests/Convergence.Core/`), so tests and the balance simulator run
without Unity.

The laws that shape the code:

- The battle changes only through `BattleEngine.Apply(state, command)`, which returns events. Presentation reads state
  and plays events. It never writes state.
- Content is data (below). Code never needs a change to add a record of an existing kind.
- There is no editor work: one empty scene, and the code builds everything. No prefabs are wired by hand and nothing is
  set in the Inspector.
- Every effect plays out over time and every event has a sound.
- Engine code (Core, Meta, App) does not spell a title's ids, regions or world names as literals; it reads them from
  data ([ENGINE.md](../ENGINE.md)). `python tools/engine_boundary.py --check` flags any literal that
  `tools/engine_boundary_baseline.json` does not already accept.

**Code layout.** No `.cs` file is over 1200 lines and each `GameScreen` subclass has its own file
(`python tools/polish_lint.py --size`, [CODE_STYLE.md](../CODE_STYLE.md)). `BattleScreen` and `BattleRunner` are partial
classes, one file per concern. Meta services are grouped in `Meta/Economy/`, `Meta/Heroes/` and `Meta/Save/`.

**Third-party code.** The in-house packages `com.mindattic.media.capture`, `com.mindattic.telemetry` and
`com.mindattic.unity.shared` are `file:` references to sibling checkouts (`Packages/manifest.json`).

**Engine and titles.** A title is content, text, art, audio, `products.json` and storylines. The engine is everything
else. The engine version is the one line in `Assets/Convergence/engine-version.txt`; bump it in the commit that changes
the engine. It stays in this repo until a second title starts, then moves to its own Unity package pinned by git tag.

## The battle engine

`Core/Battle/BattleEngine.cs` is the front door; `BattleRunner.*.cs` holds the rules. The rules of play are chapters
[3](03-battle-board.md) and [4](04-battle-actions.md).

- `BattleEngine.Create(content, setup, events)` builds a `BattleState` from a `BattleSetup` (stage, party, level,
  difficulty, seed).
- `BattleEngine.Apply(state, command)` resolves one player command, advances the clock, runs every enemy and cast that
  arrives, and returns the ordered event list.
- A battle is deterministic for a given content, setup, seed and command sequence.

| Command | Is |
|---|---|
| `MoveCommand` | a hero's slide: the path of one-tile steps, time left, seconds held |
| `UseSlotCommand` | a bar slot: ability or item, with one pick or a list of picks |
| `ForfeitTurnForAbilityCurrencyCommand` | Guard |
| `TalkCommand` | talk to a recruitable unit |
| `OrderCommand` | a Commander order; no time passes |
| `TutorialSceneCommand` | set up a tutorial lesson; refused outside the tutorial; no time passes |
| `DevCheatCommand` | a developer cheat; no time passes |

`Apply` refuses, in this order, with an `AbilityRefusedEvent`: the battle is over (`battle-over`); the hero belongs to
another seat (`not-your-hero`); then, after the no-time commands, it is another hero's turn (`not-this-heros-turn`), the
hero already acted this window (`already-acted`), or the action does not fit the time left (`too-little-time`).

- **Randomness.** Every roll uses `Core/Util/Rng.cs` (xoshiro128**, seeded). It can be cloned.
- **Previews** clone the whole `BattleState` and run the real rules on the copy.
- **Replay.** `CommandCodec` turns a command into JSON and back. `BattleRecorder` writes the setup, seed and every turn.
  The App saves each battle's record to `persistentDataPath/battle-records/` and keeps the newest 50.
- **Tuning** numbers that are not content are constants in `Core/Battle/BattleConfig.cs`.
- **Bot.** `Core/Bot/HeroBot.cs` plays battles (autoplay, hints, soaks, simulator). `Meta/CampRoutine.cs` manages camp.
- **Tile safety.** `BattleEngine.StrictTiles` makes two things on one tile throw. Tests turn it on; the shipped game
  repairs the board instead.

## Content data

All content is JSON in `Assets/Convergence/Resources/Content/`. `ContentLoader.Load` takes a function that returns a
file's text, so the game reads Resources and the tests read disk.

| Files | Hold |
|---|---|
| `classes`, `abilities`, `passives`, `buffs`, `duos`, `orders`, `mercenaries`, `breeds`, `families`, `factions` | who fights and what they do |
| `items`, `recipes`, `droptables`, `pickups`, `enchants`, `armorenchants`, `armorsets`, `weapons`, `meals` | things |
| `stages`, `battles/`, `encounters`, `traps`, `regionrules`, `bounties` | fights and places |
| `campaign`, `storylines/`, `quests`, `requests`, `dialogues`, `settlements`, `roadspots`, `codex`, `glossary` | the journey |
| `caravan`, `offers`, `banners`, `seasons`, `products` | camp, store, products |
| `elements`, `attacktypes`, `hitfx`, `vfx`, `vfxstyle`, `cinematics`, `sky`, `backdroplayers` | element table, look and effects |
| `Text/` | every word a player reads as story (next section) |

Loading rules:

- An unknown field in a content file is an error (`MissingMemberHandling.Error`).
- `{Token}` lore names are filled into the text as each file is read, so technical ids stay in code and data.
- A wave may name an encounter group or list its own enemies, not both.
- `ContentLoader.Validate` returns a list of problems. The game logs each as `[Content] ...` and carries on, so content
  is correct only when that list is empty. The tests check it.

The catalogues in [catalog/](catalog/) list the records.

## Text pipeline

Gameplay lives in this repo. Story lives in Prose (universe `gridgame`). This repo never authors story
([PROSE.md](../PROSE.md)).

1. `tools/prose_map.py` turns content into entities and pushes them to Prose.
2. The text is written in Prose. Only the owner approves and publishes it; agents draft.
3. Every build first runs `tools/prose-sync.ps1`: it pulls published texts and `tools/prose_apply.py` writes them into
   `Content/Text/<kind>.json`. With the Hub offline the build warns and uses the committed texts. `-SkipProse` skips it.
4. `Core/Content/ProseText.cs` joins each text to its record by key when content loads.

| Kind | File | Kind | File |
|---|---|---|---|
| conversation | `conversations.json` | quest | `quests.json` |
| crawl | `crawls.json` | bark | `barks.json` |
| description | `descriptions.json` | glossary | `glossary.json` |

- A key with no text shows `(missing text: <key>)` on screen; it never crashes.
- Story fields are not allowed in gameplay JSON (`ProseText.NarrativeFields`; `python tools/prose_text.py check`).
- Conversations are authored as `Data/Dialogue/<id>.tree` and converted by `tools/dialogue_tree.py`
  (`compile`, `decompile`, `lint`).
- Interface labels are read through `UiText`; story text is never hard-coded.

## Saves and profiles

Everything is under Unity's `persistentDataPath`. Each product has its own, so the Prologue and the full game never
share files.

| Path | Holds |
|---|---|
| `Profiles/<Name>/settings.json` | that player's settings |
| `Profiles/<Name>/Saves/slot1.json` to `slot3.json` | three save slots |
| `Profiles/.account/` | the account wallet |
| `Diagnostics/errors.jsonl` | C# exceptions |
| `battle-records/`, `feedback/`, `Telemetry/` | battle records, owner notes, dev telemetry |

**Writing a slot** (`App/Services/SaveStore.cs`): write `slotN.json.tmp`, flush to disk, replace the slot file, and keep
the previous file as `slotN.json.bak`. A failed write returns false and the game says "Couldn't save!".

**Loading a slot:** if the file is missing or unreadable, load the `.bak` and put it back, keeping the bad file as
`.corrupt`. An I/O error or a save of another version leaves every file alone. A save that parses but cannot be synced
is also copied to `.unsynced`.

**Version.** `SaveData.CurrentVersion` is 1. `SaveSync` refuses any other version. It null-fills every collection, syncs
with content (retired abilities and cut heroes are converted or dropped) and ignores unknown fields. Before release a
build may refuse old saves; after release every change ships a migration, so no player loses a save.

A save holds the campaign, not a battle board. Closing the app during a battle returns to the last save.

**Transfer code.** `GGS1.<checksum>.<payload>`: the slot's compact JSON, gzipped and base64 encoded; the checksum is the
first 8 hex digits of the JSON's SHA-256. It catches damaged pastes; it is not tamper protection.

**Cloud save** (`Meta/CloudSave.cs`): one snapshot per slot named `<profile>-slotN`, holding a transfer code. Uploads are
at most one a minute, plus one on pause or quit. A cloud copy within 5 seconds of the local save is the same save. A
newer cloud copy is offered to the player and never merged. The Play Games and iCloud backends stay inactive until the
owner's console steps ([chapter 14](14-release.md#owner-steps)).

**Erasing.** Settings > Data > Delete all game data removes every profile, slot, setting, the wallet and the cloud
copies.

## Screens and rendering

- `GameApp` starts after the empty scene loads. It makes the camera, loads content and builds one UI Toolkit panel
  (`Resources/UI/ConvergenceTheme.tss`, `Theme.uss`).
- The design size is 1170 x 2532, portrait, scaled with the screen. The stage grows up to 1424 wide or 3000 tall to fill
  the device. Outside those shapes it is letterboxed inside the fog. Screens keep out of the safe-area insets.
- A screen is a `GameScreen` (`App/UI/ScreenRouter.cs`) with an `Id` and a `Build` method. It may set `Music`,
  `ShowsNav` and `HoldsScreenArt`, and handle `Tick`, `OnBack` and `OnAppSuspended`. `ScreenRouter` mounts it.
- Shared widgets are in `App/UI/Ui.cs` and `App/UI/Kit/`. Single-line text that does not fit scrolls (`Marquee`); it
  never wraps or cuts.
- Icons, badges, gauges and keywords have a tap tip (`Ui.TapTip`).
- Typing uses the in-game keyboard, never the operating system's.
- Cast cinematics and 3D props draw with the shaders in `Resources/Shaders/`. The Somnolith and sky are title art.

Screens themselves are [chapter 10](10-interface.md); effects are [chapter 11](11-art-and-effects.md).

## Developer tools

**Access rules.**

- A development player defines `CONVERGENCE_DEV`. Automation, scenarios, lab rooms and audits compile only there and in
  the editor.
- In a release player every launch flag (`-allfeatures`, `-saveRoot`, `-automation` and the rest) is ignored unless
  `-enableDebugOptions` is also given.
- Settings > Developer appears after seven taps on the version line. It is compiled out of every release
  build (`CONVERGENCE_STORE`: Android, iOS, Windows and WebGL).

**Settings > Developer** has the Cheats switch, the Perf HUD, the component gallery and, with Cheats on, grants on the
loaded save (gold, items, stages, stations, levels, Shards, story).

**Lab rooms** (`lab:<room>`, [FEEL_LAB.md](../FEEL_LAB.md)): `empty`, `hit`, `turn`, `cast`, `prop`. They need Developer
options on or a scenario launch.

**Developer Scene** (`lab:effect:<abilityId>`, Settings > Developer > Developer Scene) plays one ability's effect alone;
`tools/effects.py` films them. It is described in [chapter 11](11-art-and-effects.md#developer-scene). It is being
built: the code and the tool hold only their design ([build list](15-build-list.md)).

| Tool | Does |
|---|---|
| `python tools/scenario.py <preset or target>` | opens the game at a spot, on a throwaway profile, at a device size |
| `tools/build.ps1`, `tools/run.ps1` | build; deploy the local copy |
| `python tools/harness.py <mode>` | drives a dev player: smoke, sweep, aspects, perf, insets, taptip and more |
| `python tools/uicheck.py` | asserts UI behaviour in a dev player |
| `python tools/import_feedback.py` | files the owner's in-game notes as tickets |
| `tools/upkeep.ps1` | nightly check of packages, vulnerabilities, obsolete APIs and untested names; files tickets; runs no tests ([UPKEEP.md](../UPKEEP.md)) |
| `python tools/signoff.py` | asset sign-off ([chapter 14](14-release.md#asset-signoff)) |
| `python tools/gdd_catalog.py` | writes the catalogues from content |

Asset authoring tools are in the sibling repo `Convergence.Studio`. Licensed sound and music are in the private
`MindAttic.Assets` repo; `tools/private-assets.ps1` copies them into a git-ignored part of `Resources/Audio` before a
build.

## Telemetry and balance

Telemetry decides balance. Nothing is recorded in a release player.

- **Where.** Editor, development and playtest players and the simulator write MindAttic.Telemetry sessions, one NDJSON
  file each. Meta writes through `IBalanceLog` (`Meta/BalanceLog.cs`), a null sink by default.
- **Events.** `gold.earned`, `gold.spent`, `xp.earned`, `level.up`, `stage.result`, `shop.purchase`, `craft`,
  `summon`, `camp.rest`, `wipe`. Fields and session tags are in [BALANCE_DATA.md](../BALANCE_DATA.md). Gold is summed
  only from `gold.earned` and `gold.spent`.
- **Privacy.** Events carry content ids, never names the player typed.
- **Simulate.** `Tests/BalanceSim` plays a fresh save with `HeroBot` and `CampRoutine`, seeded, with `--profile
  casual|steady|greedy`, `--difficulty 0..10`, `--storyline cdos|cdos-demo` and `--overrides`.
- **Report.** `python tools/balance_report.py` compares sessions with [BALANCE_TARGETS.md](../BALANCE_TARGETS.md).
- **Fit.** `python tools/balance_fit.py` searches multipliers and writes a proposal. It changes no content.
- **Balance is fitted with purchases off**, at difficulty 10, the default.

## Tests

Verification during development is a build only. Tests run when the owner asks.

| Command | Covers |
|---|---|
| `pwsh tools/test.ps1` | `dotnet test Tests/Core.Tests` (rules, Meta, content, bot), glyph, asset, kit-icon and design-token checks, then the App edit-mode tests in Unity |
| `pwsh tools/test.ps1 -SkipApp` | without the edit-mode tests, so without Unity |
| `pwsh tools/test.ps1 -Compile` | plus a Unity compile check |
| `pwsh tools/test.ps1 -Ui` | plus a player build and `tools/uicheck.py` |
| `tools/nightly.ps1` | suite, checks, lint, balance and an endless run, into `artifacts/nightly/<date>/` |
| `python -I tools/test_gaps.py` | static list of public names no test mentions ([TEST_GAPS.md](../TEST_GAPS.md)); runs nothing |

Edit-mode tests in `App/Tests/EditMode/` cover the App assembly; `tools/test.ps1` runs them in Unity with the Editor closed.

## Performance budgets

The baseline phones are the iPhone 15 Pro and the Galaxy S23 (`tools/devices.json`).

| Budget | Ceiling |
|---|---|
| Frame rate, battle and list scroll | 60 fps (average 59 or more, 95th percentile frame 16.7 ms or less) |
| UI Toolkit update per frame, 95th percentile | under 8 ms |
| Garbage per frame in battle or scroll | 1 KB or less |
| Texture memory | 512 MB |
| Unity allocated memory | 1 GB |
| Managed heap | 128 MB |
| Cold start to the first screen past the splash | 5 s |
| Android base module | 190 MB (`tools/release.ps1`; Play's cap is 200 MB) |

`python tools/harness.py perf --device <device>` measures against `PERF_BUDGET` and writes
`docs/perf/records/<date>-<device>.json`. A record from a Windows player is a proxy, not a phone result.

How the game keeps inside them:

- The frame rate setting is 60 or 120. 120 shows only on displays that can draw it.
- A menu that has not moved for 2 s draws about 15 frames a second (`IdleFrameRate`). Battles never idle.
- When the phone reports heat, the cap drops to 30 and effects to half; the player's settings return after 30 s cool
  (`ThermalStepDown`).
- Heavy textures of a replaced screen are unloaded (`TextureResidency`).
- A screen rebuilds only when it changes, never every frame.
