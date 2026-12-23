# Release checklist (GG-T1118)

What "release candidate" means for Convergence and where each gate lives. A candidate is ready when every gate in section 1 holds. Section 2 is steps only the owner can do; section 3 is the runs that wait for night. This page points at the sources and does not restate them: [BIBLE](BIBLE.md) section 8, [POLISH](POLISH.md), [RELEASE_SCOPE](RELEASE_SCOPE.md), [RELEASE_BUILD](RELEASE_BUILD.md) and [STORE_LISTING](STORE_LISTING.md).

Ground rules (the owner's):

- **Verification is build-only.** A gate is a build, a lint or a read of a doc. Agents do not run tests for a release check; the orchestrator runs the suite on main.
- **Soaks run only from 00:00 to 10:00** (section 3).
- **One device or game player at a time**, never in parallel (RAM).
- **Owner-only** steps are marked **(owner)** and are not agent work.

## 1. Gates

| # | Gate | How to check | Source |
|---|------|--------------|--------|
| 1 | Windows release build compiles | `pwsh tools/build.ps1 -Release`: zero `error CS` | [BIBLE 8](BIBLE.md#GG-§8) item 1 |
| 2 | Android release bundle builds, once per product | `pwsh tools/release.ps1 -Product Prologue` and `pwsh tools/release.ps1 -Product FallOfSomnolith` (the `powershell.exe -NoProfile -ExecutionPolicy Bypass -File` form where pwsh is missing), each: zero `error CS`; writes `Build/AndroidRelease/<Product>.aab` (`Prologue.aab`, `FallOfSomnolith.aab`); `python tools/check_aab.py --product <Product>` is OK (64-bit, 16 KB pages, permissions, package = the product's `AndroidPackage`); writes the release notes to `docs/release/<Product>/` and `Build/AndroidRelease/<Product>.release.json`, and tags `v<version>+<build>-<Product>`. Both products must pass. Debug-signed bundles (`GG_ANDROID_ALLOW_DEBUG_SIGNING=1`, until the upload key GG-T1525) prove the build only; Play refuses them | [RELEASE_BUILD](RELEASE_BUILD.md) "Android commands per product" and "One-command release, per product", GG-T478, GG-T3079, GG-T3081 |
| 3 | BIBLE 8 quality bar | Every story in the candidate meets items 1-7 of BIBLE 8; anything short stays 🟡/⬜ ([GG-LAW-12](BIBLE.md#GG-LAW-12)) | [BIBLE 8](BIBLE.md#GG-§8) |
| 4 | Polish baseline holds | No dimension scores below `docs/polish/baseline.json` (recorded 2026-11-17); a drop fails the pass and gets a `fix` ticket | [GG-LAW-14](BIBLE.md#GG-LAW-14), [POLISH](POLISH.md) section 4, `tools/polish.py` |
| 5 | Release scope switches match the design | `Assets/Convergence/Meta/Features.cs`: `Crucible`, `Bounties`, `Caravan`, `LookPresets`, `Enchanter` and `DiamondStore` on; `Taming`, `Stamina` and `HeroRename` off (GG-T3756 turns `HeroRename` on); `Monetized` comes from `products.json` (false in both products) | [gdd/14-release.md, Release gate](gdd/14-release.md#release-gate), [RELEASE_SCOPE](RELEASE_SCOPE.md) "The switch", GG-T392 |
| 6 | Debug options need an explicit opt-in | A release build ignores `-allfeatures`, `-start`, `-saveRoot` and the other `App.CommandLine` flags unless launched with `-enableDebugOptions`. One deliberate exception: `--tour` (the filming tour, with `-tourStallSeconds`) is read without it, plays itself on a throwaway profile under the temporary cache (real profiles, saves and wallet are not opened) and Esc quits | [BIBLE 8.1](BIBLE.md#81-release-scope-gg-t392-owner-2026-11-16), GG-T566, GG-T3525 |
| 7 | Android size budget, per product | For `Prologue.aab` and `FallOfSomnolith.aab` separately, `get-size total` on the bundle's `.apks` stays under 200 MB compressed download (not the .aab size); `release.ps1 -Product <Product>` gates the base module at 190 MB (`-MaxMB` overrides) and reports the total | [RELEASE_BUILD](RELEASE_BUILD.md) "Size budget", GG-T499 |
| 8 | Store copy is final | Both listings (names, subtitle, short, promotional and full description, keywords, rating notes) read right and hold their limits (name and subtitle 30, short 80, promotional 170, full 4000, keywords 100) | [STORE_LISTING](STORE_LISTING.md), GG-T489, GG-T3085 |
| 9 | Privacy policy has no open placeholders | No bracketed owner marker left in the policy; Data Safety and age-rating answers match it | `docs/legal/privacy-policy.md`, `docs/legal/play-data-safety.md`, `docs/legal/age-ratings.md`, GG-T472 |
| 10 | Crash reporter in place | `CrashReporter` writes C# exceptions to `<persistentDataPath>/Diagnostics/errors.jsonl`; native crashes show in Play Console Android vitals | `Assets/Convergence/App/Services/CrashReporter.cs`, [RELEASE_BUILD](RELEASE_BUILD.md) "Crash and error reporting", GG-T484 |
| 11 | Release content lint | `tools/release_lint.py` exits 0 (reviewed findings are in `tools/release_lint_baseline.json`) | GG-T1119, GG-T3726 |
| 12 | Release player audit | A release build exposes no development surface: re-check each point of the audit against the code | [RELEASE_BUILD](RELEASE_BUILD.md) "Release player audit", GG-T1120 |
| 13 | Every shipped asset signed off | `python tools/signoff.py check --product <Product>` exits 0; `tools/build.ps1` runs it on every release build and refuses otherwise (`-AllowUnsigned` is for a build that is never published) | [signoff/README](signoff/README.md), GG-T3718 |

**Known state (2026-12-22)**, not a pass record:

- Gate 2 does not pass. The 2026-12-19 bundles in `Build/AndroidRelease/` fail `check_aab.py` on
  `com.android.vending.BILLING`. The fix (commit `4f9f21428`) is on main, but no bundle has been built since.
- Gate 12 has been checked in code only, never in a release player.
- Gate 13 does not pass: `python tools/signoff.py status` shows every asset pending.

## 2. Owner-only

Every store item and its status, owner-only ones included: [release/StoreReadiness.md](release/StoreReadiness.md) (GG-T1509).

Each is already ticketed; this list only gathers them. None blocks the build gates above, but none of them can be closed by an agent.

- **(owner)** Sign off every shipped asset in Convergence.Studio, or with `tools/signoff.py approve`; agents never do (gate 13). No open ticket tracks this: GG-T3700, which built the ledger and the gate, is closed.
- **(owner)** Trademark searches for both product names: [release/StoreReadiness.md](release/StoreReadiness.md) row S16.
- **(owner)** Google Play Console setup, two apps, including the Play Games app id for cloud save: GG-T1115 ([RELEASE_BUILD](RELEASE_BUILD.md) "Google Play Console: two apps (the owner)" and "Cloud save"). Do Fall of Somnolith first:
  - **Convergence: Fall of Somnolith** (`com.mindattic.convergence`): create as **Game**, **Paid**, price **US$4.99**; first upload of `FallOfSomnolith.aab` (`python tools/play_upload.py --product FallOfSomnolith --validate`, then without `--validate`); accept Play App Signing; listing, content rating, data safety, privacy URL.
  - **Convergence: Prologue** (`com.mindattic.convergence.prologue`): create as **Game**, **Free**; first upload of `Prologue.aab` (`--product Prologue`); the same forms with its own listing text and art.
  - Both: no in-app products (`Monetized: false`); free/paid is permanent once published; push each product's tag (`v<version>+<build>-<Product>`) after its upload; one Play Games Services project links both apps; the upload key (GG-T1525) replaces debug signing before any real upload.
- **(owner)** iOS and Mac builds (needs a Mac and an Apple account): GG-T479 ([RELEASE_BUILD](RELEASE_BUILD.md) "Owner checklist").
- **(owner)** Gap art, generated and imported: GG-T492 ([ART_GAPS](ART_GAPS.md)).
- **(owner)** Missing music tracks: GG-T462 ([MUSIC](MUSIC.md)).
- **(owner)** Pick and buy the SFX library: GG-T463 ([SFX](SFX.md)).
- **(owner)** Privacy policy confirmations: the `[TARGET AGE GROUP]` marker in `docs/legal/privacy-policy.md`, declared the same in Play Console, and the "Check before submitting" list in `docs/legal/play-data-safety.md` (GG-T472).
- **(owner)** Play closed test for each app, on real phones: at least 12 testers opted in for 14 continuous days. [Google requires it](https://support.google.com/googleplay/android-developer/answer/14151465) of personal developer accounts created after 2023-11-13; the page does not mention organisation accounts, so check what Play Console asks of this one ([RELEASE_BUILD](RELEASE_BUILD.md) "Testing a bundle on a phone"): GG-T1527.
- **(owner)** Signing keystore, one time, shared by both products' uploads (GG-T1525): [RELEASE_BUILD](RELEASE_BUILD.md) "Signing".

## 3. Night-only (00:00 to 10:00)

Start these only inside the window, one device or game player at a time, and finish or stop before 10:00.

- Release stability check, run once on the candidate (300-encounter endless run with the leak probe): GG-T1569.
- Polish re-baseline, the full recorded pass and new `docs/polish/baseline.json` ([POLISH](POLISH.md) section 4, `python tools/polish.py`).
- Any other multi-instance or recorded run, such as the nightly (`tools/nightly.ps1`).

## 4. Order

1. Gates 1-2 (build), then 5, 6 and 11-12 (cheap checks).
2. Gates 3, 4, 7, 8, 9, 10, 13.
3. Night section, then the owner section.
4. Cut the candidate only when sections 1 and 3 are clean and every section 2 line is closed or accepted by the owner.
