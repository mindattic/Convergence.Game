# Builds a player. Windows default: the development player (with the automation endpoint compiled in).
#   pwsh tools/build.ps1 [-Release] [-Target|-Platform Windows|Android|iOS|WebGL] [-Product FallOfSomnolith|Prologue] [-Dev] [-SkipProse] [-SkipPrivateAssets]
# -Product (GG-T3079, docs/PRODUCTS.md): which product to build, default FallOfSomnolith. ConvergenceBuild (GG_PRODUCT) sets
# its application id, Android launcher label, iOS bundle id and display name, productName, the Prologue's
# CONVERGENCE_PROLOGUE define and the output names below (<Product> = FallOfSomnolith or Prologue).
# Android (GG-T478, docs/RELEASE_BUILD.md): the Google Play bundle Build/AndroidRelease/<Product>.aab (IL2CPP, ARM64,
# version code = commit count), signed with the upload key named in the git-ignored android-signing.env (or GG_ANDROID_*
# environment variables), debug-signed when there is none. -Dev instead builds the emulator APK
# Build/Android/<Product>.apk (ARM64, development, debug-signed; tools/androidcheck.py).
# iOS (GG-T479): exports the Xcode project Build/iOS (IL2CPP, iPhone only, iOS 17+); a Mac with Xcode signs, archives and
# uploads it. GG_IOS_TEAM_ID in the environment turns on automatic signing for that team. -Dev: a development export.
# GG-T355: first pulls the latest published story text from Prose into Content/Text (tools/prose-sync.ps1); with the
# Hub offline it warns and builds with the committed snapshot. -SkipProse (or GG_SKIP_PROSE=1) skips the pull.
# GG-T2906: then copies the private MindAttic.Assets repo's game-ready SFX and music into the git-ignored part of
# Resources/Audio (tools/private-assets.ps1) and stops if that checkout is missing. -SkipPrivateAssets (or
# GG_SKIP_PRIVATE_ASSETS=1) builds with the tracked placeholder audio only.
param(
    [switch]$Release,
    [Alias("Platform")]
    [ValidateSet("Windows", "Android", "iOS", "WebGL")]
    [string]$Target = "Windows",
    [switch]$Dev,
    [switch]$SkipProse,
    [switch]$SkipPrivateAssets,
    [ValidateSet("FallOfSomnolith", "Prologue")]
    [string]$Product = "FallOfSomnolith"
)
$env:GG_PRODUCT = $Product.ToLowerInvariant()
& "$PSScriptRoot/prose-sync.ps1" -Skip:$SkipProse
# The Unity-side pre-build hook (ConvergenceBuild.SyncProse) sees this and does not pull a second time.
$env:GG_PROSE_SYNCED = "1"

& "$PSScriptRoot/private-assets.ps1" -Skip:$SkipPrivateAssets
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
# ConvergenceBuild.SyncPrivateAssets sees this and does not copy a second time.
$env:GG_PRIVATE_ASSETS_SYNCED = "1"

if ($Target -eq "Android" -and -not $Dev) {
    # Signing secrets live only in this git-ignored file or the environment; they reach Unity as environment variables
    # for this one process and are never written to the project.
    $signing = Join-Path (Split-Path -Parent $PSScriptRoot) "android-signing.env"
    if (Test-Path $signing) {
        foreach ($line in Get-Content $signing) {
            if ($line -match '^\s*(GG_ANDROID_[A-Z_]+)\s*=\s*(.*?)\s*$') {
                Set-Item -Path "env:$($Matches[1])" -Value $Matches[2]
            }
        }
        Write-Host "android-signing.env loaded"
    }
    if (-not $env:GG_ANDROID_KEYSTORE) {
        Write-Warning "No GG_ANDROID_KEYSTORE: the release build will stop. Set GG_ANDROID_ALLOW_DEBUG_SIGNING=1 for a local DEBUG-signed test bundle that Google Play will refuse (docs/RELEASE_BUILD.md)."
    }
}

# ConvergenceBuild.BuildIOS reads this (the Unity command line doesn't carry -Dev).
if ($Target -eq "iOS") { $env:GG_IOS_DEV = if ($Dev) { "1" } else { "" } }

$method = switch ($Target) {
    "Android" { if ($Dev) { "Convergence.EditorTools.ConvergenceBuild.BuildAndroid" } else { "Convergence.EditorTools.ConvergenceBuild.BuildAndroidRelease" } }
    "iOS" { "Convergence.EditorTools.ConvergenceBuild.BuildIOS" }
    "WebGL" { "Convergence.EditorTools.ConvergenceBuild.BuildWebGL" }
    "Windows" { if ($Release) { "Convergence.EditorTools.ConvergenceBuild.BuildWindowsRelease" } else { "Convergence.EditorTools.ConvergenceBuild.BuildWindowsDev" } }
}
& "$PSScriptRoot/unity.ps1" -Method $method -Log "build-$Target"
exit $LASTEXITCODE
