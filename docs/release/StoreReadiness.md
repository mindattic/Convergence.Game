# Store readiness (GG-T1509)

What still stands between `main` and Google Play and the App Store, for both apps (Convergence: Fall of Somnolith and the free Convergence: Prologue, `docs/STORE_LISTING.md` section 0): one row per item, with the status found in the
repo on 2026-11-27 and rows corrected on 2026-12-22 (GG-T3728, GG-T3762). The final re-audit before submission is GG-T1510. Release-candidate gates stay in
[RELEASE_CHECKLIST](../RELEASE_CHECKLIST.md); how to build is [RELEASE_BUILD](../RELEASE_BUILD.md).
Filterable page: [design/store-readiness](../design/store-readiness/index.html) (regenerate its data with `python tools/store_readiness_page.py` after editing the tables here).

Status: **done** (in the repo, verified by reading it), **partial** (started, a named gap remains), **missing**
(nothing yet), **owner** (only the owner can do it: an account, a console, a device or a decision). Every row that is
not done names its ticket; "Re-check after" names the sibling slice of GG-T1256 that can change the answer.

Today: 52 rows, 1 missing, 18 partial, 11 owner, 22 done.

## Android (Google Play)

| # | Item | Status | Evidence | Gap ticket | Re-check after |
|---|---|---|---|---|---|
| A1 | Android App Bundle (.aab) | **done** | `ConvergenceBuild.BuildAndroidRelease` writes `Build/AndroidRelease/<Product>.aab` (`Prologue.aab`, `FallOfSomnolith.aab`; IL2CPP, release, native symbols in the bundle); `tools/release.ps1` wraps it with its gates (GG-T1513, GG-T3081); RELEASE_CHECKLIST gate 2. The 2026-12-19 bundles fail `check_aab.py` (see A7) | - | - |
| A2 | Target API level | **done** | `BuildAndroidRelease` takes the highest installed SDK, logs it and fails the build below API 36 (`CheckPlayTargets`, `PlayRequiredTargetSdk`) | - | - |
| A3 | Minimum SDK 31 (Android 12) | **done** | `BuildAndroidRelease` sets `AndroidApiLevel31`; only the dev APK keeps 26 for the emulator | - | - |
| A4 | ARM64 only | **done** | `BuildAndroidRelease` sets `targetArchitectures = ARM64` (the dev APK adds x86_64); GG-T1516 verifies the built bundle carries only arm64-v8a libraries | GG-T1516 | - |
| A5 | 16 KB memory page size | **done** | Built with Unity 7000.0.0b1; `tools/check_aab.py` fails a bundle whose native libraries are not 16 KB aligned (`release.ps1` runs it) | - | - |
| A6 | Play App Signing and upload key | **owner** | Release build signs with `GG_ANDROID_KEYSTORE` / `android-signing.env` and refuses an unsigned bundle (RELEASE_BUILD 'Signing'); the keystore does not exist yet; Play App Signing enrols on the first upload | GG-T1525, GG-T1526 | - |
| A7 | Play Billing (Unity IAP) | **partial** | Not needed at launch: `Monetized` is false in both products, so nothing is sold, Unity IAP never starts and the Android build removes the billing permission (`RemoveUnusedPermissions`, GG-T3726). `com.unity.purchasing` 5.4.4 stays installed. Not proven in a bundle: those of 2026-12-19 fail `check_aab.py` on `com.android.vending.BILLING`, and none has been built since the fix (`4f9f21428`) | GG-T1526 | GG-T1289 |
| A8 | Data safety form | **partial** | `docs/legal/play-data-safety.md`, rewritten as a draft for the owner (GG-T3760, 2026-12-22); its 'Check before submitting' list is still to be done; not entered in Play Console | GG-T1540, GG-T1529 | GG-T1289 |
| A9 | Content rating (IARC) | **partial** | `docs/legal/age-ratings.md` holds the answers, redrafted 2026-12-22 (GG-T3760); the owner has still to approve and enter them | GG-T1540, GG-T1529 | GG-T1257, GG-T1270, GG-T1289 |
| A10 | Target audience | **owner** | The legal documents still carry `[TARGET AGE GROUP]` for the owner to fill | GG-T1541, GG-T1529 | - |
| A11 | Store icon 512x512 | **done** | `Assets/Convergence/AppIcon/app-icon-store-00.png` (512x512 PNG; Play accepts 32-bit with alpha) | - | - |
| A12 | Feature graphic 1024x500 | **done** | `docs/store/feature-graphic-1024x500.png`, built by `tools/store_feature_graphic.py` (GG-T1521) | - | - |
| A13 | Phone screenshots | **partial** | `docs/store/screenshots/1080x1920/` (8 shots) predate the hub UX, front door and Summon slices | GG-T1522 | GG-T1258, GG-T1289 |
| A14 | Listing copy (name, short and full description) | **partial** | `docs/STORE_LISTING.md` has two listings with measured limits (GG-T3085): Convergence: Fall of Somnolith (30 characters, US$4.99 up front) and the free Convergence: Prologue (21); no in-app purchases at launch (GG-T3055) | GG-T1523, GG-T573, GG-T1530 | GG-T1258, GG-T1270, GG-T1289 |
| A15 | Internal and closed testing (12 testers x 14 days) | **owner** | Nothing uploaded yet. [Google requires](https://support.google.com/googleplay/android-developer/answer/14151465) personal developer accounts created after 2023-11-13 to run a closed test with at least 12 testers opted in for 14 continuous days before applying for production; the page does not mention organisation accounts | GG-T1526, GG-T1527 | - |
| A16 | Android 12+ system splash | **done** | `Editor/ConvergenceAndroidSplash.cs` gives the Android 12+ system splash the boot background and the adaptive icon foreground (GG-T1519) | - | - |
| A17 | Adaptive icon | **done** | GG-T486 (closed): `ConvergenceBuild.ApplyAppIcons` fills every legacy, round and adaptive slot from `Assets/Convergence/AppIcon/` | - | - |
| A18 | Upload from the command line | **done** | `tools/play_upload.py --product <Product>` (GG-T1514); it needs the owner's service account (GG-T1528) | GG-T1528 | - |
| A19 | Production rollout | **owner** | Waits on A15 and production access | GG-T1531 | - |

## iOS (App Store)

| # | Item | Status | Evidence | Gap ticket | Re-check after |
|---|---|---|---|---|---|
| I1 | Bundle ids `com.mindattic.convergence` (Fall of Somnolith) and `com.mindattic.convergence.prologue` (Prologue) | **partial** | `ConvergenceBuild.IosBundleId` (= `AndroidPackage`), set by `BuildIOS`, is the full game's; the Prologue's id comes from the per-product config (GG-T3078) | GG-T3078 | - |
| I2 | Signing and provisioning | **owner** | `BuildIOS` turns on automatic signing for `GG_IOS_TEAM_ID` when set (RELEASE_BUILD 'iOS'); needs an Apple Developer account and a Mac | GG-T1535, GG-T479 | - |
| I3 | App Store Connect record, Paid Apps agreement | **owner** | No App ID or app record yet | GG-T1537, GG-T1536 | - |
| I4 | App Privacy labels | **partial** | `docs/legal/app-privacy-labels.md` holds the answers; the owner has not entered them in App Store Connect | GG-T1539 | GG-T1289 |
| I5 | App Tracking Transparency | **done** | Not needed: no ads, attribution or analytics SDK (`Packages/manifest.json`; no AdSupport, Analytics, Crashlytics or Sentry in code), so nothing tracks across apps and no `NSUserTrackingUsageDescription` is declared; becomes required if ads, an attribution SDK or a crash/analytics service that shares an identifier is added (watch GG-T1545); GG-T1532 fails the export if AdSupport or AppTrackingTransparency get linked | GG-T1532 | - |
| I6 | Sign in with Apple | **done** | Not needed: guideline 4.8 applies only when an app offers third-party login; iOS has none (cloud save is the iCloud key-value store, `App/Services/ICloudCloudBackend.cs`; Play Games sign-in is Android-only); becomes required if iOS ever offers Google, Play Games, Facebook or any other third-party sign-in | - | - |
| I7 | StoreKit through Unity IAP | **done** | Not needed at launch: nothing is sold (`Monetized` false in both products). The StoreKit code (`UnityIapDiamondStore`) stays for later | - | GG-T1289 |
| I8 | TestFlight | **owner** | No build uploaded yet | GG-T1538 | - |
| I9 | Privacy manifest (PrivacyInfo.xcprivacy) | **done** | `Assets/Convergence/Plugins/iOS/PrivacyInfo.xcprivacy` (GG-T1532): no tracking, no tracking domains, Purchase history and Other diagnostic data (not linked, no tracking) as in `docs/legal/app-privacy-labels.md`, and the required-reason APIs the game's own code reaches (file timestamps C617.1, UserDefaults CA92.1, system boot time 35F9.1, disk space E174.1); `Editor/IosPrivacyCompliance` puts it in the app target, Unity merges it into UnityFramework's; Unity IAP and Services Core ship their own. Unchecked until the first export is processed on a Mac (I14) | GG-T1532 | GG-T1289 |
| I10 | Export compliance (ITSAppUsesNonExemptEncryption) | **done** | `Editor/IosPrivacyCompliance` writes `ITSAppUsesNonExemptEncryption = false` into the exported Info.plist (GG-T1532): the game's only cryptography is SHA-256 hashing (`Meta/SaveTransfer`, `Meta/AccountWallet`) and the OS's HTTPS, both exempt, so App Store Connect stops asking per upload | GG-T1532 | - |
| I11 | App icon without alpha | **done** | `tools/make_ios_icons.py` flattens the RGBA master onto its background into RGB `Assets/Convergence/AppIcon/app-icon-ios-SIZE-00.png` (20 to 1024); `ApplyAppIcons` assigns them to every iOS icon kind (GG-T1533) | - | - |
| I12 | Launch screen | **done** | `BuildIOS` (`ApplyIosLaunchScreen`) sets the image-and-background launch screen: the adaptive foreground logo at 50% width on #1F1F20, as on Android (GG-T1533) | - | - |
| I13 | Review guidelines, incl. loot-box odds | **partial** | Odds shown before purchase for the Diamond summon (`Meta/DiamondSummon.cs` `Odds`, GG-T503 closed); banner pulls, the Rates list and every pull confirm repeat them (`SummonScreen.cs`); the full walk is [ReviewCompliance](ReviewCompliance.md) (GG-T1534), whose gaps are GG-T2446 (hidden Developer section), GG-T2447 (unsold products registered), GG-T2448, GG-T2449 | GG-T2446, GG-T2447, GG-T2448, GG-T2449 | GG-T1289 |
| I14 | Xcode project compiles, archives, passes processing | **owner** | `BuildIOS` exports `Build/iOS` from Windows; nothing has compiled it on a Mac yet | GG-T479, GG-T1128 | - |
| I15 | App Store submission | **owner** | Privacy, age rating, accessibility labels, screenshots, review notes | GG-T1539 | - |
| I16 | App Store screenshots (6.9-inch and 6.5-inch) | **partial** | `docs/store/screenshots/1284x2778/` (6.5-inch, 8 shots); no 6.9-inch 1320x2868 set; all predate the GG-T1256 slices | GG-T1522 | GG-T1258, GG-T1289 |

## Shared

| # | Item | Status | Evidence | Gap ticket | Re-check after |
|---|---|---|---|---|---|
| S1 | Privacy policy and terms at public URLs | **partial** | GG-T1542: the policy, terms and `docs/legal/support.md` are built into one self-contained page, `docs/design/legal-pages/` (regenerated from the .md by `tools/legal_pages.py`), and the game's URLs are in `Assets/Convergence/Meta/StoreLinks.cs`: `https://mindattic.github.io/Convergence.Game/legal/#privacy`, `#terms`, `#support`. Not live yet: the Pages site publishes only the brochure (see Legal pages hosting below), and the docs still carry the owner's `[PRIVACY EMAIL]` / `[SUPPORT EMAIL]` / `[PRIVACY POLICY URL]` markers | GG-T1541, GG-T1542 | - |
| S2 | GDPR / COPPA (target audience) | **partial** | The privacy policy draft leaves the age group as `[TARGET AGE GROUP]`, pending the owner; no personal data leaves the device except through the stores' purchase and cloud-save services, neither of which is on for Android at launch | GG-T1541, GG-T1534 | GG-T1289 |
| S3 | Account deletion / data erasure | **done** | No accounts, so the account-deletion rules do not apply. Settings > Data > **Delete all game data** (GG-T1580, BIBLE §15.4) erases, after two confirms, every profile, save slot and setting on the device, the account wallet (Shards, owned products, cosmetics; not refunded) and every slot's cloud copy (Play Games snapshot delete, iCloud key removal, GG-T1544). GDPR erasure is self-service in the game; the privacy policy should name this row as the way to erase data | - | - |
| S4 | Crash reporting and analytics consent | **partial** | `App/Services/CrashReporter.cs` writes C# exceptions to `Diagnostics/errors.jsonl` on the device only; native crashes reach Android vitals and the Xcode Organizer; no analytics, so no consent toggle yet | GG-T1545, GG-T1546, GG-T1543 | - |
| S5 | Cloud save | **partial** | GG-T500 chain: `App/Services/PlayGamesCloudBackend.cs` (GG-T608) and `ICloudCloudBackend.cs` (GG-T609) are built and inert until the console and Apple steps are done | GG-T500, GG-T1115, GG-T1127, GG-T1128, GG-T1129 | - |
| S6 | Localization | **missing** | English only: no Localization package, strings in code, content JSON and Prose; launch languages undecided | GG-T1551, GG-T1552 | GG-T1258, GG-T1270 |
| S7 | Accessibility | **partial** | Settings > Accessibility in `App/Screens/Settings/SettingsScreen.cs` (Text size GG-T495, colorblind palette, reduce motion); no Accessibility Nutrition Labels answers | GG-T1553, GG-T1539 | - |
| S8 | Performance, battery and thermal on target and low-end devices | **partial** | No idle frame-rate drop (no `OnDemandRendering`), no thermal response (`com.unity.modules.adaptiveperformance` is in the manifest but unused), no on-device profile recorded | GG-T481, GG-T1202, GG-T1547, GG-T1548 | - |
| S9 | App size | **done** | GG-T2434: the game's data is an install-time asset pack (Unity split application binary); base module 46 MB of Play's 200 MB, total download 197 MB; `tools/release.ps1` fails a base module over 190 MB | GG-T2434 | GG-T1289 |
| S10 | Icons and splash per platform | **partial** | Android icons done (A17); iOS icon (I11) and launch screen (I12) done; Android 12 splash (A16) open | GG-T1519 | - |
| S11 | Offline behaviour and interruptions | **partial** | The game plays offline; boot, Shard Store, cloud-save offer/Restore and Play Games sign-in are not audited with no network or a captive portal | GG-T1549 | GG-T1258 |
| S12 | Versioning | **done** | `version.txt` (1.0.0) is the version name; build numbers are the commit count; `tools/release_notes.py` writes the notes (GG-T1512) | - | - |
| S13 | Release pipeline | **done** | `tools/release.ps1 -Product <Product>` runs the gated release and `tools/play_upload.py` uploads it (GG-T1513, GG-T1514) | - | - |
| S14 | Support contact | **partial** | Support page written (`docs/legal/support.md`: contact, purchases and refunds, cloud save, Transfer save, deleting data) and its URL is `StoreLinks.Support`; the support email is still the owner's (`docs/STORE_LISTING.md` 7b); Settings > About links it (GG-T1543) | GG-T1541, GG-T1542, GG-T1543 | GG-T1258 |
| S15 | Stale `Editor/GaidenBuild.cs` duplicate | **done** | `Editor/GaidenBuild.cs` is deleted (GG-T1511) | - | - |
| S16 | Game name | **owner** | Chosen (owner 2026-12-15, GG-T3057): Convergence: Fall of Somnolith (full game) and Convergence: Prologue (free demo); store copy and legal pages say them (GG-T3085), the game and docs follow (GG-T3083, GG-T3084); trademark searches for both names remain | GG-T573, GG-T3083, GG-T3084 | - |
| S17 | Story text published from Prose | **owner** | The slice's crawls, descriptions and barks wait for the owner's approval in Prose | GG-T1520 | GG-T1270 |

## Legal pages hosting (GG-T1542, checked 2026-12-07)

The repo (`mindattic/convergence.game`) is **public** and GitHub Pages is **on** (`https://mindattic.github.io/Convergence.Game/`,
built by `.github/workflows/docs.yml`). That workflow calls MindAttic.Agency's shared `brochure-pages.yml`, which
publishes only the brochure built from `.github/brochure.json` (index.html, 404, theme, screenshots): no file under
`docs/` reaches the site, so the legal pages are not public yet. Owner decision, one of:

1. **Publish the legal pages with the brochure (recommended).** Teach MindAttic.Agency's `build-brochure.ps1` to copy a
   repo's `docs/design/legal-pages/` folder to `/legal/` (a change in MindAttic.Agency, which every brochure repo
   shares). The URLs in `StoreLinks.cs` then load as they stand; add them to `brochure.json` `links` so the brochure
   footer shows them.
2. **Host on mindattic.com.** Put the three pages on the studio site (for example `https://mindattic.com/convergence/privacy`)
   and change the three constants in `StoreLinks.cs` and 7b of `docs/STORE_LISTING.md`.
3. **Link the files on GitHub** (`https://github.com/mindattic/Convergence.Game/blob/main/docs/legal/privacy-policy.md`
   and the rest). Public today with no work, but the page carries GitHub's chrome and the draft banner; acceptable to
   both stores only as a stop-gap.

Whichever is chosen, fill the owner markers first (GG-T1541), run `python tools/legal_pages.py`, and fetch each URL
before entering it in Play Console and App Store Connect.

## Owner-only

Every OWNER ticket in this epic (GG-T1476) plus the existing ones. None can be closed by an agent.

| Ticket | What | Unblocks rows |
|---|---|---|
| GG-T1524 | Play developer account and payments profile | A6, A7, A15 |
| GG-T1525 | Android upload keystore | A6 |
| GG-T1526 | Play app record and first internal upload | A6, A15 |
| GG-T1527 | Play closed test, 12 testers x 14 days | A15, A19 |
| GG-T1528 | Play API service account | A18 |
| GG-T1529 | Play App content declarations | A8, A9, A10 |
| GG-T1530 | Enter Play store listing | A14 |
| GG-T1531 | Play production rollout | A19 |
| GG-T1535 | Apple Developer Program | I2 |
| GG-T1536 | Paid Apps agreement, tax, banking | I3, I7 |
| GG-T1537 | App ID and App Store Connect record | I3 |
| GG-T1538 | TestFlight build and sandbox purchase | I7, I8 |
| GG-T1539 | App Store submission | I4, I15, S7 |
| GG-T1541 | Legal details and sign-off | A10, S1, S2, S14 |
| GG-T1545 | Pick crash reporting service | S4 |
| GG-T1552 | Launch languages and countries | S6 |
| GG-T1520 | Publish Commander texts in Prose | S17 |
| GG-T479 | iOS build pipeline (Mac, Xcode) | I2, I14 |
| GG-T1115 | Play Games Console setup | S5 |
| GG-T1127 | iCloud App ID setup | S5 |
| GG-T1128 | iCloud Xcode build check | I14, S5 |
| GG-T1129 | iCloud save phone check | S5 |
| GG-T462 | Generate missing Suno tracks | content |
| GG-T463 | Pick and buy SFX library | content |
| GG-T492 | Generate gap art | content |

## Depends on sibling slices (GG-T1256)

Re-check these rows after each slice lands; GG-T1510 re-runs the whole list before submission.

| Slice | Rows to re-check | Why |
|---|---|---|
| GG-T1289 Hub, progression, roster and monetization (Summon) | A7, A8, A9, A13, A14, I4, I7, I13, I16, S2, S9 | The odds disclosure must survive the Summon rework; new purchases change Data safety, Privacy labels and products; new screens need screenshots; new art changes size |
| GG-T1258 Front door and onboarding | A13, A14, I16, S6, S11, S14 | New first screens change screenshots and copy; the About screen hosts the support links; boot paths join the offline audit; more strings to localise |
| GG-T1270 Commander and world lore | A9, A14, S6, S17 | Story text can move the age rating and feeds the store copy and the string count |
| GG-T1257 Forming the team: Trust and cohesion | A9 | New dialogue is re-read against the content-rating answers |
