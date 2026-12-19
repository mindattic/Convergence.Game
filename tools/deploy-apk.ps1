#Requires -Version 5.1
<#
.SYNOPSIS
    GG-T547: publishes the Android development APK to <Release folder>\Convergence.Game\ (beside the Windows player,
    MAT-T550; the Release folder comes from mindattic-agent-standard\shared\paths.ps1) for local device emulation with
    the Android Emulator Suite (D:\Projects\MindAttic\Android.Emulator.Suite, deployed to
    <Release folder>\Android.Emulator.Suite).

.DESCRIPTION
    -Build first runs tools\build.ps1 -Platform Android -Dev (IL2CPP, ARM64, development, debug-signed:
    docs/RELEASE_BUILD.md), which needs the Unity Editor closed and no other Unity batchmode on this project.
    Then copies Build\Android\FallOfSomnolith.apk (GG-T3079's name for the full game's) to the Release folder's Convergence.Game\ as Convergence.apk and, until
    the suite moves to it (GG-T2261), GridGame.apk, each with a .txt beside it (version, version code, commit, build time)
    that the suite shows.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\deploy-apk.ps1 -Build
    powershell -ExecutionPolicy Bypass -File tools\deploy-apk.ps1          # publish the APK already built
#>
param(
    [switch]$Build,
    [switch]$SkipProse,
    [string]$Out
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $repo '..\mindattic-agent-standard\shared\paths.ps1')
if (-not $Out) { $Out = Join-Path (Get-MindAtticRelease) 'Convergence.Game' }

if ($Build) {
    # One Unity at a time: a second batchmode on the same project fails on the project lock.
    $busy = Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.CommandLine -and $_.CommandLine -like "*$repo*" }
    if ($busy) { Write-Host "Unity is already running on $repo (pid $($busy.ProcessId -join ', ')). Wait for it to finish, then run this again." -ForegroundColor Red; exit 1 }
    & (Join-Path $PSScriptRoot 'build.ps1') -Platform Android -Dev -SkipProse:$SkipProse
    if ($LASTEXITCODE -ne 0) { Write-Host "Android build failed (exit $LASTEXITCODE): see Logs\build-Android.log" -ForegroundColor Red; exit $LASTEXITCODE }
}
# GG-T3079: FallOfSomnolith.apk; one built before that is Convergence.apk, and before GG-T2269 GridGame.apk.
$apk = @('FallOfSomnolith.apk', 'Convergence.apk', 'GridGame.apk') | ForEach-Object { Join-Path $repo "Build\Android\$_" } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $apk) { Write-Host "No APK in $repo\Build\Android. Run with -Build." -ForegroundColor Red; exit 1 }

New-Item -ItemType Directory -Force $Out | Out-Null
$version = (Get-Content (Join-Path $repo 'version.txt') -Raw).Trim()
$commit = (git -C $repo rev-parse --short HEAD).Trim()
$count = (git -C $repo rev-list --count HEAD).Trim()
$built = (Get-Item $apk).LastWriteTime.ToString('yyyy-MM-dd HH:mm')
foreach ($name in 'Convergence', 'GridGame') {
    Copy-Item -Force $apk (Join-Path $Out "$name.apk")
    Set-Content -Encoding UTF8 -Path (Join-Path $Out "$name.txt") -Value "Convergence $version, development APK (ARM64), commit $commit (#$count), built $built"
}
Write-Host "Published $apk -> $Out\Convergence.apk and GridGame.apk ($([math]::Round((Get-Item $apk).Length / 1MB)) MB)" -ForegroundColor Green
Write-Host "Play it on an emulated device: $(Join-Path (Get-MindAtticRelease) 'Android.Emulator.Suite\AndroidEmulatorSuite.exe')"
