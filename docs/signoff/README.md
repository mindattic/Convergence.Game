# Asset sign-off

The owner signs off every shipped asset before a build is published. `signoff.json` is the ledger, `tools/signoff.py`
reads and writes it, and a release build refuses while anything is unsigned.

**Approving and rejecting are the owner's acts only. Agents never run `approve` or `reject`, never edit
`signoff.json`, and never pass `-AllowUnsigned` to a build that will be published.** An agent may run `list`, `status`
and `check`.

## What an asset is

An asset is one thing the owner judges as a unit. Its id is `<kind>:<name>`:

- **kind** is the asset's folder under `Assets/Convergence/Resources`, lowercased, the same name the Studio's asset
  manifest uses (`AssetManifest.KindOf`).
- **name** is the path under that folder without the extension: the Studio's key (`AssetManifest.IdOf`) with the
  folder taken off (`appicon` and `store` live outside Resources, see the table). `Portraits/hag-02` is `portraits:hag-02`; `UI/Icons/battle-abilities-00` is `ui:Icons/battle-abilities-00`.

| Kind | Asset | Its files |
|---|---|---|
| `portraits` | one portrait | the image, and its recolour mask (`wolf-00-mask`) where it has one |
| `abilityicons`, `itemicons`, `statusicons`, `icons` | one icon | the image |
| `ui` | one interface icon or image | the image |
| `tiles`, `backgrounds`, `roads`, `skies`, `sky`, `tutorial` | one image | the image |
| `somnolith` | the 3D Somnolith | the model and its texture maps |
| `music` | one track | the audio file |
| `sfx` | one sound cue: `sfx:battle-boss` | all its numbered variants together |
| `vfx` | one effect prefab | the prefab and every material, texture, mesh and shader it uses under `Assets/Convergence` |
| `fonts` | one font | the font file |
| `appicon` | one launcher or store icon: `appicon:app-icon-ios` | every size of it in `Assets/Convergence/AppIcon` |
| `store` | one store page image: `store:feature-graphic-1024x500` | the image under `docs/store` |
| `effect` | one ability's cast effect: `effect:<abilityId>` | its record in `Resources/Content/cinematics.json` |

Thumbs are not listed: `tools/make_thumbs.py` bakes them from the portraits, so signing the portrait covers them.
Shaders, content and style files are not assets here. A castable ability (kind `Skill`, `Spell` or `Item` in
`abilities.json`) with no record in `cinematics.json` has nothing to sign, and `check` fails while there is one.

## States

| State | Meaning | Ships |
|---|---|---|
| `pending` | not in the ledger | no |
| `approved` | approved, and its files are the ones approved | yes |
| `changed` | approved, but its files have changed since | no |
| `rejected` | turned down; it stays so until the owner approves it | no |

`changed` is worked out from the hash and never written to the ledger.

## The ledger

One asset per line, sorted by id, LF line endings, so two sign-offs merge cleanly:

```json
{
  "<asset id>": {"state": "approved", "hash": "<sha256>", "by": "<name>", "at": "<UTC time>", "note": ""}
}
```

**hash** is the SHA-256, in lowercase hex, of the asset's file contents joined in path order. In text files (prefabs,
materials, shaders) CRLF counts as LF. For an asset that is one image, font or audio file it is therefore the plain
file hash the Studio's manifest already has. An effect's hash is over its record as canonical JSON (UTF-8, keys sorted,
no spaces, numbers as Python writes them), so a change to one ability leaves the others signed.

Another tool should take the ids, files, hashes and states from `list --json` instead of working them out again.

## Commands

```
python tools/signoff.py status                                  counts per kind and state
python tools/signoff.py list [--kind K] [--state S] [--json]    every asset and its state
python tools/signoff.py approve <id...> --by <name> [--note N]  the owner only
python tools/signoff.py reject <id...> --by <name> [--note N]   the owner only
python tools/signoff.py check [--product P] [--json]            exit 1 when anything is unsigned
```

`--root <checkout>`, after the command, works on a copy. `approve` and `reject` take asset ids, never a pattern or
`all`, and write nothing if one id is wrong. A bad id or an unreadable ledger exits 2.

## The release gate

`tools/build.ps1` runs `check` for every release build: Android and iOS without `-Dev`, Windows and WebGL with
`-Release`, and `-ApkOnly`. It runs after the private audio is copied in, so the audio signed is the audio that ships,
and stops the build when it fails. `-AllowUnsigned` builds anyway, with a loud warning, for a local release build that
is never published. `tools/release.ps1`, which makes the bundle `tools/play_upload.py` uploads, has no such switch; its
`-DryRun` only reports. Development builds, and the local copy `tools/run.ps1` deploys, are not checked.

Both products need every asset: the Prologue gates content, not files, so it ships the same Resources. The app icons
and store images are shared by both today; when the Prologue gets its own, they are assets of their own.
