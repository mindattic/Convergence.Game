#Requires -Version 5.1
<#
.SYNOPSIS
    Shuts down any running Convergence player, clears the release build output, rebuilds the Windows
    owner player (release settings plus the Developer Scene; never published) from scratch, and puts a standalone copy in <Release folder>\Convergence.Game\ — same
    process UnityEve/Automata/KdpPublish/IdiotProof use to always have a fresh, independent deployed
    copy instead of a possibly-stale one.

.DESCRIPTION
    1. Stops any running Convergence.exe (or pre-rename GridGame.exe) process launched from *this* repo's Build\ output or
       from the deployed copy at <Release folder>\Convergence.Game\ — never another git worktree's dev player
       (GG-T21: Get-Process only sees the process name, so an unscoped Stop-Process -Force here
       would silently kill a sibling worktree's unrelated long-running session, indistinguishable
       to that session from an unexplained crash).
    2. Removes Build\WindowsOwner — the build OUTPUT only, never Library\ (Unity's asset
       import / script-compile cache, which survives exactly as it does for a normal
       Editor rebuild) — so the player build below is never a stale incremental copy.
    3. Runs tools\unity.ps1 -Method Convergence.EditorTools.ConvergenceBuild.BuildWindowsOwner in Unity
       batch mode (requires the Editor closed) -> Build\WindowsOwner\Convergence.exe.
    4. Copies Build\WindowsOwner\* -> <Release folder>\Convergence.Game\ (the one deployed copy, MAT-T550; the
       Release folder comes from mindattic-agent-standard\shared\paths.ps1). tools\deploy-apk.ps1's APK drop beside it
       is kept.

    Steps 1-4 are skipped when the deployed commit is up to date, unless -Force. The repo-root
    run.bat (the Desktop shortcut's target) opens a menu first (MAT-T67): 1) Deploy & Run calls
    this script with -Force -Launch; 2) Run starts the published exe without calling it. This
    script never prompts, so agents run it unattended.

.PARAMETER Launch
    After publishing, immediately run the deployed Convergence.exe.

.PARAMETER Force
    Rebuild and republish even when the deployed commit is up to date. It skips only that check.

.PARAMETER Headless
    Launch the deployed player with no window, in the shared headless mode (GG-T323, Unity.Shared MAU-T18). It runs
    through Unity.Shared\tools\Start-Headless.ps1 (--headless -batchmode -nographics -logFile ...) and waits for its
    MINDATTIC_HEADLESS_READY line. The game skips its menus into a fresh session at the Hub. Implies -Launch.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\run.ps1
    powershell -ExecutionPolicy Bypass -File tools\run.ps1 -Launch
    powershell -ExecutionPolicy Bypass -File tools\run.ps1 -Force -Launch
    powershell -ExecutionPolicy Bypass -File tools\run.ps1 -Headless
#>
param(
    [switch]$Launch,
    [switch]$Force,
    [switch]$Headless
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoDir  = Split-Path $PSScriptRoot   # tools\ -> Convergence.Game\
. (Join-Path $repoDir '..\mindattic-agent-standard\shared\paths.ps1')
$out      = Join-Path (Get-MindAtticRelease) 'Convergence.Game'
$apkDrop  = 'Convergence.apk', 'Convergence.txt', 'GridGame.apk', 'GridGame.txt'   # tools\deploy-apk.ps1's, kept
$exeName  = 'Convergence.exe'
$buildDir = Join-Path $repoDir 'Build\WindowsOwner'
$runBat = Join-Path $repoDir 'run.bat'
$marker    = Join-Path $out '.deploy-commit'
$startHeadless = Join-Path $repoDir '..\Unity.Shared\tools\Start-Headless.ps1'

function Start-Deployed([string]$exePath) {
    if ($Headless) {
        if (-not (Test-Path $startHeadless)) { Write-Host "Unity.Shared's Start-Headless.ps1 not found at $startHeadless." -ForegroundColor Red; exit 1 }
        & $startHeadless -Exe $exePath -Wait -StopOnTimeout
        exit $LASTEXITCODE
    }
    Start-Process -FilePath $exePath -WorkingDirectory (Split-Path -Parent $exePath)
}

# ── Pull latest, skip the rebuild entirely if nothing changed ──────────────
# Untracked files (e.g. .prose/ session state) don't block a pull; changes to tracked files (staged
# or not) skip it, as does a pull that fails: the desktop shortcut runs this, and the ticket tools
# keep docs/USER_STORIES.md modified, so throwing here left the game unopenable (GG-T162). It then
# deploys the commit already checked out.
$dirty = git -C $repoDir status --porcelain | Where-Object { $_ -notmatch '^\?\? ' }
if ($dirty) {
    Write-Host "  $repoDir has uncommitted changes - not pulling; deploying the current commit." -ForegroundColor DarkYellow
} else {
    git -C $repoDir pull --ff-only
    if ($LASTEXITCODE -ne 0) { Write-Host "  git pull --ff-only failed in $repoDir - deploying the current commit." -ForegroundColor DarkYellow }
}
$head = (git -C $repoDir rev-parse HEAD).Trim()
# Up to date when nothing the player is built from (Assets, Packages, ProjectSettings) differs between
# the deployed commit and HEAD: a docs- or tickets-only commit doesn't rebuild the game (GG-T162).
$upToDate = $false
if (-not $Force -and (Test-Path (Join-Path $out $exeName)) -and (Test-Path $marker)) {
    $deployed = (Get-Content -LiteralPath $marker -Raw).Trim()
    git -C $repoDir diff --quiet $deployed $head -- Assets Packages ProjectSettings 2>$null
    $upToDate = $LASTEXITCODE -eq 0
    if ($upToDate -and $deployed -ne $head) { Set-Content -LiteralPath $marker -Value $head -NoNewline }
}
if ($upToDate) {
    Write-Host "  Already deployed at $head (no player source changed) - skipping rebuild." -ForegroundColor Green
    if ($Launch -or $Headless) { Start-Deployed (Join-Path $out $exeName) }
    exit 0
}

# ── Stop running instance ──────────────────────────────────────────────────
Write-Host ''
Write-Host '  Stopping running instance...' -ForegroundColor Yellow
$repoDirPrefix = $repoDir.TrimEnd('\') + '\'
$outPrefix     = $out.TrimEnd('\') + '\'
$procs = Get-Process 'Convergence', 'GridGame' -ErrorAction SilentlyContinue | Where-Object {
    # Trailing-separator prefix match, not a raw StartsWith: a bare prefix would also match a
    # sibling worktree whose name extends this one's (GG-T7 vs. GG-T70/GG-T71..79) — the exact
    # cross-worktree kill GG-T21 exists to prevent (GG-T153). $_.Path can also throw (access
    # denied) for a process owned by another user/elevation level; treat that as "not ours".
    try { $exePath = $_.Path } catch { $exePath = $null }
    $exePath -and ($exePath.StartsWith($repoDirPrefix, [System.StringComparison]::OrdinalIgnoreCase) `
                   -or $exePath.StartsWith($outPrefix, [System.StringComparison]::OrdinalIgnoreCase))
}
if ($procs) {
    $procs | Stop-Process -Force
    Write-Host "    Stopped ($(@($procs).Count) process(es))" -ForegroundColor DarkYellow
    Start-Sleep -Milliseconds 800
} else {
    Write-Host '    Nothing running.' -ForegroundColor DarkGray
}

# ── Clear build output ───────────────────────────────────────────────────────
# Build\WindowsOwner only — never Library\, which is Unity's import/compile cache, not
# build output, and must survive a redeploy exactly as it survives a normal rebuild.
Write-Host ''
Write-Host '  Clearing build output (Build\WindowsOwner)...' -ForegroundColor Cyan
if (Test-Path $buildDir) {
    Remove-Item -Recurse -Force $buildDir
}

# ── Build ────────────────────────────────────────────────────────────────────
Write-Host ''
Write-Host '  Building the owner copy, a Windows player (Unity batch mode)...' -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'unity.ps1') -Method Convergence.EditorTools.ConvergenceBuild.BuildWindowsOwner -Log deploy-build
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed (exit $LASTEXITCODE)." -ForegroundColor Red
    exit $LASTEXITCODE
}

$builtExe = Join-Path $buildDir $exeName
if (-not (Test-Path $builtExe)) {
    Write-Host "Build completed but $exeName not found at $builtExe." -ForegroundColor Red
    exit 1
}

# ── Publish ─────────────────────────────────────────────────────────────────
Write-Host ''
Write-Host "  Publishing $builtExe" -ForegroundColor Cyan
Write-Host "    -> $out\$exeName"

if (Test-Path $out) { Get-ChildItem -LiteralPath $out -Force | Where-Object { $apkDrop -notcontains $_.Name } | Remove-Item -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item -Recurse -Force (Join-Path $buildDir '*') $out

$exe = Join-Path $out $exeName
if (-not (Test-Path $exe)) {
    Write-Host "Publish completed but $exeName not found at $exe." -ForegroundColor Red
    exit 1
}

Set-Content -LiteralPath $marker -Value $head -NoNewline

# ── Desktop shortcut ─────────────────────────────────────────────────────────
# Points at run.bat (not the exe directly), which asks first: Deploy & Run, or Run (MAT-T67).
$shortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Convergence.lnk'
$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
$link.TargetPath       = $runBat
$link.WorkingDirectory = $repoDir
$link.IconLocation     = "$exe,0"
$link.Description      = 'Convergence: 1) Deploy & Run (pull, rebuild, launch) or 2) Run the published build'
$link.Save()
Write-Host "    Shortcut -> $shortcut" -ForegroundColor Gray

# ── Summary ────────────────────────────────────────────────────────────────
Write-Host ''
Write-Host '  Published successfully.' -ForegroundColor Green
Write-Host "    Exe : $exe ($([math]::Round(((Get-Item $exe).Length / 1MB), 1)) MB)" -ForegroundColor Gray
Write-Host ''

if ($Launch -or $Headless) {
    Write-Host '  Launching...' -ForegroundColor Cyan
    Start-Deployed $exe
}
