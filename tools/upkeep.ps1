# Convergence nightly upkeep (GG-T3103, part of the upkeep job GG-T3073): runs tools\upkeep.py time-boxed and logs
# everything to artifacts\upkeep\<yyyy-mm-dd>\. See docs\UPKEEP.md for what it checks and where findings go.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\upkeep.ps1 [-DryRun] [-NoTickets] [-Minutes 45]
#                                                                      [-Timeout 60] [-MaxTickets 25]
#
#   -DryRun      list the tickets that would be filed; file none and leave artifacts\upkeep\seen.json alone.
#   -NoTickets   write report.json and summary.md only; no filing step at all.
#   -Minutes     the whole run's time box (default 45). Past it upkeep.py is stopped, so a hung registry, feed or
#                gh call never blocks the next night; the log says so and the exit code is 124.
#   -Timeout     seconds per network call or command inside upkeep.py (default 60).
#   -MaxTickets  most tickets filed in one run (default 25); the rest stay unseen and file the next night.
#
# Reads only: it never builds, restores or runs a test (tests run only in tools\nightly.ps1 or an owner /test).
# Writes artifacts\upkeep\<date>\: upkeep.log (this wrapper's timeline), upkeep.py.log / upkeep.py.log.err
# (upkeep.py's own output), report.json and summary.md.
param(
    [switch]$DryRun,
    [switch]$NoTickets,
    [int]$Minutes = 45,
    [int]$Timeout = 60,
    [int]$MaxTickets = 25
)
$ErrorActionPreference = "Continue"
$repo = Split-Path -Parent $PSScriptRoot
$stamp = Get-Date -Format "yyyy-MM-dd"
$out = Join-Path $repo "artifacts\upkeep\$stamp"
New-Item -ItemType Directory -Force $out | Out-Null
$log = Join-Path $out "upkeep.log"
$env:PYTHONIOENCODING = "utf-8"

function Write-Log([string]$line) {
    $l = "[{0}] {1}" -f (Get-Date -Format "HH:mm:ss"), $line
    Add-Content -Path $log -Value $l -Encoding utf8
    Write-Output $l
}

$python = (Get-Command python -ErrorAction SilentlyContinue).Source
if (-not $python) { $python = (Get-Command py -ErrorAction SilentlyContinue).Source }
if (-not $python) {
    Write-Log "upkeep FAILED: no python on PATH"
    exit 2
}

$pyArgs = @("tools\upkeep.py", "--out", "`"$out`"", "--timeout", "$Timeout", "--max-tickets", "$MaxTickets")
if ($NoTickets) { $pyArgs += "--no-file" }
elseif ($DryRun) { $pyArgs += "--dry-run" }
$mode = if ($NoTickets) { "no tickets" } elseif ($DryRun) { "dry run" } else { "file tickets" }

Write-Log "upkeep start ($repo, $mode, time box ${Minutes}m, ${Timeout}s per call)"
$pyLog = Join-Path $out "upkeep.py.log"
$t0 = Get-Date
$p = Start-Process -FilePath $python -ArgumentList $pyArgs -WorkingDirectory $repo -NoNewWindow -PassThru `
    -RedirectStandardOutput $pyLog -RedirectStandardError "$pyLog.err"
$null = $p.Handle # without touching the handle before exit, ExitCode reads back blank
if (-not $p.WaitForExit($Minutes * 60 * 1000)) {
    # upkeep.py spawns dotnet/npm/gh children: take the whole tree down, not just python.
    & taskkill /PID $p.Id /T /F 2>&1 | Out-Null
    try { Stop-Process -Id $p.Id -Force -ErrorAction Stop } catch {}
    $code = 124
    Write-Log "upkeep.py TIMED OUT after ${Minutes}m and was stopped; report.json/summary.md may be missing"
} else { $code = $p.ExitCode }
$secs = [int]((Get-Date) - $t0).TotalSeconds

if (Test-Path $pyLog) { Get-Content $pyLog -Encoding utf8 | ForEach-Object { Write-Log "  $_" } }
if ((Test-Path "$pyLog.err") -and (Get-Item "$pyLog.err").Length -gt 0) {
    Get-Content "$pyLog.err" -Encoding utf8 | ForEach-Object { Write-Log "  err: $_" }
}
Write-Log "upkeep.py exit $code in ${secs}s"
foreach ($f in @("report.json", "summary.md")) {
    $path = Join-Path $out $f
    if (Test-Path $path) { Write-Log "$f -> $path" } else { Write-Log "$f MISSING" }
}
Write-Log "upkeep done"
exit $code
