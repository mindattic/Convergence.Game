# The Convergence engine and its titles

Status: **policy** (GG-T3104, 2026-12-17). Docs only: nothing here moves a file yet. The static scan that keeps title
literals out of engine code is GG-T3105 (`tools/engine_boundary.py`, `docs/ENGINE_COUPLING.md`).

Owner, 2026-12-15: Fall of Somnolith is the first of a series of Convergence games on one engine. Each game is
**siloed**: mechanics move forward into the next game, never back into a shipped one, so each title pins its own engine
version. This doc says what the engine is, what a title is, how the engine is versioned and shared, what a shipped title
may still receive, and who owns the save format. Each rule carries its *why*.

## 1. What is engine

The engine is the code and the presentation kit every Convergence title runs on:

| Part | Where | Notes |
|---|---|---|
| Core | `Assets/Convergence/Core/` (`Convergence.Core.asmdef`) | Rules, battle, AI, content types, loaders and validators (`ContentLoader`, `ContentDb`, `Storylines`, `ProseText`). `noEngineReferences`: no Unity. |
| Meta | `Assets/Convergence/Meta/` (`Convergence.Meta.asmdef`) | Progression, economy, save model (`SaveData`, `SaveSync`), wallet. No Unity. |
| App | `Assets/Convergence/App/` (`Convergence.App.asmdef`) | Boot, screens, battle view, services (`SaveStore`, audio, input), dev tools and automation. |
| Editor | `Assets/Convergence/Editor/` (`Convergence.Editor.asmdef`) | Build, import and compile-check tooling. |
| UI kit | `App/UI/Kit/` and the shared controls in `App/UI/` (marquee, tap tips, cards, overlays) | The look and feel every screen is built from ([DESIGN_SYSTEM.md](DESIGN_SYSTEM.md)). |
| Shaders and rendering | `Resources/Shaders/` (general ones such as `VfxComposite`, `BreedRecolor`), `Vfx/Shader/`, `Rendering/` (URP assets) | A shader named after one title's world (`Somnolith*`, `ShardCrystal`) is title art until it is made general. |
| The asmdefs themselves | the four `.asmdef` files above, and the tests (`Tests/Core.Tests`, `App/Tests/EditMode`) | The assembly lines are the boundary: Core knows nothing of Meta or App, Meta nothing of App. |

*Why:* these are the parts a second game would otherwise have to rewrite. Drawing the line at the assemblies that already
exist means the split costs no refactor today, and Core and Meta, having no Unity references, can be tested and
reused without the editor.

**Rule:** engine code never names a title's content: no storyline id, region theme, content id, product name or world
name (Somnolith) as a literal. It reads them from the title's data. *Why:* a literal is a place where a sequel has to
fork the engine instead of shipping new data. GG-T3105 lists the ones that exist now and fails the release lint on a new
one.

## 2. What is a title

A title is everything a player would call "the game" as opposed to "how it plays":

- **Content:** `Assets/Convergence/Resources/Content/` (`abilities.json`, `campaign.json`, `classes.json`, `battles/`
  and the rest): the numbers, stages, foes and items.
- **Prose text:** `Resources/Content/Text/*.json`, authored in Prose and pulled through the conduit ([PROSE.md](PROSE.md)).
  Every word a player reads comes from here, never from engine code.
- **Art:** portraits, icons, backgrounds, skies, Somnolith sprites, the app icon, title-world shaders.
- **Audio:** `Resources/Audio/` music (Suno) and SFX.
- **`products.json`:** the products built from this title (names, package and bundle ids, storyline, price, store links,
  the monetization flag); GG-T3064 / GG-T3078. Fall of Somnolith ships two: the free Prologue and the paid game.
- **Storylines:** `Resources/Content/storylines/` (`cdos-demo`, `cdos`), the order the title plays its regions in
  ([STORYLINES.md](STORYLINES.md)).

*Why:* a sequel should cost new data and new writing, not new code ([STORYLINES.md](STORYLINES.md) makes the same
promise for stories). Keeping every title-specific thing in data also lets the engine's tests run on any title's
content through the same validators.

## 3. Versioning: engine tags

- The engine is versioned **now**, in this repo, by tags `engine-vX.Y.Z` on main (semantic versioning: X breaks a title's
  data or save, Y adds a mechanic, Z fixes). A release build records the engine tag it was built from.
- Title releases keep their own tags (`v<version>+<build>-<product>`, GG-T3081); the engine tag says which engine is
  inside.
- GG-T3107: the version lives in `Assets/Convergence/engine-version.txt` (one line, `X.Y.Z`). Bump it in the commit that
  changes the engine. `ConvergenceBuild` stamps it into every player build (a git-ignored copy in
  `Resources/Generated/`, read at run time by `Legal.EngineVersion`) and logs `[Build] Engine: version X.Y.Z`;
  `tools/release.ps1` puts that into `<Product>.release.json` as `engineVersion`, and tags `engine-vX.Y.Z` the first
  time a release ships on it (a tag that already exists is left alone). The About screen shows it under the game's
  version (`ui:about/engine`).
- The starting version is **1.0.0**: the engine both first titles (the Prologue and Fall of Somnolith) ship on, matching
  their `version.txt` 1.0.0. Nothing older was ever released, so there is no history for a 0.x line to describe.

*Why:* tagging before there is a second game costs nothing and gives the eventual extraction a clean history: the
sequel can pin the exact engine Fall of Somnolith shipped on instead of "whatever main was that week".

## 4. When a sequel starts: a UPM package pinned by tag

- Until a second title exists, the engine stays in this repo. **No package, no second repo.** *Why:* the owner's rule is
  ship first ([RELEASE_SCOPE.md](RELEASE_SCOPE.md)); a package boundary with one consumer is cost with no reader.
- When a sequel starts, the engine (section 1) is extracted to its own repo as a Unity package (UPM, laid out like
  `com.mindattic.unity.shared`), carrying the `engine-v*` tag history. Each title's `Packages/manifest.json` pins it by
  git tag: `"com.mindattic.convergence.engine": "https://.../Convergence.Engine.git#engine-v1.4.0"`.
- A title moves to a newer engine only by changing that pin, on purpose, and re-running its own content validation and
  tests.

*Why:* games are siloed. A pin by tag means a new mechanic built for game 2 can never reach game 1 by accident, while
game 2 still starts from everything game 1 proved. A git tag (not a `file:` path as the in-house packages use today) is
what makes the pin reproducible on any machine and in CI.

## 5. A shipped title takes fixes, not mechanics

- When a title ships, it gets a branch `release/<title>` (for example `release/fall-of-somnolith`) cut from its release
  tag.
- That branch takes **only crash fixes and security fixes** (and the store or platform compliance changes needed to
  stay on sale). **Never a new mechanic**, rebalance or feature, even one already built for a later title.
- A fix made on `release/<title>` is merged forward into main (or the engine repo) so later titles get it too. Fixes
  flow forward; mechanics never flow back.

*Why:* players of a shipped game have finished saves, learned strategies and reviews written against how it plays;
changing the rules under them breaks the silo the owner asked for and risks their saves. Crash and security fixes are
the exception because leaving them hurts the same players. Telemetry-driven balance belongs to the next title.

## 6. Each title owns its save format

- Each title has its own `SaveData` version line (`SaveData.CurrentVersion`, `SaveSync` refuses any other version), its
  own save location (its own product and bundle id, so its own persistent data folder) and its own migrations.
- The engine provides the save machinery (atomic write, sync, version check) but does not decide the shape a title
  stores. A sequel never reads a prequel's save file directly. Anything that carries over (the storyline carry-over
  flags, [STORYLINES.md](STORYLINES.md) section 5) is an explicit, one-way import the sequel defines.
- Before release a title may refuse old saves outright (Fall of Somnolith does, owner 2026-12-17, GG-T3451); after release
  it keeps working migrations, never breaking a player's save.

*Why:* if titles shared one save format, every engine change to it would have to stay compatible with every shipped
title's saves forever, which is exactly the backwards coupling the silo forbids. Owning the format per title lets the
engine evolve while each shipped game keeps reading its own saves.

## 7. Where this is used

- Shelved sequel ideas: [SEQUEL_FEATURES.md](SEQUEL_FEATURES.md) (points here for how a sequel is built).
- Storyline format, the per-title story data: [STORYLINES.md](STORYLINES.md).
- Release builds and tags: [RELEASE.md](RELEASE.md), [RELEASE_BUILD.md](RELEASE_BUILD.md).
