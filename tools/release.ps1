# Android release pipeline (GG-T1513): release_lint, the release AAB build, the bundletool size gate, check_aab.py
# (64-bit, 16 KB, permissions, package id), the target-SDK log check and release notes; then
# Build/AndroidRelease/<Product>.release.json (product, package, version, buildNumber, sizes, sha256, notes: what
# tools/play_upload.py reads) and a v<version>+<build>-<Product> git tag (local; pushing it is the owner's step).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/release.ps1 -Product Prologue|FallOfSomnolith [-DryRun] [-SkipProse] [-MaxMB 190]
# GG-T3081: -Product (tools/build.ps1 -Product, default FallOfSomnolith) picks the bundle <Product>.aab, its Play package
# (AndroidPackage in products.json, which check_aab.py holds the manifest to), its size gate ($maxMbByProduct, -MaxMB
# overrides), its release notes (docs/release/<Product>/, since its last v*-<Product> tag), release.json and tag.
# -DryRun skips the build and the tag; the lint, release notes (printed, not written) and, when the product's bundle is
# already in Build/AndroidRelease, the size gate and check_aab run against it, and release.json is not written. It never
# uploads or pushes anything (neither does a real run: upload with tools/play_upload.py --product <Product>).
# GG-T3107: the engine version (Assets/Convergence/engine-version.txt, docs/ENGINE.md section 3) is printed first; a
# real run takes the one the build stamped ('[Build] Engine: version X.Y.Z' in the build log) into release.json as
# engineVersion and tags engine-v<X.Y.Z> (local) the first time a release ships on it; -DryRun only says whether it would.
# GG-T3718: a real run stops in tools/build.ps1 while a shipped asset lacks the owner's sign-off (tools/signoff.py,
# docs/signoff/README.md); there is no way past it here, because this pipeline makes the publishable bundle. -DryRun
# only reports what is unsigned.
# GG-T3726: release_lint fails on any finding outside tools/release_lint_baseline.json. A real run stops there; -DryRun
# reports it and goes on.
# Windows PowerShell 5.1 compatible (pwsh is not required).
param(
    [ValidateSet("FallOfSomnolith", "Prologue")]
    [string]$Product = "FallOfSomnolith",
    [switch]$DryRun,
    [switch]$SkipProse,
    [int]$MaxMB = 0
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$out = Join-Path $root "Build/AndroidRelease"
$aab = Join-Path $out "$Product.aab"   # GG-T3079: build.ps1 names the bundle after the product
$requiredSdk = 36
# Base-module size gate per product, in MB of Play's 200 MB cap. Both ship the same data today (the Prologue gates
# content, not files), so both get 190; lower one here when a product's bundle is trimmed.
$maxMbByProduct = @{ FallOfSomnolith = 190; Prologue = 190 }
if ($MaxMB -le 0) { $MaxMB = $maxMbByProduct[$Product] }

function Invoke-Native([string]$Exe, [string[]]$Arguments) {
    $o = & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) {
        # Show what the tool said (check_aab's FAIL lines) before stopping; the captured output would be lost otherwise.
        $code = $LASTEXITCODE
        $o | Out-Host
        throw "$Exe $($Arguments -join ' ') failed (exit $code)"
    }
    $o
}

function Find-AndroidTools {
    $dirs = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\AndroidPlayer" -Directory -ErrorAction SilentlyContinue | Sort-Object FullName -Descending
    foreach ($d in $dirs) {
        $jar = Get-ChildItem (Join-Path $d.FullName "Tools") -Filter "bundletool-all-*.jar" -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -Last 1
        $java = Join-Path $d.FullName "OpenJDK/bin/java.exe"
        if ($jar -and (Test-Path $java)) { return @{ Java = $java; Jar = $jar.FullName } }
    }
    throw "bundletool jar and Unity's JDK not found under C:\Program Files\Unity\Hub\Editor"
}

$version = (Get-Content (Join-Path $root "version.txt") -Raw).Trim()
if (-not $version) { throw "version.txt is empty" }

$productsFile = Join-Path $root "Assets/Convergence/Resources/Content/products.json"
$productKey = $Product.ToLowerInvariant()
$productRow = @((Get-Content $productsFile -Raw | ConvertFrom-Json).Products |
    Where-Object { $_.Id -and $_.Id.Replace("-", "").ToLowerInvariant() -eq $productKey }) | Select-Object -First 1
if (-not $productRow -or -not $productRow.AndroidPackage) { throw "no $Product row with an AndroidPackage in $productsFile" }
$package = $productRow.AndroidPackage
Write-Host ("== product {0}: {1} ({2}), bundle {3}" -f $Product, $productRow.Name, $package, (Split-Path -Leaf $aab))

# GG-T3107: the engine version this release ships on.
$engineFile = Join-Path $root "Assets/Convergence/engine-version.txt"
$engineVersion = if (Test-Path $engineFile) { (Get-Content $engineFile -Raw).Trim() } else { "" }
if ($engineVersion -notmatch '^\d+\.\d+\.\d+$') { throw "Assets/Convergence/engine-version.txt must hold one X.Y.Z line, found '$engineVersion'" }
Write-Host "== engine version $engineVersion (Assets/Convergence/engine-version.txt)"

Write-Host "== release_lint"
if ($DryRun) { & python tools/release_lint.py | Out-Host }
else { Invoke-Native python @("tools/release_lint.py") | Write-Host }

if ($DryRun) {
    Write-Host "== signoff (dry run: reported, not enforced)"
    & python tools/signoff.py check --product $Product | Out-Host
    $build = [int](git rev-list --count HEAD)
    Write-Host "== release notes (dry run, nothing written)"
    Invoke-Native python @("tools/release_notes.py", "--product", $Product, "--print") | Write-Host
}
else {
    Write-Host "== build"
    & "$PSScriptRoot/build.ps1" -Target Android -Product $Product -SkipProse:$SkipProse
    if ($LASTEXITCODE -ne 0) { throw "Android release build failed (exit $LASTEXITCODE)" }

    $log = Join-Path $root "Logs/build-Android.log"
    $sdk = Select-String -Path $log -Pattern "\[Build\] Android: min SDK \d+, target SDK (\d+)" | Select-Object -Last 1
    if (-not $sdk) { throw "no '[Build] Android: min SDK ..., target SDK ...' line in $log" }
    $target = [int]$sdk.Matches[0].Groups[1].Value
    if ($target -lt $requiredSdk) { throw "target SDK $target is below Play's required $requiredSdk" }
    Write-Host "target SDK $target (required $requiredSdk)"

    $ver = Select-String -Path $log -Pattern "\[Build\] Android: version (\S+) \((\d+)\)" | Select-Object -Last 1
    if (-not $ver) { throw "no '[Build] Android: version ... (code)' line in $log" }
    $version = $ver.Matches[0].Groups[1].Value
    $build = [int]$ver.Matches[0].Groups[2].Value

    $eng = Select-String -Path $log -Pattern "\[Build\] Engine: version (\S+)" | Select-Object -Last 1
    if (-not $eng) { throw "no '[Build] Engine: version ...' line in $log (GG-T3107)" }
    $stamped = $eng.Matches[0].Groups[1].Value
    if ($stamped -ne $engineVersion) { throw "the build stamped engine $stamped but engine-version.txt says $engineVersion" }
    Write-Host "engine $stamped stamped into the build"

    Write-Host "== release notes"
    Invoke-Native python @("tools/release_notes.py", "--product", $Product) | Write-Host
}

$sizes = $null
$sha = $null
if (Test-Path $aab) {
    $tools = Find-AndroidTools
    Write-Host "== size gate ($Product base module limit $MaxMB MB of Play's 200 MB)"
    $apks = Join-Path $out "$Product.size-check.apks"
    Remove-Item $apks -ErrorAction SilentlyContinue
    Invoke-Native $tools.Java @("-jar", $tools.Jar, "build-apks", "--bundle=$aab", "--output=$apks", "--overwrite") | Out-Null
    # GG-T2434: the game's data is Unity's install-time asset pack (split application binary), so Play's 200 MB cap
    # applies to the base module alone; the total (base + pack, what a player downloads) is reported, not gated.
    function Get-DownloadSize([string[]]$extra) {
        $out = Invoke-Native $tools.Java (@("-jar", $tools.Jar, "get-size", "total", "--apks=$apks") + $extra)
        $nums = @($out | Select-String -Pattern "^\d+,\d+$" | Select-Object -Last 1)
        if (-not $nums) { throw "could not read bundletool get-size output: $out" }
        return ($nums[0].Line -split ",") | ForEach-Object { [long]$_ }
    }
    $minB, $maxB = Get-DownloadSize @()
    $baseMin, $baseMax = Get-DownloadSize @("--modules=base")
    Remove-Item $apks -ErrorAction SilentlyContinue
    $sizes = [ordered]@{ aabBytes = (Get-Item $aab).Length; downloadMinBytes = $minB; downloadMaxBytes = $maxB; baseMaxBytes = $baseMax }
    Write-Host ("aab {0:N1} MB, base module {1:N1} MB, total download {2:N1} to {3:N1} MB" -f ($sizes.aabBytes / 1MB), ($baseMax / 1MB), ($minB / 1MB), ($maxB / 1MB))
    if ($baseMax -gt $MaxMB * 1MB) { throw ("base module {0:N1} MB is over the {1} MB gate" -f ($baseMax / 1MB), $MaxMB) }

    Write-Host "== check_aab"
    Invoke-Native python @("tools/check_aab.py", $aab, "--product", $Product) | Write-Host
    $sha = (Get-FileHash $aab -Algorithm SHA256).Hash.ToLower()
}
elseif ($DryRun) {
    Write-Host "dry run: no bundle at $aab, size gate and check_aab skipped"
}
else { throw "build finished but $aab is missing" }

$tag = "v$version+$build-$Product"
$releaseJson = Join-Path $out "$Product.release.json"
# GG-T3107: the engine tag is made once, by the first release that ships on that engine version.
$engineTag = "engine-v$engineVersion"
$engineTagExists = [bool](git tag --list $engineTag)
if ($DryRun) {
    $engineNote = if ($engineTagExists) { "$engineTag already exists, left alone" } else { "would tag $engineTag" }
    Write-Host "dry run: engine $engineVersion, $engineNote"
    Write-Host "dry run: would write $(Split-Path -Leaf $releaseJson) and tag $tag (nothing uploaded or pushed)"
    exit 0
}

$notesFile = Join-Path $root "docs/release/$Product/whatsnew-play.txt"
$notes = if (Test-Path $notesFile) { (Get-Content $notesFile -Raw).Trim() } else { "" }
$release = [ordered]@{
    product     = $Product
    package     = $package
    version     = $version
    buildNumber = $build
    engineVersion = $engineVersion
    commit      = (git rev-parse HEAD).Trim()
    builtAt     = (Get-Date).ToUniversalTime().ToString("o")
    sizes       = $sizes
    sha256      = $sha
    notes       = $notes
}
$release | ConvertTo-Json -Depth 4 | Set-Content $releaseJson -Encoding utf8
git tag $tag
if ($LASTEXITCODE -ne 0) { throw "git tag $tag failed" }
$pushTags = $tag
if (-not $engineTagExists) {
    git tag $engineTag
    if ($LASTEXITCODE -ne 0) { throw "git tag $engineTag failed" }
    $pushTags = "$tag $engineTag"
    Write-Host "engine $engineVersion first shipped here: tagged $engineTag"
}
Write-Host "$(Split-Path -Leaf $releaseJson) written, tagged $tag (push with: git push origin $pushTags; upload with: python tools/play_upload.py --product $Product --validate)"
