# Builds a player. Windows default: the development player (with the automation endpoint compiled in).
#   pwsh tools/build.ps1 [-Release] [-Target|-Platform Windows|Android|iOS|WebGL] [-Product FallOfSomnolith|Prologue] [-Dev] [-Apk|-ApkOnly] [-SkipProse] [-SkipPrivateAssets] [-Profiler] [-AllowUnsigned]
# -Product (GG-T3079, docs/PRODUCTS.md): which product to build, default FallOfSomnolith. ConvergenceBuild (GG_PRODUCT) sets
# its application id, Android launcher label, iOS bundle id and display name, productName, the Prologue's
# CONVERGENCE_PROLOGUE define and the output names below (<Product> = FallOfSomnolith or Prologue).
# Android (GG-T478, docs/RELEASE_BUILD.md): the Google Play bundle Build/AndroidRelease/<Product>.aab (IL2CPP, ARM64,
# version code = commit count), signed with the upload key named in the git-ignored android-signing.env (or GG_ANDROID_*
# environment variables), debug-signed when there is none. -Dev instead builds the emulator APK
# Build/Android/<Product>.apk (ARM64, development, debug-signed; tools/androidcheck.py).
# -Apk (GG-T3080): after the release .aab, bundletool build-apks --mode=universal turns it into the production APK
# Build/AndroidRelease/<Product>.apk (release, install-time asset pack included), signed with the same upload key; with
# no key it signs with the Android debug keystore only under GG_ANDROID_ALLOW_DEBUG_SIGNING=1, and says so loudly.
# -ApkOnly does just that step on the existing Build/AndroidRelease/<Product>.aab, with no Unity build.
# iOS (GG-T479): exports the Xcode project Build/iOS (IL2CPP, iPhone only, iOS 17+); a Mac with Xcode signs, archives and
# uploads it. GG_IOS_TEAM_ID in the environment turns on automatic signing for that team. -Dev: a development export.
# GG-T355: first pulls the latest published story text from Prose into Content/Text (tools/prose-sync.ps1); with the
# Hub offline it warns and builds with the committed snapshot. -SkipProse (or GG_SKIP_PROSE=1) skips the pull.
# GG-T2906: then copies the private MindAttic.Assets repo's game-ready SFX and music into the git-ignored part of
# Resources/Audio (tools/private-assets.ps1) and stops if that checkout is missing. -SkipPrivateAssets (or
# GG_SKIP_PRIVATE_ASSETS=1) builds with the tracked placeholder audio only.
# GG-T3613: a dev player is not a Unity Development build (no 'Development Build' watermark); -Profiler (GG_PROFILER=1)
# makes it one, for the Unity Profiler, script debugging and PerfStats' GC, texture-memory and UI counters.
# GG-T3718: a release build (Android or iOS without -Dev, Windows or WebGL with -Release) stops unless the owner has
# signed off every shipped asset (tools/signoff.py check, docs/signoff/README.md). -AllowUnsigned builds anyway, for a
# local test of the release player that is never published. Development builds don't check.
# GG-T3761: the Windows release player is Build/WindowsRelease/<Product>/Convergence.exe. With -AllowUnsigned it goes to
# Build/WindowsUnsigned/<Product>/ instead, with a NOT_FOR_PUBLISHING.txt beside the exe. tools/release_windows.ps1 makes
# the package from the first and never from the second.
param(
    [switch]$Release,
    [Alias("Platform")]
    [ValidateSet("Windows", "Android", "iOS", "WebGL")]
    [string]$Target = "Windows",
    [switch]$Dev,
    [switch]$SkipProse,
    [switch]$SkipPrivateAssets,
    [ValidateSet("FallOfSomnolith", "Prologue")]
    [string]$Product = "FallOfSomnolith",
    [switch]$Apk,
    [switch]$ApkOnly,
    [switch]$Profiler,
    [switch]$AllowUnsigned
)
if ($ApkOnly) { $Apk = $true }
if ($Apk -and ($Target -ne "Android" -or $Dev)) {
    Write-Host "-Apk/-ApkOnly make the production APK from the release .aab: use them with -Platform Android and without -Dev." -ForegroundColor Red
    exit 2
}
$env:GG_PRODUCT = $Product.ToLowerInvariant()
# ConvergenceBuild.WindowsReleaseOutput reads this; set either way, so an earlier build's value never carries over.
$env:GG_UNSIGNED = if ($AllowUnsigned) { "1" } else { "" }
$root = Split-Path -Parent $PSScriptRoot

# GG-T3080: bundletool build-apks --mode=universal on Build/AndroidRelease/<Product>.aab, signed with the upload key from
# the GG_ANDROID_* variables (android-signing.env), or with the Android debug keystore when there is none and
# GG_ANDROID_ALLOW_DEBUG_SIGNING=1; extracts the universal APK to Build/AndroidRelease/<Product>.apk. Uses the bundletool
# and JDK that ship with the project's Unity (PlaybackEngines/AndroidPlayer). Returns an exit code.
function Build-UniversalApk {
    $outDir = Join-Path $root "Build/AndroidRelease"
    $aab = Join-Path $outDir "$Product.aab"
    $apk = Join-Path $outDir "$Product.apk"
    $apks = Join-Path $outDir "$Product.universal.apks"
    if (-not (Test-Path $aab)) { Write-Host "[Apk] $aab doesn't exist: build it first (tools/build.ps1 -Platform Android -Product $Product)." -ForegroundColor Red; return 1 }
    $age = (Get-Date) - (Get-Item $aab).LastWriteTime
    Write-Host ("[Apk] bundle: $aab ({0:N0} MB, built {1:yyyy-MM-dd HH:mm}, {2:N0} h ago)" -f ((Get-Item $aab).Length / 1MB), (Get-Item $aab).LastWriteTime, $age.TotalHours)

    $ver = (Select-String -Path "$root/ProjectSettings/ProjectVersion.txt" -Pattern "m_EditorVersion: (.+)").Matches[0].Groups[1].Value.Trim()
    $androidPlayer = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Data\PlaybackEngines\AndroidPlayer"
    $java = Join-Path $androidPlayer "OpenJDK\bin\java.exe"
    if (-not (Test-Path $java)) {
        $java = if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME "bin\java.exe"))) { Join-Path $env:JAVA_HOME "bin\java.exe" } else { $null }
    }
    if (-not $java) { Write-Host "[Apk] no Java: Unity $ver's OpenJDK ($androidPlayer\OpenJDK) is missing and JAVA_HOME isn't set." -ForegroundColor Red; return 1 }
    $bundletool = if ($env:GG_BUNDLETOOL -and (Test-Path $env:GG_BUNDLETOOL)) { $env:GG_BUNDLETOOL } else {
        Get-ChildItem -Path (Join-Path $androidPlayer "Tools") -Filter "bundletool*.jar" -ErrorAction SilentlyContinue |
            Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $bundletool) { Write-Host "[Apk] no bundletool: none under $androidPlayer\Tools; set GG_BUNDLETOOL to a bundletool-all jar." -ForegroundColor Red; return 1 }

    $store = $env:GG_ANDROID_KEYSTORE
    if ($store -and (Test-Path $store)) {
        $alias = if ($env:GG_ANDROID_KEY_ALIAS) { $env:GG_ANDROID_KEY_ALIAS } else { "upload" }
        $storePass = "$env:GG_ANDROID_KEYSTORE_PASS"
        # An empty GG_ANDROID_KEY_PASS means "same as the keystore", as in ConvergenceBuild.BuildAndroidRelease.
        $keyPass = if ($env:GG_ANDROID_KEY_PASS) { $env:GG_ANDROID_KEY_PASS } else { $storePass }
        Write-Host "[Apk] signing with the upload key '$alias' from $(Split-Path -Leaf $store)"
    } elseif ($env:GG_ANDROID_ALLOW_DEBUG_SIGNING -eq "1") {
        $store = Join-Path $env:USERPROFILE ".android\debug.keystore"
        $alias = "androiddebugkey"; $storePass = "android"; $keyPass = "android"
        if (-not (Test-Path $store)) {
            # The standard Android debug key (what Android Studio and Unity create on first use).
            $keytool = Join-Path (Split-Path -Parent $java) "keytool.exe"
            New-Item -ItemType Directory -Force (Split-Path -Parent $store) | Out-Null
            & $keytool -genkeypair -keystore $store -storepass android -keypass android -alias androiddebugkey `
                -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US" | Out-Null
            if ($LASTEXITCODE -ne 0) { Write-Host "[Apk] couldn't create the debug keystore $store" -ForegroundColor Red; return 1 }
        }
        $banner = "*" * 100
        Write-Host $banner -ForegroundColor Yellow
        Write-Host "[Apk] DEBUG-SIGNED: no GG_ANDROID_KEYSTORE / android-signing.env, so $Product.apk is signed with the Android" -ForegroundColor Yellow
        Write-Host "[Apk] DEBUG keystore ($store) because GG_ANDROID_ALLOW_DEBUG_SIGNING=1. For local testing only; NOT for release." -ForegroundColor Yellow
        Write-Host $banner -ForegroundColor Yellow
    } else {
        Write-Host ("[Apk] no upload key: " + $(if ($store) { "GG_ANDROID_KEYSTORE '$store' doesn't exist" } else { "GG_ANDROID_KEYSTORE isn't set (android-signing.env, docs/RELEASE_BUILD.md)" }) +
            ". Set GG_ANDROID_ALLOW_DEBUG_SIGNING=1 for a local DEBUG-signed APK.") -ForegroundColor Red
        return 1
    }

    Remove-Item -LiteralPath $apks -Force -ErrorAction SilentlyContinue
    Write-Host "[Apk] $(Split-Path -Leaf $bundletool) build-apks --mode=universal"
    # Passwords go on bundletool's command line only (pass:), never to a file.
    & $java -jar $bundletool build-apks "--bundle=$aab" "--output=$apks" --mode=universal --overwrite `
        "--ks=$store" "--ks-key-alias=$alias" "--ks-pass=pass:$storePass" "--key-pass=pass:$keyPass" | Out-Host
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $apks)) { Write-Host "[Apk] bundletool build-apks failed (exit $LASTEXITCODE)." -ForegroundColor Red; return 1 }
    try {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [System.IO.Compression.ZipFile]::OpenRead($apks)
        try {
            $entry = $zip.Entries | Where-Object { $_.FullName -eq "universal.apk" } | Select-Object -First 1
            if (-not $entry) { Write-Host "[Apk] $apks has no universal.apk." -ForegroundColor Red; return 1 }
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $apk, $true)
            # The .apks entry carries bundletool's fixed 1981 timestamp; date the APK by when it was made.
            (Get-Item -LiteralPath $apk).LastWriteTime = Get-Date
        } finally { $zip.Dispose() }
    } finally { Remove-Item -LiteralPath $apks -Force -ErrorAction SilentlyContinue }
    Write-Host ("[Apk] wrote $apk ({0:N0} MB)" -f ((Get-Item $apk).Length / 1MB)) -ForegroundColor Green
    return 0
}

if (-not $ApkOnly) {
    & "$PSScriptRoot/prose-sync.ps1" -Skip:$SkipProse
    # The Unity-side pre-build hook (ConvergenceBuild.SyncProse) sees this and does not pull a second time.
    $env:GG_PROSE_SYNCED = "1"

    & "$PSScriptRoot/private-assets.ps1" -Skip:$SkipPrivateAssets
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    # ConvergenceBuild.SyncPrivateAssets sees this and does not copy a second time.
    $env:GG_PRIVATE_ASSETS_SYNCED = "1"
}

# After the private assets are in place: the audio signed off is the audio that ships.
$isRelease = if ($Target -in "Android", "iOS") { -not $Dev } else { [bool]$Release }
if ($isRelease) {
    # GG-T3140: no shipped asset without a licence and source, and the Credits screen says so.
    & python "$PSScriptRoot/credits.py" --check | Out-Host
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[Credits] release build refused: a shipped asset has no licence record, or the credits are stale (docs/ASSET_LICENCES.md)." -ForegroundColor Red
        exit 1
    }
    & python "$PSScriptRoot/signoff.py" check --product $Product | Out-Host
    if ($LASTEXITCODE -ne 0) {
        if (-not $AllowUnsigned) {
            Write-Host "[Signoff] release build refused: every shipped asset needs the owner's sign-off first (docs/signoff/README.md). For a build that will never be published, add -AllowUnsigned." -ForegroundColor Red
            exit 1
        }
        Write-Host ""
        Write-Host "[Signoff] ************************************************************" -ForegroundColor Yellow
        Write-Host "[Signoff] *** UNSIGNED ASSETS: THIS BUILD MUST NOT BE PUBLISHED   ***" -ForegroundColor Yellow
        Write-Host "[Signoff] ************************************************************" -ForegroundColor Yellow
        Write-Host ""
    }
}

if ($Target -eq "Android" -and -not $Dev) {
    # Signing secrets live only in this git-ignored file or the environment; they reach Unity as environment variables
    # for this one process and are never written to the project.
    $signing = Join-Path $root "android-signing.env"
    if (Test-Path $signing) {
        foreach ($line in Get-Content $signing) {
            if ($line -match '^\s*(GG_ANDROID_[A-Z_]+)\s*=\s*(.*?)\s*$') {
                Set-Item -Path "env:$($Matches[1])" -Value $Matches[2]
            }
        }
        Write-Host "android-signing.env loaded"
    }
    if (-not $env:GG_ANDROID_KEYSTORE -and $env:GG_ANDROID_ALLOW_DEBUG_SIGNING -ne "1") {
        Write-Warning "No GG_ANDROID_KEYSTORE: the release build will stop. Set GG_ANDROID_ALLOW_DEBUG_SIGNING=1 for a local DEBUG-signed test bundle that Google Play will refuse (docs/RELEASE_BUILD.md)."
    }
}

if ($ApkOnly) { exit (Build-UniversalApk) }

if ($Profiler) { $env:GG_PROFILER = "1" }

# ConvergenceBuild.BuildIOS reads this (the Unity command line doesn't carry -Dev).
if ($Target -eq "iOS") { $env:GG_IOS_DEV = if ($Dev) { "1" } else { "" } }

$method = switch ($Target) {
    "Android" { if ($Dev) { "Convergence.EditorTools.ConvergenceBuild.BuildAndroid" } else { "Convergence.EditorTools.ConvergenceBuild.BuildAndroidRelease" } }
    "iOS" { "Convergence.EditorTools.ConvergenceBuild.BuildIOS" }
    "WebGL" { "Convergence.EditorTools.ConvergenceBuild.BuildWebGL" }
    "Windows" { if ($Release) { "Convergence.EditorTools.ConvergenceBuild.BuildWindowsRelease" } else { "Convergence.EditorTools.ConvergenceBuild.BuildWindowsDev" } }
}
& "$PSScriptRoot/unity.ps1" -Method $method -Log "build-$Target"
$code = $LASTEXITCODE
if ($code -eq 0 -and $Target -eq "Windows" -and $Release -and $AllowUnsigned) {
    $unsignedDir = Join-Path $root "Build/WindowsUnsigned/$Product"
    "NOT FOR PUBLISHING. $Product, built $(Get-Date -Format 'yyyy-MM-dd HH:mm') with -AllowUnsigned: the owner's asset sign-off was not enforced. For local testing only." |
        Set-Content (Join-Path $unsignedDir "NOT_FOR_PUBLISHING.txt") -Encoding ascii
    Write-Host "[Signoff] $unsignedDir is NOT FOR PUBLISHING (built with -AllowUnsigned)" -ForegroundColor Yellow
}
if ($code -ne 0 -or -not $Apk) { exit $code }
exit (Build-UniversalApk)
