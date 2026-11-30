<#
.SYNOPSIS
  GG-T2259/GG-T2260: the last Convergence move. Renames the local GridGame.Unity and GridGame.Studio folders to
  Convergence.Unity and Convergence.Studio, leaves a junction at each old path so every other repo, script and
  shortcut that still names the old path keeps working, re-keys the tickets database, and copies Claude's per-project
  memory folders to the new path key.

.DESCRIPTION
  Run it with EVERY CLI, Unity editor, game player and IDE closed (Windows can't rename a folder another process has
  open as its working directory). Preview by default; pass -Apply to do it. Safe to re-run: each step skips itself
  when already done. Nothing is deleted.

  From a plain PowerShell window opened anywhere outside the two folders:
    powershell -NoProfile -ExecutionPolicy Bypass -File D:\Projects\MindAttic\GridGame.Unity\tools\rename-local-folders.ps1 -Apply
  (after the move the same file is at D:\Projects\MindAttic\Convergence.Unity\tools\.)
#>
param(
    [string]$Root = 'D:\Projects\MindAttic',
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
$moves = @(
    @{ Old = 'GridGame.Unity';  New = 'Convergence.Unity' },
    @{ Old = 'GridGame.Studio'; New = 'Convergence.Studio' }
)

function Step($msg) { Write-Host ("{0} {1}" -f ($(if ($Apply) { '[do]  ' } else { '[plan]' })), $msg) }

if ((Get-Location).Path -like "$Root\GridGame.*") { throw "Run this from outside the GridGame folders (cd $env:USERPROFILE first)." }
$busy = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match '^(Unity|Convergence|GridGame|devenv|rider64)$' }
if ($busy) { throw ("Close these first: " + (($busy | ForEach-Object { "$($_.ProcessName)($($_.Id))" }) -join ', ')) }

foreach ($m in $moves) {
    $old = Join-Path $Root $m.Old; $new = Join-Path $Root $m.New
    $oldItem = Get-Item $old -ErrorAction SilentlyContinue
    $isJunction = $oldItem -and ($oldItem.Attributes -band [IO.FileAttributes]::ReparsePoint)

    if ((Test-Path $new) -and $isJunction) { Step "$($m.Old): already moved and linked"; }
    else {
        if (Test-Path $new) { throw "$new already exists and $old is a real folder; sort it out by hand." }
        if (-not $oldItem) { throw "$old not found." }
        Step "rename $old -> $new"
        if ($Apply) { Rename-Item -LiteralPath $old -NewName $m.New }
        Step "junction $old -> $new (old paths keep working)"
        if ($Apply) { New-Item -ItemType Junction -Path $old -Target $new | Out-Null }
    }

    Step "tickets repos rename $($m.Old) $($m.New)"
    if ($Apply) {
        $already = (tickets repos renames --repo $m.New 2>$null | Out-String) -match [regex]::Escape($m.Old)
        if ($already) { Write-Host "       tickets already re-keyed" } else { tickets repos rename $m.Old $m.New }
    }
}

# Claude's per-project memory is keyed by the folder path ("D--Projects-MindAttic-GridGame-Unity"). Copy, never move,
# so a session still running from the junction path keeps its memory too.
$oldKey = ($Root -replace '[:\\.]', '-') + '-GridGame-Unity'
$newKey = ($Root -replace '[:\\.]', '-') + '-Convergence-Unity'
$homes = @("$env:USERPROFILE\.claude") + (Get-ChildItem "$env:USERPROFILE\.claude-accounts" -Directory -ErrorAction SilentlyContinue | ForEach-Object FullName)
foreach ($h in $homes) {
    $src = Join-Path $h "projects\$oldKey\memory"
    if (-not (Test-Path $src)) { continue }
    $dst = Join-Path $h "projects\$newKey\memory"
    Step "copy Claude memory $src -> $dst (existing files kept)"
    if ($Apply) { robocopy $src $dst /E /XC /XN /XO /NFL /NDL /NJH /NJS | Out-Null }
}

Write-Host ''
Write-Host 'After this: open new CLIs in D:\Projects\MindAttic\Convergence.Unity. The other repos that name the old path'
Write-Host '(GG-T2261/GG-T2262/GG-T2263) still work through the junction and can be repointed at leisure.'
if (-not $Apply) { Write-Host 'Preview only. Re-run with -Apply.' }
