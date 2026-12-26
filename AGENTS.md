# Convergence.Game — agent entrypoint

Read the shared protocol at ..\mindattic-agent-standard\AGENTS.md, then this file, then docs/BIBLE.md.

## What this is
Convergence: Fall of Somnolith (paid; the free demo is Convergence: Prologue), the first Convergence game ("GridGame" was the codename, retired by
epic GG-T2198; the game lives in `Assets/Convergence/`, moved from `Assets/GridGame/` by GG-T2257; the repo was GridGame.Unity until
GG-T2258; the GG ticket prefix is unchanged).
A clean rebuild of GridGame2026 (Terra Battle pincer combat + Grandia II timeline + FF-style camp).
D:\Projects\MindAttic\GridGame2026 is the frozen design reference — read it, never edit it.

## Laws (do not break)
1. **Core is pure C#.** `Assets/Convergence/Core` and `Assets/Convergence/Meta` have `noEngineReferences`; no `UnityEngine`.
   The battle changes only through `BattleEngine.Apply(command) → events`. Presentation never mutates state.
2. **Content is data.** Classes, abilities, buffs, items, recipes, drops, stages, campaign live in
   `Assets/Convergence/Resources/Content/*.json` and must pass `ContentLoader.Validate`.
3. **No editor work.** One empty scene; `GameApp` builds everything in code (UI Toolkit + `Theme.uss`).
   No prefabs, no Inspector wiring, never ask the owner to click around in the Unity Editor.
4. **Done = verified by play, not asserted.** Before claiming anything works:
   - `pwsh tools/test.ps1` (dotnet rules/meta/catalog/soak tests + glyph check) — green.
   - `pwsh tools/build.ps1` then `python tools/harness.py smoke|sweep|campaign` and LOOK at the screenshots
     in `artifacts/`. Unity batchmode needs the Editor closed — ask the owner to quit it, never kill it.
5. **Every effect plays out over time** (no single-frame swaps) and **every event has a sound**.
6. **The bible is the brief.** Gameplay changes update docs/BIBLE.md (+ docs/AMENDMENTS.md for deviations)
   and docs/USER_STORIES.md statuses. If a request contradicts the bible, say so and ask.
7. Commit at verified milestones only; end messages with the session attribution lines.
8. **New UI ships tipped** (BIBLE §8 item 8, GG-T2770). Every icon, stat, badge, gauge, resource or keyword shown to the
   player gets `Ui.TapTip` (tap, or long-press where the tap acts; never hover). A deliberate exception uses
   `Ui.NoTip(el, reason)` and a line in docs/TAPTIP_AUDIT.md. Gate: `python tools/harness.py taptip` exits 1 on any gap.

## Map
- `Core/Battle/BattleRunner*.cs` — the rules (setup, movement/pincers, abilities, timeline, enemy turns)
- `Core/Battle/BattleConfig.cs` — every tuning number
- `Core/Bot/HeroBot.cs` — bot player (soak tests, autoplay, hints); `Meta/CampRoutine.cs` — bot camp manager
- `App/Battle/BattleScreen.<Concern>.cs` — one partial class: HUD, drag input, event playback
  (`BattleScreen.Playback.<Family>.cs`)
- `App/Screens/<Area>/<Name>Screen.cs` — one screen per file (FrontDoor, Hub, Camp, Heroes, Items, Summon, Story,
  Settings); `App/UI/Ui.cs` — widget kit
- `Meta/` — save and camp services by domain (`Meta/Economy/`, `Meta/Heroes/`, `Meta/Save/`);
  `Core/Content/Models/` and `Core/Content/Validation/` — content definitions and load-time checks
- docs/CODE_STYLE.md — 1200-line cap and one screen per file, checked by `python tools/polish_lint.py --size`
- `App/Automation/AutomationServer.cs` — dev-build HTTP control (tap/drag/screenshot/state/layout)
- `tools/` — test, build, harness, asset and glyph checks (the art/audio/content authoring scripts and the thumbnail
  framer live in the sibling Convergence.Studio repo, GG-T579)

## Showing the owner something
The owner never plays to a point. Turn their words ("show me the first boss", "the Summon screen") into a scenario:
pick a preset or write a spec (every field optional; fill each gap yourself), then run
`python tools/scenario.py <preset|target> [--spec file.json] --device iphone17pro [--replace] [--build]`.
It launches a detached player on a throwaway "Scenario" profile at that device's size and safe area, leaves the window
open and adds a screenshot to a preview set. Say in one line what was set up. One game instance at a time (--replace).
- Presets (`tools/scenarios/*.json`): `region-list` (Green Valley's list at its third entry), `camp-earned` (the same list, camped with 2 Camp Kits), `camp-checkpoint` (Green Valley camped at a camp placed after its second stage, its checkpoint, with another camp after the first), `wipe-ready` (on Green Valley's road, its checkpoint a camp after the first stage, the Knight and Cleric truly wounded, 2 Well Rested stages left), `settlement-hub` (camped at a scenario settlement placed after Green Valley's fourth stage, its Inn and Forge restock: the hub's camp-settlement section), `request-hero` (the Paladin met in Green Valley's first stage as a neutral ally with a Trust bar), `first-boss`, `final-boss`, `camp-midgame`, `summon`, `caravan`,
  `potion-equipped` (a Healing Potion on the Knight's bar: Abilities > Consumables in battle), `potion-equipped-open-at-consumables` (the same, landed with that sheet open), `enchantress` (just past The Arkgrave I, the Enchantress joined, an Arcane Dust and 2 Frog Glands in the bag, landed on her vendor page: the guided first rune), `moors-quest-ready` (Slime in the Cellar ready and Wolves at the Wells under way, landed on Green Valley's list), the Heroes pages `heroes`, `hero-page`, `hero-equipment`, `hero-slot`, `hero-item`, `hero-abilities`, `hero-status`, and per region `<theme>-start` / `<theme>-boss` (greenvalley, lanternroad, desert, swamp, cave, still,
  cityruins, cathedral, bloom, greenvalley2, cityruins2, swamp2, desert2, cave2, morrowsshadow).
- Spec fields (`Assets/Convergence/App/Dev/Scenario.cs`): `target` (first-boss, boss:N, boss:<class>, final-boss,
  stage:<id>, region:<theme>[:<entry>] (that region's list scrolled to the entry, a stage id or entry key, every stage before it cleared), screen:<id> (`screen:region:<theme>` is the list as the save stands; `screen:settlement:<id>` the camped hub at that Settlement entry), camp (the default)), `party`, `level`, `progress`, `gear`, `caravan`, `gold`, `food`,
  `camped` (the party sits at camp instead of on the road), `campSupplies` (Camp Kits held), `carriedMana100s` (hundreds of mana points), `allFeatures`, `consumables` (class → item → count, on the bar), `settings`, `quests` (quest id → taken, ready, done or a count), `requests` (request heroes and where each stands: notmet, met, held or joined), `settlements` (shots-only settlements put in after an entry: id, after, name, inn, npcs, questGivers, restock; keep a stage of the same region after it), `fullStage`,
  `realLaunch`, `open` (a state opened on the landed screen with no taps: `abilities:consumables`,
  `abilities:spells/fire` by breadcrumb names, `info`; add more in `ScenarioLander.Openers`).

## Owner walkthrough notes
With Developer options on (`Convergence.App.Dev.DevOptions.Enabled`), the game shows a small Note button in the top-left corner and a
Note row in the battle pause menu. It captures a screenshot, takes a comment and saves
`persistentDataPath/feedback/<timestamp>/shot.png` + `note.json` (comment, screen, battle stage/wave/units, build, device, time).
`python tools/import_feedback.py [--dir <path>] [--dry-run]` files each new note as a Convergence.Game fix ticket (part-of GG-T1937,
approved, screenshot attached and linked in a ticket note) and writes `imported.txt` in the folder so it is never filed twice.
Default folder: `%USERPROFILE%\AppData\LocalLow\MindAttic\Convergence\feedback` (the GridGame folder before GG-T2249). From Android:
`adb pull /sdcard/Android/data/com.mindattic.convergence/files/feedback ./feedback-android`, then `--dir ./feedback-android`.
