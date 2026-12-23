# Windows release pipeline (GG-T3761), the Windows counterpart of tools/release.ps1: release_lint, the release build, then
# a zip of the player, its SHA-256 and a release.json.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/release_windows.ps1 -Product Prologue|FallOfSomnolith [-DryRun | -AllowUnsigned]
# Reads the build in Build/WindowsRelease/<Product>/ and writes, beside that folder:
#   <Product>-<version>-<build>-windows.zip          one top folder (products.json ProductName) with the player in it
#   <Product>-<version>-<build>-windows.zip.sha256   "<hash>  <file name>"
#   <Product>.release.json                           product, version, buildNumber, engineVersion, commit, file, sha256 ...
# It uploads, tags and pushes nothing. The exe is not code-signed, and the script says so.
#
# A package is always one commit: the script refuses uncommitted changes to tracked files and untracked files under
# Assets, Packages or ProjectSettings, and checks again (with HEAD) after the build. For the same reason it builds the
# committed story text and never pulls from Prose; run tools/prose-sync.ps1 and commit first if the text should be newer.
# The owner's asset sign-off (tools/signoff.py) is enforced by tools/build.ps1, as for Android.
#
# -DryRun reports the lint, the sign-off and the tree, and builds and writes nothing.
# -AllowUnsigned only proves that the release player compiles: it builds to Build/WindowsUnsigned/<Product>/ (marked
# NOT_FOR_PUBLISHING.txt), reports the lint and the tree without enforcing them, and never makes a zip, hash or release.json.
# Windows PowerShell 5.1 compatible (pwsh is not required).
param(
    [ValidateSet("FallOfSomnolith", "Prologue")]
    [string]$Product = "FallOfSomnolith",
    [switch]$DryRun,
    [switch]$AllowUnsigned
)
$ErrorActionPreference = "Stop"
if (-not $DryRun -and -not $AllowUnsigned -and $env:GG_SKIP_PRIVATE_ASSETS -eq "1") { throw "GG_SKIP_PRIVATE_ASSETS=1 would ship the placeholder audio: unset it" }
if ($DryRun -and $AllowUnsigned) { throw "-DryRun builds nothing and -AllowUnsigned is a build: pass one of them" }
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$out = Join-Path $root "Build/WindowsRelease"
$enforce = -not ($DryRun -or $AllowUnsigned)

function Invoke-Git([string[]]$Arguments) {
    $o = & git @Arguments
    if ($LASTEXITCODE -ne 0) { throw "git $($Arguments -join ' ') failed (exit $LASTEXITCODE)" }
    $o
}

# What would make the build differ from HEAD. Untracked files elsewhere (logs, agent notes) can't reach the player.
function Get-TreeChanges {
    @(Invoke-Git @("status", "--porcelain", "--untracked-files=no")) +
    @(Invoke-Git @("status", "--porcelain", "--untracked-files=all", "--", "Assets", "Packages", "ProjectSettings") | Where-Object { $_ -like "[?][?]*" }) |
        Where-Object { $_ }
}

$version = (Get-Content (Join-Path $root "version.txt") -Raw).Trim()
if (-not $version) { throw "version.txt is empty" }

$productsFile = Join-Path $root "Assets/Convergence/Resources/Content/products.json"
$productKey = $Product.ToLowerInvariant()
$productRow = @((Get-Content $productsFile -Raw -Encoding UTF8 | ConvertFrom-Json).Products |
    Where-Object { $_.Id -and $_.Id.Replace("-", "").ToLowerInvariant() -eq $productKey }) | Select-Object -First 1
if (-not $productRow -or -not $productRow.ProductName) { throw "no $Product row with a ProductName in $productsFile" }

$engineVersion = (Get-Content (Join-Path $root "Assets/Convergence/engine-version.txt") -Raw).Trim()
if ($engineVersion -notmatch '^\d+\.\d+\.\d+$') { throw "Assets/Convergence/engine-version.txt must hold one X.Y.Z line, found '$engineVersion'" }

# The commit count, like the Android version code; a shallow clone would count wrong.
if ((Invoke-Git @("rev-parse", "--is-shallow-repository")) -eq "true") { throw "the checkout is shallow, so the build number (commit count) would be wrong: git fetch --unshallow" }
$commit = (Invoke-Git @("rev-parse", "HEAD")).Trim()
$build = [int](Invoke-Git @("rev-list", "--count", "HEAD"))
Write-Host "== $Product ($($productRow.Name)) $version, build $build, engine $engineVersion, commit $commit"

Write-Host "== working tree"
$changes = @(Get-TreeChanges)
if ($changes.Count) {
    $changes | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
    if ($changes.Count -gt 20) { Write-Host "  ... and $($changes.Count - 20) more" }
    if ($enforce) { throw "the working tree has $($changes.Count) uncommitted change(s): a release is built from one commit. Commit them, or release from a clean clone." }
    Write-Host "not clean: a real release would stop here" -ForegroundColor Yellow
}
else { Write-Host "clean" }

Write-Host "== release_lint"
& python tools/release_lint.py | Out-Host
if ($LASTEXITCODE -ne 0) {
    if ($enforce) { throw "tools/release_lint.py failed (exit $LASTEXITCODE)" }
    Write-Host "release_lint failed: a real release would stop here" -ForegroundColor Yellow
}

if ($DryRun) {
    Write-Host "== signoff (dry run: reported, not enforced)"
    & python tools/signoff.py check --product $Product | Out-Host
    Write-Host "dry run: would build and write $Product-$version-$build-windows.zip, its .sha256 and $Product.release.json (nothing built, uploaded or tagged)"
    exit 0
}

# Start from an empty folder: Unity leaves files of an earlier build in place, and they would be zipped too.
$dir = if ($AllowUnsigned) { Join-Path $root "Build/WindowsUnsigned/$Product" } else { Join-Path $out $Product }
if (Test-Path $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }

Write-Host "== build"
& "$PSScriptRoot/build.ps1" -Target Windows -Release -Product $Product -SkipProse -AllowUnsigned:$AllowUnsigned
if ($LASTEXITCODE -ne 0) { throw "Windows release build failed (exit $LASTEXITCODE)" }
$exe = Join-Path $dir "Convergence.exe"
if (-not (Test-Path $exe)) { throw "build finished but $exe is missing" }

if ($AllowUnsigned) {
    Write-Host ""
    Write-Host "*** COMPILE PROOF ONLY, NOT FOR PUBLISHING: $dir" -ForegroundColor Yellow
    Write-Host "*** Built with -AllowUnsigned. No zip, hash or release.json was made." -ForegroundColor Yellow
    exit 0
}

$log = Join-Path $root "Logs/build-Windows.log"
function Get-Stamp([string]$Pattern) {
    $m = Select-String -Path $log -Pattern $Pattern | Select-Object -Last 1
    if (-not $m) { throw "no '$Pattern' line in $log" }
    $m.Matches[0].Groups[1].Value
}
$stamped = Get-Stamp "\[Build\] Engine: version (\S+)"
if ($stamped -ne $engineVersion) { throw "the build stamped engine $stamped but engine-version.txt says $engineVersion" }
$built = Get-Stamp "\[Build\] product (\S+):"
if ($built -ne $productRow.Id) { throw "the build log says product $built, expected $($productRow.Id)" }

if ((Invoke-Git @("rev-parse", "HEAD")).Trim() -ne $commit) { throw "HEAD moved during the build, so it can't be tied to $commit. Nothing packaged: build again with nobody else committing here." }
$changes = @(Get-TreeChanges)
if ($changes.Count) {
    $changes | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
    throw "the working tree changed during the build, so it can't be tied to $commit. Nothing packaged."
}

Write-Host "== package"
# Unity's debug folders: *_BackUpThisFolder_ButDontShipItWithYourGame, *_BurstDebugInformation_DoNotShip.
$noShip = '^[^\\]*(DontShip|DoNotShip)[^\\]*(\\|$)'
$base = (Get-Item -LiteralPath $dir).FullName.TrimEnd('\') + '\'
$files = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Force | Where-Object { $_.FullName.Substring($base.Length) -notmatch $noShip })
Get-ChildItem -LiteralPath $dir -Directory | Where-Object { $_.Name -match $noShip } | ForEach-Object { Write-Host "left out: $($_.Name)" }
if ($files | Where-Object { $_.Name -eq "NOT_FOR_PUBLISHING.txt" }) { throw "$dir is marked NOT_FOR_PUBLISHING" }

$zipName = "$Product-$version-$build-windows.zip"
$zip = Join-Path $out $zipName
$partial = "$zip.partial"
Remove-Item -LiteralPath $partial -Force -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($partial, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($f in $files) {
        # Forward slashes by hand: Windows PowerShell's Compress-Archive writes backslashes, which some unzip tools mangle.
        $entry = "$($productRow.ProductName)/" + $f.FullName.Substring($base.Length).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
    }
}
finally { $archive.Dispose() }
Move-Item -LiteralPath $partial -Destination $zip -Force

$sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower()
[System.IO.File]::WriteAllText("$zip.sha256", "$sha  $zipName`n")   # LF: sha256sum -c rejects CRLF
$signed = (Get-AuthenticodeSignature -LiteralPath $exe).Status -eq "Valid"
$release = [ordered]@{
    product       = $Product
    name          = $productRow.Name
    platform      = "Windows"
    version       = $version
    buildNumber   = $build
    engineVersion = $engineVersion
    commit        = $commit
    builtAt       = (Get-Date).ToUniversalTime().ToString("o")
    file          = $zipName
    sizes         = [ordered]@{ zipBytes = (Get-Item -LiteralPath $zip).Length; installedBytes = [long]($files | Measure-Object Length -Sum).Sum; files = $files.Count }
    sha256        = $sha
    codeSigned    = $signed
}
[System.IO.File]::WriteAllText((Join-Path $out "$Product.release.json"), ($release | ConvertTo-Json -Depth 4) + "`n")   # UTF-8, no BOM

Write-Host ("{0}: {1:N1} MB, {2} files, sha256 {3}" -f $zip, ($release.sizes.zipBytes / 1MB), $files.Count, $sha) -ForegroundColor Green
if (-not $signed) { Write-Host "Convergence.exe is NOT code-signed: Windows SmartScreen will warn players the first time they run it." -ForegroundColor Yellow }
Write-Host "Nothing was uploaded, tagged or pushed."
exit 0
