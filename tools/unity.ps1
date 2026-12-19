# Shared helper: resolves the Unity editor for this project and runs a batchmode method.
#   pwsh tools/unity.ps1 -Method Convergence.EditorTools.ConvergenceBuild.CompileCheck [-Log name]
param(
    [Parameter(Mandatory = $true)][string]$Method,
    [string]$Log = "unity",
    [switch]$NoGraphics,
    [string[]]$Extra = @()
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

. "$PSScriptRoot\sibling-links.ps1"   # GG-T159 repair, shared with run.ps1's PreBuild
Repair-SiblingPackageLinks $root

$ver = (Select-String -Path "$root/ProjectSettings/ProjectVersion.txt" -Pattern "m_EditorVersion: (.+)").Matches[0].Groups[1].Value.Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
if (-not (Test-Path $unity)) { throw "Unity $ver not installed at $unity" }
# Unity's Editor window title includes the project folder's leaf name (e.g. "Convergence.Game" in
# the main checkout, or the ticket folder name in a per-ticket worktree) -- match that instead of
# a hardcoded pre-Fleet-Rename name so this guard actually fires wherever the project lives.
$projectName = Split-Path -Leaf $root
if (Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*$projectName*" }) {
    throw "$projectName is open in the Unity Editor. Close it (File > Quit) and re-run."
}
New-Item -ItemType Directory -Force "$root/Logs" | Out-Null
$logFile = "$root/Logs/$Log.log"
$uargs = @("-batchmode", "-quit", "-projectPath", $root, "-executeMethod", $Method, "-logFile", $logFile)
if ($NoGraphics) { $uargs = @("-nographics") + $uargs }
$uargs += $Extra
# GG-T3574: wait on Unity itself, not Start-Process -Wait. In Windows PowerShell 5.1 -Wait waits for the whole process
# tree, and Unity leaves helpers running (shader compiler, bee_backend, licensing client) after it quits, so the script
# never returned after a successful build. Touching Handle before the wait keeps ExitCode readable (5.1 reports it
# empty for a process started without one), and a missing code counts as a failure, never a silent 0.
$p = Start-Process -FilePath $unity -ArgumentList $uargs -PassThru -NoNewWindow
$null = $p.Handle
$p.WaitForExit()
$code = $p.ExitCode
if ($null -eq $code) { $code = 1 }
$errors = Select-String -Path $logFile -Pattern "error CS\d+" | Select-Object -First 40
if ($errors) { $errors | ForEach-Object { Write-Host $_.Line -ForegroundColor Red } }
Select-String -Path $logFile -Pattern "\[Build\]" | ForEach-Object { Write-Host $_.Line }
Write-Host "Unity exit code: $code  (log: $logFile)"
exit $code
