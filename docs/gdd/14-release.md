# Production and release

> How the game gets from here to the stores: builds, products, legal, owner steps, signoff.
>
> Part of the [game design document](../GDD.md).

## Milestones

The finish line is **MS-27, "Convergence.Game 1.0 on Google Play"**: a signed Android App Bundle in production on Google
Play, installable from the store ([RELEASE.md](../RELEASE.md)). Work that does not serve it waits.

Two products ship from one codebase ([PRODUCTS.md](../PRODUCTS.md)). Fall of Somnolith goes up first.

| | Convergence: Prologue | Convergence: Fall of Somnolith |
|---|---|---|
| Data id | `prologue` | `fall-of-somnolith` |
| Price | free | US$4.99, paid up front |
| Android package and iOS bundle id | `com.mindattic.convergence.prologue` | `com.mindattic.convergence` |
| Launcher label | Prologue | Convergence |
| Storyline | `cdos-demo` | `cdos` |
| Purchases (`Monetized`) | off | off |

- The values live in `Resources/Content/products.json`. Package ids are permanent once uploaded.
- The Prologue is a complete story of its own and never says demo, trial or lite. Its buy page links to the platform's
  own store page for the full game.
- Purchase, offer and season code stays in the project, switched off. It is never deleted. While a product's `Monetized`
  is off, its Android build removes the billing permission and Unity IAP never starts.
- Finishing the Prologue on Windows makes the Pioneer Pack due in the full game on the same PC. Phones need the owner's
  shared cloud setup first ([PRODUCTS.md](../PRODUCTS.md) section 4).
- If Apple rejects the Prologue, iOS ships the full game only.

Release is accepted when:

1. A release bundle of each product builds with no `error CS`.
2. A release stability check on the candidate shows no crash, hang or memory drift.
3. Every Google Play row in [StoreReadiness.md](../release/StoreReadiness.md) is done or accepted by the owner.
4. The owner installs the production build from Google Play and plays a fresh install into the campaign.

| Later milestone | Holds |
|---|---|
| MS-104, 1.1 | the rest of the world |
| MS-105, 1.2 | iOS and the App Store, cloud save |
| MS-106, 1.3 | the finished game: duo supports, the Commander in battle, cosmetics and season pass |

Steam has no milestone. The code already names it as the PC store platform.

## Build and versioning

Every build runs from the command line with the Unity Editor closed ([RELEASE_BUILD.md](../RELEASE_BUILD.md)). Where
`pwsh` is missing, run the same script with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File`.
`-Product FallOfSomnolith` (default) or `-Product Prologue` picks the product.

| Command | Output |
|---|---|
| `pwsh tools/build.ps1` | `Build/Windows/Convergence.exe`, development player |
| `pwsh tools/build.ps1 -Release -Product <P>` | `Build/WindowsRelease/<P>/Convergence.exe` |
| `pwsh tools/release_windows.ps1 -Product <P>` | `Build/WindowsRelease/<P>-<version>-<build>-windows.zip`, its `.sha256` and `<P>.release.json` |
| `pwsh tools/build.ps1 -Platform Android -Product <P>` | `Build/AndroidRelease/<P>.aab`, the Play bundle |
| `... -Platform Android -Product <P> -Apk` | also `<P>.apk`, the same release for sideloading |
| `... -Platform Android -Product <P> -Dev` | `Build/Android/<P>.apk`, development, debug-signed |
| `pwsh tools/build.ps1 -Platform iOS -Product <P>` | `Build/iOS`, an Xcode project to sign on a Mac |
| `pwsh tools/build.ps1 -Platform WebGL` | `Build/WebGL` |

Every release build, on every platform, is compiled with `CONVERGENCE_STORE`, so Settings > Developer can't be unlocked
in it. A build leaves `ProjectSettings.asset` as it found it.

Before building, the script pulls story text from Prose and copies the private audio in (`-SkipProse`,
`-SkipPrivateAssets`).

**Android release:** IL2CPP, ARM64 only, minimum API 31, target API 36 or higher (the build fails below it), game data
in an install-time asset pack, base module 190 MB or less.

**iOS:** iPhone only, iOS 17 or later.

**Signing.** Play App Signing holds the app key. Uploads are signed with the upload key named in the git-ignored
`android-signing.env` (`GG_ANDROID_KEYSTORE`, `_PASS`, `_KEY_ALIAS`, `_KEY_PASS`). Without it the release build stops.
`GG_ANDROID_ALLOW_DEBUG_SIGNING=1` makes a local test bundle that Play refuses.

| Number | Source |
|---|---|
| Version name | `version.txt` (1.0.0) |
| Android version code and iOS build number | commit count; `GG_ANDROID_VERSION_CODE` or `GG_IOS_BUILD_NUMBER` forces one; a shallow clone fails |
| Engine version | `Assets/Convergence/engine-version.txt`, shown on the About screen |
| Release tag | `v<version>+<build>-<Product>` |
| Engine tag | `engine-v<X.Y.Z>`, made by the first release on that engine version |

**One-command release.** `tools/release.ps1 -Product <P>` does this and stops at the first failure:

1. Reads the product from `products.json` and runs `tools/release_lint.py`, which stops the run on any finding not
   reviewed in `tools/release_lint_baseline.json`.
2. Builds the bundle, which includes the sign-off check, and checks the target API.
3. Fails a base module over 190 MB.
4. Runs `tools/check_aab.py`: ARM64 only, 16 KB pages, only the permissions in
   [play-data-safety.md](../legal/play-data-safety.md), the product's package id.
5. Writes release notes to `docs/release/<P>/`, then `Build/AndroidRelease/<P>.release.json`, and makes the tags.

It uploads and pushes nothing. `-DryRun` skips the build and tag and only reports.

**Upload.** `python tools/play_upload.py --product <P> --validate`, then without `--validate`. `--track` and `--rollout`
pick a track and a staged share. It refuses a bundle whose hash or product does not match its `release.json`.

## Store pages and legal

Store copy is [STORE_LISTING.md](../STORE_LISTING.md): names, subtitle, descriptions, keywords and length limits for
both products. Images are in `docs/store/` (feature graphic and screenshots). Category: Role Playing, Strategy.

| Document | Path |
|---|---|
| Privacy policy | `docs/legal/privacy-policy.md` |
| Terms | `docs/legal/terms.md` |
| Support | `docs/legal/support.md` |
| Play data safety answers | `docs/legal/play-data-safety.md` |
| App Store privacy labels | `docs/legal/app-privacy-labels.md` |
| Age ratings | `docs/legal/age-ratings.md` |
| Review compliance and reviewer notes | `docs/release/ReviewCompliance.md` |
| In-game third-party notices | `Resources/Legal/ThirdPartyNotices.txt` |
| Licence and source of every shipped asset (`tools/credits.py` writes it with the Credits text; a release build stops on a missing record) | `docs/ASSET_LICENCES.md` |

- The game links to `https://mindattic.github.io/Convergence.Game/legal/` (`Meta/StoreLinks.cs`).
  `tools/legal_pages.py` builds the page into `docs/design/legal-pages/`. The site does not publish it yet: the owner
  picks the host.
- The legal documents hold bracketed capital markers (`[PRIVACY EMAIL]`, `[TARGET AGE GROUP]` and others) that must be resolved.
- No ads, no tracking, no accounts. Crash records stay on the device.
- Paid random items are not sold in Belgium or the Netherlands (`Meta/LootBoxPolicy.cs`). This matters only if a
  product turns `Monetized` on.
- Launch is English only unless the owner picks more languages.

## Asset signoff

The owner judges every shipped asset. A release build refuses while any asset is unsigned or has changed since it was
signed. Full contract: [signoff/README.md](../signoff/README.md).

**Only the owner signs.** Agents never run `approve` or `reject`, never edit `signoff.json` and never pass
`-AllowUnsigned` to a build that will be published. Agents may run `list`, `status` and `check`.

**Asset id:** `<kind>:<name>`. The kind is the folder under `Resources`, lowercased (`portraits`, `abilityicons`,
`itemicons`, `statusicons`, `icons`, `ui`, `tiles`, `backgrounds`, `roads`, `skies`, `sky`, `somnolith`, `tutorial`,
`music`, `sfx`, `vfx`, `fonts`), `appicon` for the launcher and store icons, `store` for the images in `docs/store`, or
`effect` for one ability's cast effect. Examples: `portraits:hag-02`,
`sfx:battle-hit`, `effect:<abilityId>`.

One asset is one thing the owner judges: a portrait with its mask, all variants of a sound cue, an effect prefab with
everything it draws with, one ability's record in `cinematics.json`. Thumbnails are covered by their portrait. Shaders
and content files are not assets.

**Ledger:** `docs/signoff/signoff.json`, keyed by asset id:

```json
{"<asset id>": {"state": "approved", "hash": "<sha256>", "by": "<name>", "at": "<UTC time>", "note": ""}}
```

The hash is the SHA-256 of the content that was judged: the files in path order, or the effect's record as canonical
JSON.

| State | Meaning | Ships |
|---|---|---|
| `pending` | not in the ledger | no |
| `approved` | approved and unchanged | yes |
| `changed` | approved, files changed since (computed, never written) | no |
| `rejected` | turned down until approved | no |

```
python tools/signoff.py status
python tools/signoff.py list [--kind K] [--state S] [--json]
python tools/signoff.py approve <id...> --by <name> [--note N]     owner only
python tools/signoff.py reject  <id...> --by <name> [--note N]     owner only
python tools/signoff.py check [--product P] [--json]              exit 1 when anything is unsigned
```

`approve` takes ids, never a pattern or `all`, and writes nothing if one id is wrong. The owner signs in
Convergence.Studio's Sign-off tab or with this tool; both write the same ledger.

A castable ability (`Skill`, `Spell` or `Item` in `abilities.json`) with no record in `cinematics.json` has nothing to
sign, and `check` fails while there is one.

Both products ship every file under `Resources`, so both need every asset signed.

## Release gate

**In the build.** `tools/build.ps1` runs `signoff.py check` for every release build (Android and iOS without `-Dev`,
Windows and WebGL with `-Release`, and `-ApkOnly`), after the private audio is copied in. `-AllowUnsigned` overrides it
for a local build that is never published. `tools/release.ps1` has no override.

**Checklist** ([RELEASE_CHECKLIST.md](../RELEASE_CHECKLIST.md)). A candidate is ready when all hold:

| Gate | Check |
|---|---|
| Builds | Windows release and both Android bundles compile; `check_aab.py` passes |
| Quality bar | every shipped story meets the bible's section 8 |
| Polish | no score in `tools/polish.py` below `docs/polish/baseline.json` |
| Scope | `Meta/Features.cs` matches intent: Crucible, bounties, caravan, look presets, Enchantress, Shard Store and renaming a hero (`HeroRename`) on; Taming and Stamina off; `Monetized` from the product |
| Debug | launch flags ignored without `-enableDebugOptions` (`--tour` excepted: it plays itself on a throwaway profile); Developer section compiled out of every release build |
| Size | base module 190 MB or less, per product |
| Store | listing copy final; no open marker in the legal documents |
| Errors | crash reporter writes `Diagnostics/errors.jsonl` |
| Content | `tools/release_lint.py` exits 0 |
| Signoff | `signoff.py check` exits 0 |

Long runs (soaks, balance, polish re-baseline) run only from 00:00 to 10:00, one game player at a time, and only when
the owner asks.

## Owner steps

Only the owner can do these. In order:

| # | Step | Ticket | Unblocks |
|---|---|---|---|
| 1 | Give the legal name and address, privacy and support emails, confirm the target age group and the Unity developer-data choices, pick where the legal pages are hosted | GG-T1541 | final legal documents, public policy URL, content declarations |
| 2 | Choose the crash reporting service (or none) | GG-T1545 | final data safety answers |
| 3 | Choose launch languages and countries | GG-T1552 | listing, pricing, localisation work |
| 4 | Create the Play developer account and payments profile | GG-T1524 | both app records, the paid price |
| 5 | Create the upload keystore and `android-signing.env` | GG-T1525 | any bundle Play accepts |
| 6 | Finish the music, sound effect library and missing art | GG-T462, GG-T463, GG-T492 | the assets to sign off |
| 7 | Approve and publish the story text in Prose | GG-T1520 | final words in the build |
| 8 | Sign off every asset | no open ticket (GG-T3700 built the gate and is closed) | every release build |
| 9 | Create both Play apps (Fall of Somnolith first, as **Paid**; the Prologue as **Free**; Play never lets a free app become paid) and make the first internal upload, accepting Play App Signing | GG-T1526 | app signing keys, listing, testers |
| 10 | Create the Play API service account | GG-T1528 | scripted upload |
| 11 | Set up one Play Games Services project for both apps and send an agent its application id | GG-T1115 | cloud save wiring |
| 12 | Fill App content declarations and enter the store listing for each app | GG-T1529, GG-T1530 | review and testing tracks |
| 13 | Install the Play build on a real phone and play from a fresh start | RELEASE.md check 4 | production request |
| 14 | Run a closed test per app: at least 12 testers opted in for 14 continuous days ([required](https://support.google.com/googleplay/android-developer/answer/14151465) of personal accounts created after 2023-11-13) | GG-T1527 | production access |
| 15 | Roll out to production, staged, and push the release tags | GG-T1531 | release |

For iOS (MS-105), after the above:

| # | Step | Ticket | Unblocks |
|---|---|---|---|
| 16 | Join the Apple Developer Program | GG-T1535 | app ids, signing |
| 17 | Accept the Paid Apps agreement, tax and banking | GG-T1536 | selling the paid game |
| 18 | Register the app ids and App Store Connect records, enable iCloud | GG-T1537, GG-T1127 | upload |
| 19 | On a Mac, build in Xcode and check iCloud | GG-T479, GG-T1128 | TestFlight |
| 20 | Upload to TestFlight and test on an iPhone, including cloud save | GG-T1538, GG-T1129 | submission |
| 21 | Submit to the App Store | GG-T1539 | iOS release |

## After release

- A shipped title gets a branch `release/<title>` from its release tag. It takes only crash fixes, security fixes and
  store compliance changes. No new mechanic and no rebalance. Fixes merge forward to main.
- Each title owns its save format. After release every save change keeps a working migration.
- A sequel pins the engine by tag, so later mechanics never reach a shipped game.
- Android vitals shows native crashes and freezes. C# exceptions stay on the player's device.
- The nightly upkeep job files updates and vulnerabilities as proposed tickets ([UPKEEP.md](../UPKEEP.md)).
- Shelved ideas go to [SEQUEL_FEATURES.md](../SEQUEL_FEATURES.md).
