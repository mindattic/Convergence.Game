#Requires -Version 5.1
<#
.SYNOPSIS
    Creates (or refreshes) the "Convergence" Desktop shortcut, pointing at run.bat, whose
    menu asks first: 1) Deploy & Run (pull, rebuild if changed, launch) or 2) Run the published build.

.DESCRIPTION
    tools\run.ps1 already recreates this same shortcut on every run; this script exists to
    (re)create it standalone (e.g. after moving the Desktop folder) without doing a full deploy.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\make-desktop-shortcut.ps1
#>
$ErrorActionPreference = 'Stop'

$repoDir = Split-Path $PSScriptRoot   # tools\ -> Convergence.Game\
$runBat = Join-Path $repoDir 'run.bat'
. (Join-Path $repoDir '..\mindattic-agent-standard\shared\paths.ps1')
$exe = Join-Path (Get-MindAtticRelease) 'Convergence.Game\Convergence.exe'
$lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Convergence.lnk'   # GG-T2269; an older GridGame.lnk is left alone

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($lnk)
$shortcut.TargetPath = $runBat
$shortcut.WorkingDirectory = $repoDir
if (Test-Path $exe) { $shortcut.IconLocation = "$exe,0" }
$shortcut.Description = 'Convergence: 1) Deploy & Run (pull, rebuild, launch) or 2) Run the published build'
$shortcut.Save()

Write-Host "Shortcut created: $lnk -> $runBat" -ForegroundColor Green
