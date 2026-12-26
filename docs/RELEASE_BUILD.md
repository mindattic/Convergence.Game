# Release builds (GG-T478, GG-T479)

How to produce the store builds. Everything runs from the command line through `tools/build.ps1`, which drives Unity
in batchmode through `Assets/Convergence/Editor/ConvergenceBuild.cs`. The Unity Editor must be closed while it runs.
What still stands between these builds and the stores: [release/StoreReadiness.md](release/StoreReadiness.md).

There are two products from one codebase ([PRODUCTS.md](PRODUCTS.md), GG-T3077): the free **Convergence: Prologue**
and the paid **Convergence: Fall of Somnolith** ($4.99 up front). Every build and release tool takes the product as
`-Product FallOfSomnolith` (the default) or `-Product Prologue`; the values that differ (package id, names, launcher
label, price, `Monetized`) come from `Assets/Convergence/Resources/Content/products.json`, never from the scripts.

**Running the scripts.** The commands below are written `pwsh ...`. Where PowerShell 7 (`pwsh`) is not installed, as on
the build machine today, run the same script with Windows PowerShell 5.1, which every script supports:
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 <the same arguments>`.

| Command | Output | What it is |
|---|---|---|
| `pwsh tools/build.ps1` | `Build/Windows/Convergence.exe` | Windows development player (automation endpoint on) |
| `pwsh tools/build.ps1 -Release [-Product Prologue]` | `Build/WindowsRelease/<Product>/Convergence.exe` | Windows release player (a store build: no Developer options, like every release build); package it with `tools/release_windows.ps1` ("Windows" below) |
| `pwsh tools/build.ps1 -Platform iOS [-Product Prologue]` | `Build/iOS` | **Xcode project** for the App Store: IL2CPP, iPhone only, iOS 17+, release (`-Dev`: development); signed and archived in Xcode on a Mac |
| `pwsh tools/build.ps1 -Platform WebGL` | `Build/WebGL` | WebGL |

`-Platform` and `-Target` are the same switch. Add `-SkipProse` to build with the committed story text instead of
pulling the latest from Prose first. `-Product` works on every platform (it sets the build's `productName`, ids, label
and the `CONVERGENCE_PROLOGUE` define for that build only, GG-T3079). The Android outputs carry the product in their
file name and the Windows release player in its folder; the exe is `Convergence.exe` for both (the Prologue's window
title and data folder are `Convergence Prologue`).

Release builds (Android and iOS without `-Dev`, Windows and WebGL with `-Release`) stop while any shipped asset lacks
the owner's sign-off ([signoff/README.md](signoff/README.md), GG-T3718). `-AllowUnsigned` builds anyway, with a loud
warning, for a local test of the release player that is never published. `tools/release.ps1` has no such switch.

### Android commands per product (GG-T3079, GG-T3080, GG-T3081)

| Product | Play bundle (`.aab`) | Production APK | Dev APK (emulator/test) |
|---|---|---|---|
| **Fall of Somnolith** (paid, `com.mindattic.convergence`) | `pwsh tools/build.ps1 -Platform Android -Product FallOfSomnolith` → `Build/AndroidRelease/FallOfSomnolith.aab` | `pwsh tools/build.ps1 -Platform Android -Product FallOfSomnolith -Apk` → the `.aab`, then `Build/AndroidRelease/FallOfSomnolith.apk` (`-ApkOnly`: from the existing `.aab`, no Unity) | `pwsh tools/build.ps1 -Platform Android -Product FallOfSomnolith -Dev` → `Build/Android/FallOfSomnolith.apk` |
| **Prologue** (free, `com.mindattic.convergence.prologue`) | `pwsh tools/build.ps1 -Platform Android -Product Prologue` → `Build/AndroidRelease/Prologue.aab` | `pwsh tools/build.ps1 -Platform Android -Product Prologue -Apk` → the `.aab`, then `Build/AndroidRelease/Prologue.apk` (`-ApkOnly` as above) | `pwsh tools/build.ps1 -Platform Android -Product Prologue -Dev` → `Build/Android/Prologue.apk` |

- **Play bundle**: IL2CPP, ARM64 only, release, signed with the upload key. This is what Play takes.
- **Production APK** (GG-T3080): `bundletool build-apks --mode=universal` on the release bundle (install-time asset pack
  included), extracted from the `.apks` to `<Product>.apk`, signed with the same upload key. For sideloading the release
  build on a phone; Play never sees it. Uses Unity's bundled bundletool and JDK (`GG_BUNDLETOOL` overrides the jar).
  `-Apk`/`-ApkOnly` refuse `-Dev` and any platform but Android.
- **Dev APK**: ARM64 (Unity 7 dropped x86_64), development, debug-signed, automation endpoint on
  (`tools/androidcheck.py`). `tools/deploy-apk.ps1` publishes the full game's one (below).
- **The release pipeline** for each product is `tools/release.ps1 -Product <Product>` and the upload is
  `python tools/play_upload.py --product <Product>` ("One-command release, per product" below).

**Signing today: debug only.** There is no upload keystore yet (GG-T1525, owner). Until there is, the release `.aab`
and production `.apk` build only with `GG_ANDROID_ALLOW_DEBUG_SIGNING=1` (in the environment or in
`android-signing.env`), are signed with the Android debug key, and say so in the output (`[Apk] DEBUG-SIGNED ...`).
They install on a test phone but Play refuses them; without the opt-in and without a keystore the build stops
("Signing" below). One upload key signs both products' uploads; Play App Signing gives each app its own signing key.

```powershell
# Today, without pwsh and without the upload key (local test builds only):
$env:GG_ANDROID_ALLOW_DEBUG_SIGNING = "1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Platform Android -Product Prologue -Apk
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Platform Android -Product FallOfSomnolith -Apk
```

## Product name (GG-T2195, two products since GG-T3077)

"Convergence" is the series name. It ships as two products, each its own store app with its own id ([PRODUCTS.md](PRODUCTS.md)
section 1 decides every value; `products.json` carries them; `ConvergenceBuild.BuildProductDef` reads the row for the
build's `-Product` and sets them for that build only, putting `ProjectSettings.asset` back afterwards, GG-T3079).
**A build leaves `ProjectSettings.asset` clean (GG-T3578).** A setting with one value for every build is committed: the
Android and iOS ids, scripting backends, IL2CPP code generation, the WebGL template. A setting that differs between builds,
or that only one build needs, is put back after it: the product's name and ids, the release bundle's min SDK (31; the file
keeps the dev APK's 26) and graphics APIs, version codes, signing, split binary, the iOS device family, edge gestures and
launch screen, and the preloaded assets (TextMesh Pro adds its settings during a build).
"GridGame" was the internal codename, now retired (GG-T2249); "Descent of Somnolith" was the full game's old subtitle
(the player-facing rename is GG-T3065).

| Where | Prologue | Fall of Somnolith | Set by |
|---|---|---|---|
| Store name field (Play, App Store) | Convergence: Prologue (21) | Convergence: Fall of Somnolith (30, the limit) | entered by hand from [STORE_LISTING.md](STORE_LISTING.md); `Name` in products.json |
| Price | Free | $4.99 up front | Play Console / App Store Connect pricing; `PriceUsd` |
| Title screen, credits, About | CONVERGENCE wordmark over "Prologue" | CONVERGENCE wordmark over "Fall of Somnolith"; the full title in credits and About | `GameApp.Series` / `Subtitle` / `Title` from `Product.Current` |
| Android package / iOS bundle id | `com.mindattic.convergence.prologue` | `com.mindattic.convergence` | `AndroidPackage` / `IosBundleId` |
| Android launcher label | Prologue | Convergence | `LauncherLabel`; `ConvergenceBuild.ApplyAndroidLabel` rewrites `app_name` in the generated Gradle project |
| iOS home-screen name | Prologue | Convergence | `LauncherLabel`; `ICloudEntitlements.SetDisplayName` writes `CFBundleDisplayName` into the exported Info.plist |
| Unity `productName` (Windows window title, iOS `CFBundleName`) | Convergence Prologue | Convergence | `ProductName` |
| Windows data folder | `LocalLow\MindAttic\Convergence Prologue` | `LocalLow\MindAttic\Convergence` | `productName` (below) |
| `.aab` / `.apk` file names | `Prologue.aab`, `Prologue.apk` | `FallOfSomnolith.aab`, `FallOfSomnolith.apk` | `tools/build.ps1 -Product` (GG-T3079) |
| Release notes, `release.json`, git tag | `docs/release/Prologue/`, `Prologue.release.json`, `v<version>+<build>-Prologue` | `docs/release/FallOfSomnolith/`, `FallOfSomnolith.release.json`, `v<version>+<build>-FallOfSomnolith` | `tools/release_products.py` (GG-T3081) |
| In-app purchases | none (`Monetized: false`) | none (`Monetized: false`) | `Monetized`; the code stays, switched off (GG-T3055) |
| Windows exe, the `<Release folder>\Convergence.Game` deploy and `Convergence.lnk` | Convergence | Convergence | the build paths above and `tools/run.ps1`, not `productName` (GG-T2269) |

`productName` has no colon because on Windows it is half of the data folder and the PlayerPrefs key, and Windows
forbids a colon in folder names: `%USERPROFILE%\AppData\LocalLow\MindAttic\Convergence` holds the full game's `Profiles/`,
`Telemetry/`, `Diagnostics/`, `feedback/`, and `HKCU\Software\MindAttic\Convergence` holds the dev-options prefs; the
Prologue's go under `Convergence Prologue`, so the two never share saves and both can be installed at once. On Android
(`/Android/data/<package>/files`, prefs keyed by package) and iOS (the app sandbox, keyed by bundle id) the data location
follows the package and does not depend on `productName`. **Both package ids are permanent once uploaded**: a changed
id is a different app to the store, and phone saves are lost. The full game's changed once, before any upload:
`com.mindattic.gridgame` became `com.mindattic.convergence` (GG-T2250); on a test phone that still has the old build,
`adb uninstall com.mindattic.gridgame` first (its saves under the old package are not carried over). The two products
install side by side on one phone.

Until GG-T2249 the Windows folder and key were `LocalLow\MindAttic\GridGame` and `HKCU\Software\MindAttic\GridGame`. On the
first Windows launch as Convergence, `ProductRenameMigration` (Meta, called from `GameApp.OpenProfiles`, GG-T2248) copies
the four folders from the GridGame folder when the Convergence folder has no profiles (Profiles through a staging folder,
each file checked; files already in the new folder kept; the old folder never changed), copies the dev-options prefs from
the old key, logs what it copied (`[Profiles] copied N files from ...`) and writes `migrated-from-GridGame.txt` so it runs
once. `tools/import_feedback.py` reads `LocalLow\MindAttic\Convergence\feedback`, falling back to the GridGame folder.
Unity's own crash reports likewise move from `%TEMP%\MindAttic\GridGame\Crashes` to `%TEMP%\MindAttic\Convergence\Crashes`.

## Windows (GG-T3761)

`powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/release_windows.ps1 -Product Prologue` (or
`FallOfSomnolith`) runs `release_lint`, builds the release player into `Build/WindowsRelease/<Product>/` and writes beside
that folder:

- `<Product>-<version>-<build>-windows.zip`: the player in one top folder, without Unity's
  `..._ButDontShipItWithYourGame` and `..._BurstDebugInformation_DoNotShip` folders. The build number is the commit count.
- the same name with `.sha256`, and `<Product>.release.json` (product, version, build number, commit, SHA-256, sizes).

It uploads, tags and pushes nothing.

- **One commit.** It stops on uncommitted changes to tracked files and on untracked files under `Assets`, `Packages` or
  `ProjectSettings`, and again if the tree or HEAD changed during the build. In a checkout other agents are committing
  to, pause them or use a clean clone. It builds the committed story text; pull from Prose and commit first for newer text.
- **Sign-off.** The build stops while a shipped asset lacks the owner's sign-off, as on Android.
- **`-DryRun`** reports the tree, the lint and the sign-off, and builds nothing.
- **`-AllowUnsigned`** only proves that the release player compiles. It builds into `Build/WindowsUnsigned/<Product>/` with
  a `NOT_FOR_PUBLISHING.txt`, and makes no zip, hash or `release.json`. Never publish it.
- **Not code-signed.** There is no Windows signing certificate, so SmartScreen warns players on first launch.
- **Scripting backend.** Nothing sets one for Windows, so it is Unity 7's default, CoreCLR; Android and iOS set IL2CPP.

**Not yet proven (2026-12-22).** The packaging has only run on a stand-in build folder; no real Windows release build has
been made with this script.

## Android (Google Play)

**What the bundle is.** Package `com.mindattic.convergence` (Fall of Somnolith) or `com.mindattic.convergence.prologue` (Prologue), min SDK 31 (Android 12; the dev APK stays at 26), target SDK = the highest
platform installed with Unity (36 with Unity 7000.0.0b1; Play's minimum target rises every August), IL2CPP with
"optimize speed" code generation, ARM64 only (every Play device since 2019; x86_64 is only for the emulator APK),
Unity's default graphics APIs (Vulkan with a GLES3 fallback), portrait.

**Target devices (GG-T724, BIBLE §26.3).** Flagship iPhone, Samsung Galaxy (S, Z Fold, Z Flip) and Google Pixel
phones from 2021 on: a Snapdragon 8 Gen 1 / Exynos 2200 / Tensor G1 or newer. The chosen Android floor is **API 31
(Android 12)** for the release bundle; `BuildAndroidRelease` sets 31 (GG-T725; the
development APK keeps 26 for BlueStacks 5 and the emulator suite). Restricting who can install it is a **Play Console
device catalog** job (Release > Device catalog): include only Samsung and Google, exclude Galaxy A/M/F if wanted, RAM
< 6 GB, chips older than the floor, tablets and Chromebooks.

**Version.** `versionName` is `version.txt`. `versionCode` is the number of commits on the checked-out history
(`git rev-list --count HEAD`): it only grows on main, so a build of a newer commit always outranks the last upload and
nothing has to be remembered or committed. Set `GG_ANDROID_VERSION_CODE=<n>` to force one (for example a hotfix built
from an older commit, which must still be higher than anything uploaded). The build puts the project's own version code
back afterwards, so `ProjectSettings.asset` doesn't change. On a **shallow clone** (`git rev-parse
--is-shallow-repository` is true, as in a default CI checkout) the count is wrong, so the release build stops unless
`GG_ANDROID_VERSION_CODE` is set; fetch the full history or set it.

**The first build is slow.** Switching the project to Android re-imports every texture as ASTC and IL2CPP compiles the
whole game to C++: expect 20-40 minutes and several GB of RAM the first time, much less after. The next Windows build
switches back (also slower than usual once).

**Size budget (GG-T499).** Google Play caps the base module at **200 MB compressed download**. Measure a bundle
with bundletool (ships with Unity) rather than the .aab file size, which also carries the native debug symbols
(~22 MB in `BUNDLE-METADATA`, never downloaded):

```powershell
$t = "C:\Program Files\Unity\Hub\Editor\7000.0.0b1\Editor\Data\PlaybackEngines\AndroidPlayer"
& "$t\OpenJDK\bin\java.exe" -jar "$t\Tools\bundletool-all-1.17.2.jar" build-apks --bundle=Build\AndroidRelease\FallOfSomnolith.aab --output=gg.apks --overwrite
& "$t\OpenJDK\bin\java.exe" -jar "$t\Tools\bundletool-all-1.17.2.jar" get-size total --apks=gg.apks
```

The first bundle (2026-11-20) was 547 MB (545 MB download): Unity's automatic Android format had left the 81 JPEG
backdrops as raw RGB24, 13.5 MB each. `ConvergenceImport` (`Assets/Convergence/Editor/ConvergenceBuild.cs`) now gives Android its own
explicit settings, and Standalone/iOS/WebGL keep the defaults:

| Asset (Android only) | Setting | Compressed in the bundle |
|---|---|---|
| Backdrops, 81 | max 2048 (1024x2048), ASTC 8x8, best quality | 398 MB -> 30 MB |
| Portraits, 213 | max 1024, ASTC 6x6, best quality | 46 MB -> 43 MB |
| Music, 24 tracks (56 min) | Streaming Vorbis quality 0.35 (~75 kbps; Standalone 0.6) | 43 MB -> 31 MB |
| Engine + IL2CPP code (`lib/arm64-v8a`) | - | 28 MB |
| Everything else (fonts, VFX, data, icons, dex) | unchanged | ~30 MB |
| **Download (bundletool get-size total)** | | **545 MB -> 163 MB** |

**2026-12-07 (GG-T2434):** the download had grown to **252 MB** (over Play's 200 MB): the 261 actor thumbs (new since the
table above) imported as RGBA32 on Android (320 px NPOT with mips ignores the ASTC override; 136 MB) and the 32 Tutorial
lesson images fell back to raw RGB24 (42 MB). Thumbs now import at 256 (power of two), Tutorial and Vfx/Textures take
ASTC 6x6 on Android: **196.9 MB**, under Play's cap but over the 190 MB gate. What is left: ~128 MB of serialized assets
(portraits are the largest), 32 MB of music, 31 MB of native code. The owner chose Play Asset Delivery: `BuildAndroidRelease` turns on Unity's split application binary,
so the game's data ships as the install-time asset pack `UnityDataAssetPack` (Play installs it with the app; limit 1.5 GB)
and the **base module is 46 MB** of Play's 200 MB (total download base + pack: 197 MB). `tools/release.ps1` gates the base
module (`get-size total --modules=base`, 190 MB) and reports the total. The asset delivery library's foreground-service
permissions are removed from the launcher manifest (`RemoveUnusedPermissions`): install-time packs never use its
download service. Local install with packs: `bundletool build-apks --local-testing` then `install-apks`.

**2026-12-26 (GG-T3856, GG-T3858): remeasure at the next release build.** The set-piece backdrops, skies and road plates add several
large pictures to the install-time pack (not the base module); no Android build has been made since.

Headroom is about 37 MB. Every new backdrop costs ~0.37 MB, a portrait ~0.2 MB, a minute of music ~0.55 MB. ASTC
barely shrinks in the zip (portraits only zip well because of their transparent margins), so these per-asset costs add
up linearly. Visual check (2026-11-20, astcenc via `EditorUtility.CompressTexture`, viewed at 2x zoom): ASTC 8x8 on a
1024x2048 backdrop is slightly softer than 4x4 in fine detail but clean on the painted skies (PSNR 31-37 dB); a phone
shows a backdrop about 1080 px wide, so 1024x2048 is close to screen resolution. Portrait ASTC 6x6 looks the same as 4x4
(PSNR 38-42 dB); 4x4 would add only ~2.5 MB to the download but double the texture memory.

If the budget runs out, the next levers in order: portraits to ASTC 8x8 (~-10 MB, visibly softer line art), music to
Vorbis 0.25 or 32 kHz (~-5 MB), then **Play Asset Delivery** install-time asset packs (up to 1 GB each, outside the
200 MB base cap) for music or backdrops. PAD changes how those assets load (Addressables or AssetBundles instead of
`Resources.Load`), so it is a code change, not a setting.

Changing the import rules: bump `ConvergenceImport.GetVersion()` so Unity re-imports what they touch, then build Android
once and commit the rewritten `.meta` files (they record the Android override) with the rule change.

**System splash (GG-T1519).** Android 12+ shows its own splash on every cold start (Unity's splash is off). Every
Android build runs `ConvergenceAndroidSplash` (`Assets/Convergence/Editor/ConvergenceAndroidSplash.cs`), which calls
`ConvergenceBuild.ApplyAndroidSplash` on the generated `unityLibrary`: it copies
`Assets/Convergence/AppIcon/app-icon-adaptive-fore-432-00.png` to `res/drawable-nodpi/gg_splash_icon.png`, points
`windowSplashScreenAnimatedIcon` in `res/values-v31/styles.xml` at it, and writes the Player splash background
colour (`m_SplashScreenBackgroundColor`, #1F1F20, the in-game boot colour) into `staticSplashScreenBackgroundColor`
in `res/values/colors.xml`. Nothing is set in the Editor; a missing file or item only logs a warning in the build log.

### Signing (one-time setup, the owner)

Google Play uses **Play App Signing**: Google holds the key that signs what players download; you sign uploads with
your own **upload key**. If the upload key is lost, Google can reset it (Play Console > Setup > App signing), so it
is replaceable, but keep it backed up and keep its passwords out of git.

1. Create the upload keystore once (keytool ships with Unity's OpenJDK):

   ```powershell
   & "C:\Program Files\Unity\Hub\Editor\7000.0.0b1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" `
     -genkeypair -v -keystore D:\Secrets\gridgame-upload.jks -alias upload `
     -keyalg RSA -keysize 4096 -validity 10000
   ```

   It asks for a keystore password and your name/organisation. Keep the file **outside the repo** (or anywhere: git
   ignores `*.jks` and `*.keystore`). Back it up somewhere safe (a password manager's file attachment works).

2. Create `android-signing.env` in the repo root (git-ignored; never commit it):

   ```
   GG_ANDROID_KEYSTORE=D:\Secrets\gridgame-upload.jks
   GG_ANDROID_KEYSTORE_PASS=<keystore password>
   GG_ANDROID_KEY_ALIAS=upload
   GG_ANDROID_KEY_PASS=<key password; omit if it is the same as the keystore password>
   ```

   The same four can be environment variables instead (a CI secret store, for example); the file wins when both
   exist. `tools/build.ps1` passes them to Unity's process only. Unity keeps passwords in memory and never writes them
   to ProjectSettings; the build also puts the keystore path back afterwards, so no machine's key path is committed.

3. `pwsh tools/build.ps1 -Platform Android`. The log (`Logs/build-Android.log`) says
   `[Build] Android: signing with the upload key 'upload' from gridgame-upload.jks`.

**Without a keystore** (unset, or the file is missing) the release build stops before changing any settings, so a
scripted release can't go green with a bundle Play would refuse. For a local test bundle signed with Unity's debug key
(fine for `bundletool` testing on your own phone, not for upload), opt in with `-allowDebugSigning` or
`GG_ANDROID_ALLOW_DEBUG_SIGNING=1` (it can go in `android-signing.env`). An empty `GG_ANDROID_KEY_PASS` counts as unset
and falls back to the keystore password.

### Testing a bundle on a phone

An `.aab` doesn't install directly. Either upload it to an **internal testing** track in Play Console (fastest real
test, installs from the Play Store on your devices), or use `bundletool`:

```powershell
java -jar bundletool.jar build-apks --bundle=Build\AndroidRelease\Prologue.aab --output=gg.apks --connected-device `
  --ks=D:\Secrets\gridgame-upload.jks --ks-key-alias=upload
java -jar bundletool.jar install-apks --apks=gg.apks
```

(`FallOfSomnolith.aab` the same way.) The production APK skips bundletool: `adb install -r Build\AndroidRelease\Prologue.apk`
(or `FallOfSomnolith.apk`; `-Apk` above). For day-to-day testing the `-Dev` APK is simpler:
`adb install -r Build\Android\FallOfSomnolith.apk` (or `Prologue.apk`).

### Profiling on a real phone (GG-T481, the owner)

Targets are flagship iPhone, Galaxy and Pixel ([BIBLE 26.3](BIBLE.md#263-adaptive-stage-gg-t169)). Static finding: the
backdrop memory item is already handled by the Android ASTC import above (81 backdrops, 30 MB, not 4.5 MB each); no
oversized textures found. What needs a device (install the `-Dev` APK, `adb devices` must list the phone):

1. Frame time in a big battle: start a late-stage battle with 4 heroes and many foes, then
   `adb shell dumpsys gfxinfo com.mindattic.convergence framestats` (reset first with `... reset`) after a minute of play;
   read 50th/90th/99th percentile frame time and janky-frame %. Target: 90th percentile under the display refresh
   interval (16.7 ms at 60 Hz). The in-game `fps` value is also on the automation endpoint (`state`).
2. Memory: `adb shell dumpsys meminfo com.mindattic.convergence` at title, hub, and after 10 battles in a row (watch
   Graphics, Native, TOTAL PSS for growth); note the peak.
3. Load times: `adb shell am start -W -n <package>/<activity>` gives cold-start TotalTime; time hub to battle by eye
   or screen recording.
4. Battery: `adb shell dumpsys batterystats --reset`, play 30 minutes, then `dumpsys batterystats` and note the
   app's mAh and screen-on drain per hour.
5. For hot spots, attach the Unity Profiler over USB to a dev build made with `tools/build.ps1 -Profiler` (GG-T3613: only
   that makes it a Unity Development build; Autoconnect Profiler), or capture a
   Perfetto trace. File each finding as its own fix ticket with the numbers.

### Thermal step-down (GG-T1548)

While the phone reports thermal throttling the game drops its frame cap to 30 and halves the Effects amount, and
puts the player's Settings back after 30 s of reading cool ([BIBLE §30](BIBLE.md#30-performance-budgets)). Thresholds:
Adaptive Performance `ThrottlingImminent`/`Throttling` is hot and `NoWarning` cool, when a provider is active (Android
needs the Adaptive Performance Android provider enabled in Project Settings > Adaptive Performance); otherwise iOS
`NSProcessInfo.thermalState` serious/critical is hot and nominal/fair cool (`Plugins/iOS/GGThermal.mm`). To see it on a
development build, watch the log for `[Thermal]` lines while the phone heats up.

### Playing on emulated devices: Android Emulator Suite (GG-T547)

To play the whole game with the mouse as it looks on a given phone or tablet, use the **Android Emulator Suite**
(its own repo, `D:\Projects\MindAttic\Android.Emulator.Suite`; deployed to
`<Release folder>\Android.Emulator.Suite\AndroidEmulatorSuite.exe`, Desktop shortcut "Android Emulator Suite").

1. Publish the APK: `powershell -ExecutionPolicy Bypass -File tools\deploy-apk.ps1 -Build` builds the `-Dev` APK
   and copies it to `<Release folder>\Convergence.Game\Convergence.apk` (with `Convergence.txt`: version, commit, build
   time), plus the same pair as `GridGame.apk`/`GridGame.txt`, which the suite's entry still installs until GG-T2261. Without `-Build` it publishes the APK already in `Build\Android`. The suite's **Build APK** button runs the
   same command.
2. Open the suite: app **GridGame**, pick a device from the gallery (about 100 real phones, foldables, tablets
   and iPhone/iPad aspect profiles, with photo and specs; search and filter by form), pick an emulator (Android
   Emulator, BlueStacks 5 or LDPlayer; only installed ones show), press **Launch**.
3. The emulator boots shaped like that device (the Android Emulator gets the device's exact panel: resolution and
   density, so the window has its aspect), the APK installs when missing or newer, and the game starts. Click = tap,
   drag = drag. **Reinstall APK** installs again keeping the save; **Reset to native** restores the emulator's own
   display; **Stop** closes it.

Notes: the Android Emulator is the reference (ARM64 image, real GPU). The suite hides the emulator's Vulkan, so the
game runs on OpenGL ES 3 there: on the emulator's Vulkan driver the development APK crashed about three minutes in
(a development build labels every Vulkan object). The development APK is now OpenGL ES 3 first with Vulkan as the
fallback, so any emulator runs it without hiding Vulkan; `-vulkan` still builds a Vulkan-only APK for diagnostics,
and the release bundle keeps Unity's default list (GG-T549). Verified 2026-11-21 on Pixel 7 (20:9), Galaxy Z Flip6 (22:9), iPad 9th gen (4:3), a 480 x 800 mdpi phone
and BlueStacks 5; findings filed as GG-T548 (telemetry error console), GG-T550 (4:3 list screens), GG-T551 (tiny text
at 480 x 800). LDPlayer 4 is Android 7.1 and can't install
Convergence (min SDK 26); BlueStacks 5 (Android 9) can. Run one emulator at a time. The development APK shows Unity's
"Development Build" mark and has the automation endpoint (`tools/androidcheck.py` drives it over `adb forward`).

An x86_64 Android 14 image (the `gaiden` AVD) crashes the Unity 7 APK with SIGILL soon after the title, logged as
`ndk_translation: Undefined instruction 0xd50320bf`: Unity's `libunity.so` uses the ARM64 `SEVL` instruction, which that
image's ARM translator lacks. It is an emulator limit, not a game bug: every ARM64 phone has `SEVL` (GG-T3782,
2026-12-23).

### Google Play Console: two apps (the owner)

Two products are **two Play apps** under one developer account: **Convergence: Prologue**
(`com.mindattic.convergence.prologue`, free) and **Convergence: Fall of Somnolith** (`com.mindattic.convergence`,
US$4.99). Each has its own store listing, content rating, data-safety form, testers, tracks, release notes and Play
App Signing key; they share the developer account, the upload key (once it exists, GG-T1525), the API-access service
account and one Play Games Services project. Every value below comes from [PRODUCTS.md](PRODUCTS.md).

Once, for the account:

1. A Google Play developer account (one-time US$25), identity verification.
2. A **payments profile** (Setup > Payments profile): a paid app can't be priced without one. Only Fall of Somnolith
   needs it, but it belongs to the account.
3. API access for the scripted upload ("Scripted upload" below): one Google Cloud project and one service account, given
   release permission on **both** apps (Users and permissions > the service account > App permissions).

For each app (do Fall of Somnolith first: the Play Games project and the Prologue's store link point at it):

| Step | Fall of Somnolith | Prologue |
|---|---|---|
| Create the app (All apps > Create app) | Name "Convergence: Fall of Somnolith", default language, **Game**, **Paid** | Name "Convergence: Prologue", default language, **Game**, **Free** |
| Price (Monetize > App pricing) | **US$4.99**, Play converts the other countries (adjust by hand if wanted) | none |
| First upload, any track | `tools/release.ps1 -Product FallOfSomnolith`, then `python tools/play_upload.py --product FallOfSomnolith --validate` and again without `--validate` (or drag `FallOfSomnolith.aab` into the internal track) | the same with `Prologue` |
| App signing | accept **Play App Signing** on the first upload; the bundle's signature registers the upload key | the same; the same upload key, its own app signing key |
| Store listing | icon 512x512, feature graphic 1024x500, phone screenshots, text from [STORE_LISTING.md](STORE_LISTING.md) | the same, its own text and art; the Prologue band on the icon |
| Policy forms | content rating questionnaire, data-safety form, privacy policy URL (GG-T472 drafts these), target audience, ads declaration (none) | the same answers (same game code and data handling) |
| In-app products | none | none |
| Closed test | new personal developer accounts must run a **closed test with at least 12 testers for 14 days** before production | the same, per app |
| Play Games Services | create the project ("Cloud save" below) | link this app to the **same** project ("Cloud save" below) |

**Free and paid are permanent.** Play doesn't let a free app become paid. Create the Prologue as Free and Fall of
Somnolith as Paid from the start: Fall of Somnolith can still drop its price to free later, but the reverse needs a new
app and a new package id.

**No in-app purchases (owner 2026-12-15).** `Monetized` is `false` for both products in `products.json`, so Diamonds,
offers, the season pass and paywalls stay in the code but are hidden and never granted, and no in-app products are
created in either app. Kept for a later product, not deleted: the products would be `diamonds_100/500/1000/2500`
(GG-T471), creatable only after a bundle with the billing permission is on some track, titled `diamonds_100` "100
Aetherite Shards", `diamonds_500` "500 Aetherite Shards", `diamonds_1000` "1,000 Aetherite Shards", `diamonds_2500`
"2,500 Aetherite Shards" (the ids keep the old word and must not change; GG-T568), description "Mana Shards for
Convergence: a random summon, an instant Rested refill or a lucky craft.", the same on App Store Connect.

**No billing permission or billing code while `Monetized` is off (GG-T3726).** Unity IAP stays installed, and its library
declares `com.android.vending.BILLING`. `RemoveUnusedPermissions` (`Editor/ConvergenceAndroidSplash.cs`) takes the
permission out of the merged manifest with `tools:node="remove"`, `DiamondStores` never makes the Unity IAP store and
`StorefrontCountry` never asks Play for the country. `tools/check_aab.py` fails a bundle that still has the permission,
because [play-data-safety.md](legal/play-data-safety.md) does not list it. Turning `Monetized` on brings all of it back;
the data safety answers must then change too.

**Play Billing Library (GG-T1517; matters only when a product turns `Monetized` on).** Play requires Billing Library 8 or newer for new apps and updates (version 7 ran out its extension on 1 Nov 2026; check the Play Console deprecation page for the current date). `com.unity.purchasing` 5.4.4 bundles **9.0.0** (`Plugins/UnityPurchasing/Android/IAPResolver/IAPAndroidDependencies.cs`, `com.android.billingclient:billing:9.0.0`), so no package upgrade is needed; re-check the bundled version on every Unity IAP bump. `GG_IAP` is defined by `Convergence.App.asmdef`'s `versionDefines` whenever `com.unity.purchasing` >= 5.0.0 is installed, in every build including the Android release, not by Player Settings.

**One-command release, per product (GG-T1513, GG-T3081).** One run releases one product:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/release.ps1 -Product FallOfSomnolith [-DryRun] [-SkipProse] [-MaxMB 190]
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/release.ps1 -Product Prologue [-DryRun] [-SkipProse] [-MaxMB 190]
```

(`pwsh -File tools/release.ps1 ...` where PowerShell 7 is installed; Windows PowerShell 5.1 is enough.) `-Product` is
named as `tools/build.ps1 -Product` names it (`FallOfSomnolith`, the default, or `Prologue`), and
`tools/release_products.py` derives every per-product name from `products.json`, so release.ps1, check_aab.py,
play_upload.py and release_notes.py agree (`python tools/release_products.py Prologue --field package` prints one). In
order, it:

1. reads the product's row (`AndroidPackage`, `Name`) from `products.json`;
2. runs `tools/release_lint.py` and stops on any finding not in `tools/release_lint_baseline.json` (`-DryRun` only
   reports);
3. builds `Build/AndroidRelease/<Product>.aab` (`tools/build.ps1 -Target Android -Product <Product>`) and checks the
   target SDK in `Logs/build-Android.log` (36 or more);
4. gates the base module with bundletool `get-size total --modules=base` against the product's limit
   (`$maxMbByProduct` in release.ps1: 190 MB of Play's 200 MB for each today; `-MaxMB` overrides) and reports the total;
5. runs `python tools/check_aab.py --product <Product>` (64-bit, 16 KB pages, permissions, aspect, and the manifest
   package must be the product's `AndroidPackage`);
6. writes the release notes with `python tools/release_notes.py --product <Product>` into `docs/release/<Product>/`,
   from the commits since that product's last `v*-<Product>` tag;
7. writes `Build/AndroidRelease/<Product>.release.json` (product, package, version, buildNumber, sizes, sha256, notes)
   and tags `v<version>+<build>-<Product>` locally. Pushing the tag is the owner's step.

`-DryRun` skips the build and the tag, prints the release notes instead of writing them, runs the size gate and
check_aab only when the product's bundle is already built, and never writes release.json. Neither mode uploads or
pushes anything. Each product's tags, notes and release.json are independent, so the two release on their own
schedules. A failing tool's output (check_aab's `FAIL` lines) is printed before the script stops.

**Scripted upload (GG-T1514).** `python tools/play_upload.py --product <Product>` sends `Build/AndroidRelease/<Product>.aab`
to that product's Play app (the package from `products.json`) through the Developer API (edit, bundle, track with the
release notes, commit). Setup, once: `pip install google-api-python-client google-auth`; in Play Console > Setup > API
access link a Google Cloud project, create a service account and give it release permission on both apps; download its
JSON key and keep it outside git (`play-service-account*.json` is ignored); point `GG_PLAY_SERVICE_ACCOUNT` at it or put
`GG_PLAY_SERVICE_ACCOUNT=<path>` in the git-ignored `play-publisher.env`. `--validate` does everything but commit (run
it first); `--track closed|production` and `--rollout 0.1` pick another track and a staged rollout. It refuses a
release.json written for another product or package, refuses when `<Product>.release.json`'s sha256 does not match the
.aab, and names the release `v<version>+<code>-<Product>`. Debug-signed bundles (no upload key yet) are refused by Play.

### Cloud save: Play Games Saved Games (GG-T608)

The game side is built and inert (BIBLE §15.2): `Meta/CloudSave` (names, snapshot body, which copy wins, the upload
debounce), `App/Services/CloudSaves` (upload after `Persist`, the "Use the cloud save from …?" offer before a load,
Load Game's **Restore from cloud**) and `App/Services/PlayGamesCloudBackend` (compiled only with the `GG_PLAY_GAMES`
define in an Android player). Turning it on needs, in order:

1. **The owner, Play Console:** the app exists (above) → *Grow > Play Games Services > Setup and management >
   Configuration*: in Fall of Somnolith's app, create the Play Games Services project, add an **Android OAuth credential** for
   package `com.mindattic.convergence` with the SHA-1 of the **app signing key** (Play App Signing page) and a second one
   with the **upload key**'s SHA-1 (for sideloaded test builds), turn on **Saved Games** (*Configuration > Properties*),
   add the testers under *Testers*, and publish the Play Games configuration. Then, in the **Prologue**'s app, open the
   same page and choose to use the **existing** project (Fall of Somnolith's), adding an Android OAuth credential for
   `com.mindattic.convergence.prologue` with its own app signing key SHA-1 (and the upload key SHA-1). **One Play
   Games Services project links both apps**: saved games belong to the project, not the package, which is how the
   Prologue's completion flag reaches the full game ([PRODUCTS.md](PRODUCTS.md) section 4); two projects would give
   two unreadable save spaces. Send the agent the **application id** (the 12-digit number shown at the top of that
   page, the same for both apps) — nothing else is secret or needed.
2. **An agent, with that id:** add the Google Play Games plugin for Unity (v11 or newer, the
   `com.google.play.games` package from github.com/playgameservices/play-games-plugin-for-unity) to
   `Packages/manifest.json`; write the id into the plugin's Android setup (`GooglePlayGames/.../GameInfo.cs` and
   `Assets/Plugins/Android/GooglePlayGamesManifest.androidlib`, which the plugin's setup step generates from the id —
   do it from a script, not the Editor window); add the plugin's runtime assembly to `Convergence.App.asmdef`
   `references`; add `GG_PLAY_GAMES` to the Android scripting define symbols in `ProjectSettings/ProjectSettings.asset`;
   then build the Android bundle and confirm `PlayGamesCloudBackend` compiles against the installed plugin version
   (it was written against the v11 `ISavedGameClient` API without the package present).
3. **Check on a phone** signed into a tester account: play a minute, background the app, reinstall (or a second phone),
   Load Game > **Restore from cloud** brings the slot back; then play further on one phone and Continue on the other
   offers the newer cloud save.

## Crash and error reporting (GG-T484)

What a release build does today, and what is still the owner's call:

- **Native crashes and ANRs (Android): Google Play's Android vitals**, with no SDK. Play Console > Quality > Android
  vitals lists crashes and "app not responding" freezes from every player who opted into usage sharing. The release
  bundle embeds IL2CPP's native symbol table (`symbols` in the .aab), so the stacks there are readable without
  uploading anything by hand.
- **C# exceptions don't crash a Unity game** (Unity logs them and carries on), so vitals never sees them. Every one is
  written, in every build, to the device's own error log by `CrashReporter` (`App/Services/CrashReporter.cs`):
  `<persistentDataPath>/Diagnostics/errors.jsonl`, one JSON line per exception (time, app version, platform, OS,
  device model, type, message, stack), rolled at 256 KB, at most 50 records a launch and 3 of the same exception.
  Paths are scrubbed: the data folder becomes `<data>`, a user's home folder `<user>`, a profile name `<profile>`. No
  save data, device id, account or IP is in it. On Android it's under
  `/sdcard/Android/data/com.mindattic.convergence/files/Diagnostics/` (`adb pull` it from a test phone).
- **MindAttic.Telemetry** gets the same record as an `exception` event, but only where telemetry runs at all: the
  editor and development builds (it is gated off in release builds and writes to the local disk, `R:\Telemetry`, so
  it can't carry reports from players' phones). That is why it isn't the release sink. On phones and tablets
  (development builds), `GameTelemetry` (`App/Services/GameTelemetry.cs`, GG-T548) writes it under
  `<persistentDataPath>/Telemetry/Convergence/` instead (Android: `/sdcard/Android/data/com.mindattic.convergence/files/Telemetry/`),
  keeps the newest 20 sessions, and logs a failure as a plain line, never a red error over the battle.
- **Not built: sending managed exceptions home from players' phones.** It needs a service and a privacy-policy line,
  so it waits for the owner's pick. Options, cheapest first: (1) **Unity Cloud Diagnostics** (free tier; link the
  project to a Unity Cloud project id, add `com.unity.services.cloud-diagnostics`); (2) **Firebase Crashlytics** (free;
  needs a Firebase project and its `google-services.json`, adds the Firebase SDK); (3) **Sentry** (free tier, one DSN
  string). Whichever is picked, `CrashReporter.Record` is the one place to forward from, and the Play data-safety form
  (GG-T472) must then declare "crash logs" and "diagnostics", collected, not shared, not linked to the user.

## iOS (GG-T479; the Xcode steps need a Mac and an Apple account, the owner)

**The export (any machine, Windows included).** `pwsh tools/build.ps1 -Platform iOS` (or the Editor menu **Convergence >
Export iOS Xcode Project**) runs `ConvergenceBuild.BuildIOS` and writes an **Xcode project folder**, `Build/iOS`
(`Unity-iPhone.xcodeproj` inside). Windows can export it (the iOSSupport module is installed with Unity 7000.0.0b1);
only Xcode on a Mac can compile, sign, archive and upload it. What the export sets:

| Setting | Value | Why |
|---|---|---|
| Bundle id | `com.mindattic.convergence` (`ConvergenceBuild.IosBundleId`, the same as the Play package) | the App Store Connect record must match |
| Scripting backend | IL2CPP, "optimize speed" code generation | iOS's only backend; ARM64 is the only iOS architecture |
| Devices | iPhone only (`targetDevice` set to iPhone only by the build) | GG-T724: iPads would only letterbox |
| Minimum iOS | **17.0** (`ConvergenceBuild.IosMinimumVersion`) | GG-T724, BIBLE §26.3: iPhone 13 (A15) and newer flagships |
| Orientation | portrait, full screen, status bar hidden | the stage is portrait-only |
| Version | `CFBundleShortVersionString` = `version.txt`; `CFBundleVersion` (build number) = the commit count, like the Play version code | App Store Connect refuses an upload whose build number isn't higher than the last one for that version; `GG_IOS_BUILD_NUMBER=<n>` forces one (shallow clones stop the build, as on Android) |
| Signing | automatic signing for `GG_IOS_TEAM_ID` when that environment variable is set; otherwise none (pick the team in Xcode) | the team id is not a secret, but the build puts the project's own signing settings and build number back afterwards so `ProjectSettings.asset` never records a team |
| Release / development | release; `-Dev` (or `GG_IOS_DEV=1`) exports a development build | |
| Privacy manifest | `Plugins/iOS/PrivacyInfo.xcprivacy`, copied into the app target by `Editor/IosPrivacyCompliance` (Unity also merges it into UnityFramework's) | App Store Connect rejects uploads without required-reason declarations (GG-T1532; what it declares: `docs/legal/app-privacy-labels.md`) |
| Export compliance | `ITSAppUsesNonExemptEncryption = false` in Info.plist (`Editor/IosPrivacyCompliance`) | only exempt crypto (OS HTTPS, SHA-256 hashing), so no per-upload question; the export **fails** if it links AdSupport or AppTrackingTransparency or declares `NSUserTrackingUsageDescription`, since the game does not track |
| App icon | `Assets/Convergence/AppIcon/app-icon-ios-SIZE-00.png` (20 to 1024 px, RGB), assigned to every iOS icon kind (App, Spotlight, Settings, Notification, Marketing) by `ConvergenceBuild.ApplyAppIcons` | the App Store rejects an icon with alpha so `python tools/app_icon.py` writes the full-bleed icons without one, from the cut-out picture in `Art/AppIcon/somnolith.png`; rerun it whenever that changes (GG-T1533, GG-T3857) |
| Launch screen | image and background (relative): the adaptive foreground logo `app-icon-adaptive-fore-432-00.png` at 50% of the screen width (`IosLaunchLogoFillPct`) on #1F1F20 (`SplashScreen.backgroundColor`, the in-game boot colour), set by `ConvergenceBuild.ApplyIosLaunchScreen` from `BuildIOS` | matches the Android 12 splash (GG-T1519) instead of Unity's default (GG-T1533) |

The first export is slow (the project switches to iOS and re-imports textures; IL2CPP converts the game to C++), as
with Android; the next Windows build switches back.

**Not checked from Windows (2026-11-24).** No Mac or Apple account was available when `BuildIOS` was written, so the
exported project has never been compiled, signed or run on an iPhone. The first Mac build is the real test; file what
breaks against GG-T479's epic (GG-T477).

### Owner checklist (one time)

1. **Apple Developer Program** (US$99/year), enrolled as an individual or as an organisation (an organisation needs a
   D-U-N-S number and shows the company as the seller). Note your **Team ID** (developer.apple.com > Account >
   Membership details; 10 characters).
2. **A Mac with the current Xcode** from the Mac App Store (open it once to install its components). Unity isn't
   needed on the Mac if the export is made on Windows and copied over; copy it as a zip so file permissions survive,
   and if Xcode reports a "Permission denied" build phase script, run `chmod +x` on the scripts it names in the
   exported folder.
3. **App Store Connect** (appstoreconnect.apple.com) > Apps > New App: platform iOS, name, primary language, bundle
   id `com.mindattic.convergence` (register it first under Certificates, Identifiers & Profiles > Identifiers if it isn't
   offered; enable the **In-App Purchase** capability there), SKU (any unique string, e.g. `convergence`).
4. **Agreements, Tax and Banking**: accept the Paid Apps agreement and fill in banking and tax; in-app purchases can't
   be sold (or even tested in the sandbox reliably) until it is active.
5. **In-app purchases: none today** (`Monetized` is false in both products), so skip this step. Kept for a later product
   that sells: Monetization > In-App Purchases, four **consumables** with product ids
   `diamonds_100`, `diamonds_500`, `diamonds_1000`, `diamonds_2500` and the display titles listed in the Play
   Console section above, prices matching $0.99/$4.99/$9.99/$24.99 tiers (BIBLE: $1/$5/$10/$25), a review screenshot
   each. Add a **sandbox tester** (Users and Access > Sandbox) for purchase tests.

### Signing, archiving and uploading (each release)

1. Export: on Windows `pwsh tools/build.ps1 -Platform iOS`, optionally with `$env:GG_IOS_TEAM_ID = "<Team ID>"` set
   first so the project already has automatic signing for your team. Copy `Build/iOS` to the Mac.
2. Open `Unity-iPhone.xcodeproj` in Xcode. Select the **Unity-iPhone** target > **Signing & Capabilities**: tick
   **Automatically manage signing**, pick your **Team** (skip if `GG_IOS_TEAM_ID` was set). Xcode creates the
   distribution certificate and App Store provisioning profile itself. Do the same Team pick for the
   **UnityFramework** target if Xcode flags it.
3. Still in Signing & Capabilities, add **+ Capability > In-App Purchase** if it isn't listed (Unity IAP usually adds
   it). **iCloud** (Key-value storage only) is added by the export itself for cloud save (GG-T609, "Cloud save:
   iCloud" below); leave Game Center and Push off until a feature needs them.
4. Scheme destination **Any iOS Device (arm64)**, then **Product > Archive**. The Organizer opens with the archive.
5. **Distribute App > App Store Connect > Upload** (keep "Upload your app's symbols" on so crash reports in Xcode's
   Organizer and App Store Connect are readable). Processing takes 5-30 minutes; you get an email.
6. **TestFlight**: the build appears under the app's TestFlight tab. The export-compliance question is answered by the
   Info.plist (`ITSAppUsesNonExemptEncryption = false`); if App Store Connect still asks, the answer is "None of the
   algorithms mentioned above". Add yourself as an internal tester, and
   install through the TestFlight app on the iPhone. Test a sandbox purchase there.
7. **App Store submission**: App Privacy answers (the "nutrition label": declare what the game actually sends; today
   the error log stays on the device, so revisit this if a crash service is added (GG-T484), and keep it consistent
   with the Play data-safety form, GG-T472), age
   rating questionnaire, screenshots for the largest iPhone size App Store Connect asks for (currently 6.9-inch, 1320 x
   2868 portrait), description, keywords, support and privacy
   policy URLs, then pick the build and **Submit for Review**.

### Cloud save: iCloud (GG-T609)

The game side is built (BIBLE §15.2) and inert until the steps below are done. iOS uses the **iCloud key-value store**
(NSUbiquitousKeyValueStore; no CloudKit, no iCloud Documents): `App/Services/ICloudCloudBackend` (compiled only into an
iOS player) behind the same `CloudSaves` layer as Play Games, the native bridge `Plugins/iOS/GGICloud.mm`, and
`Editor/ICloudEntitlements`, a post-build step that adds the **iCloud > Key-value storage** capability and its
entitlement (`com.apple.developer.ubiquity-kvstore-identifier`) to the exported Xcode project, so no one ticks it by
hand. Without an iCloud account on the phone, with iCloud off for the game, or without the entitlement, the backend
reports itself signed out and cloud save does nothing. The store holds 1 MB for the whole app (every profile's slots
together; a slot is tens of KB packed). Each owner step is its own ticket with the exact checklist:

1. **The owner, Apple developer account (GG-T1127):** Identifiers > App ID `com.mindattic.convergence` > tick **iCloud**
   with "Include CloudKit support" **off** > Save; regenerate manual provisioning profiles (automatic signing does it
   itself). Nothing to send back: there is no container id.
2. **The owner, Mac (GG-T1128):** export (`pwsh tools/build.ps1 -Platform iOS`), confirm Signing & Capabilities shows
   **iCloud** with **Key-value storage** ticked, build onto an iPhone (this is the first compile of `GGICloud.mm`) and
   read `[Cloud] sign-in ok` in Xcode's console.
3. **The owner, iPhones on one Apple ID (GG-T1129):** upload, Load Game > **Restore from cloud** after a reinstall, the
   newer-copy offer on Continue, the longest-play-time conflict, and nothing happening with iCloud off.

**Target devices (GG-T724, BIBLE §26.3).** iPhone 13 (A15) and newer flagships. App Store Connect can't exclude
models, so the iPhone SE and 12/13 mini are "not designed for" rather than blocked; the iOS 17.0 floor already drops
anything older than the iPhone XS/XR.

## Release player audit (2026-11-25, GG-T1120; re-checked 2026-12-22, GG-T3762)

What a release player (no `CONVERGENCE_DEV`, no editor; Unity 7 dropped `DEVELOPMENT_BUILD`) exposes.

**Every point below is checked in code only.** No release player was built or launched for the audit or the re-check.
Run one as part of the owner's closed test (GG-T1527) before calling checklist gate 12 proven.

| Point | In the code (2026-12-22) | Release player |
|---|---|---|
| Release switches | `Meta/Features.cs`: Crucible, Bounties, Caravan, LookPresets, Enchanter, DiamondStore and HeroRename on; Taming and Stamina off; `Monetized` from `products.json` (false in both). `InnRespecRow` no longer exists. Matches [RELEASE_CHECKLIST](RELEASE_CHECKLIST.md) gate 5 | not checked |
| Launch flags | `CommandLine.Has`/`Value` (`GameApp.cs`) return false/null without `-enableDebugOptions`, so `-allfeatures`, `-start`, `-saveRoot`, `-profile`, `-testmode`, `-demo`, `-endless`, `-scenario`, `-automation`, `-turnMode`, `-storefront`, `-skill` and the headless session do nothing | not checked |
| `--tour` | The deliberate exception (GG-T3525): read without `-enableDebugOptions`, as is `-tourStallSeconds`. It plays itself on a throwaway profile folder under the temporary cache, cleared at each start, and Esc quits | not checked |
| Profiles and shared readers | Without the opt-in the profile folder is `persistentDataPath/Profiles` (the throwaway folder on a tour), and `GameApp.Awake` undoes the mute and run-in-background that Unity.Shared's `-muted` and `--headless` set (GG-T1125). MindAttic.Media.Capture ignores `-capture` outside a capture build | not checked |
| AutomationServer | Every `AutomationServer*.cs` file and its calls in `GameApp.Awake` are inside `#if CONVERGENCE_DEV \|\| UNITY_EDITOR` | not checked |
| Developer options | Every release build is compiled with `CONVERGENCE_STORE`, so Settings > Developer can't be unlocked (GG-T2446) | not checked |
| Diamond store | The free `DevDiamondStore` is chosen only in the editor or a dev player. A release gets `UnityIapDiamondStore` on Android/iOS only with `GG_IAP` and `Features.RealMoney` on, else `UnconnectedDiamondStore`. `RealMoney` is off today, so no packs are offered | not checked |
| Crash, telemetry, culture | `CrashReporter.Install` is first in `GameApp.Awake`; `TelemetryUnity.IsTelemetryBuild` is false outside the editor, a Unity Development build and `MINDATTIC_TELEMETRY`; the invariant culture is set at `SubsystemRegistration` and again in `Boot` | not checked |
| The owner's copy | `tools/run.ps1` (`BuildWindowsOwner`) is not a release binary: it is built with `CONVERGENCE_DEV`, has the Developer Scene and options, and is never published (GG-T3742) | - |
| Build options | `BuildWindowsRelease` is a store build without `CONVERGENCE_DEV` and passes `BuildOptions.None`; `Development \| AllowDebugging` needs a dev build asked for with `-profiler` | not checked |
