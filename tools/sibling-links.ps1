# GG-T159: repair missing sibling-repo package links before Unity ever gets a chance to choke on
# them. Packages/manifest.json pulls com.mindattic.media.capture/telemetry via "file:../../<Repo>/..."
# paths, two levels above the project root. In the main checkout that lands on the real sibling
# repo (<WorkspaceRoot>\<Repo>). In a per-ticket worktree
# (<WorkspaceRoot>.worktrees\Convergence.Game\<Ticket>\...) the same climb instead lands on
# <WorkspaceRoot>.worktrees\Convergence.Game\<Repo>, which has no repo of its own unless something
# put one there -- Unity then refuses with "invalid dependencies ... cannot be found". Auto-create
# a directory junction at that spot, pointing at the real sibling repo, so a fresh worktree builds
# with no manual setup. Junctions (not symlinks) because creating a symlink needs
# admin/Developer-Mode privilege on Windows and junctions don't.
# Dot-sourced by tools/unity.ps1 and by run.ps1's PreBuild step (GG-T2346).
function Resolve-RealWorkspaceRoot([string]$Path) {
    $dir = Get-Item -LiteralPath $Path -ErrorAction SilentlyContinue
    while ($dir) {
        if ($dir.Name -like "*.worktrees") {
            $baseName = $dir.Name.Substring(0, $dir.Name.Length - ".worktrees".Length)
            return Join-Path $dir.Parent.FullName $baseName
        }
        $dir = $dir.Parent
    }
    return $null
}
function Repair-SiblingPackageLinks([string]$ProjectRoot) {
    $manifestPath = Join-Path $ProjectRoot "Packages\manifest.json"
    if (-not (Test-Path $manifestPath)) { return }
    $manifest = Get-Content -Raw $manifestPath | ConvertFrom-Json
    if (-not $manifest.dependencies) { return }
    $packagesDir = Join-Path $ProjectRoot "Packages"

    foreach ($prop in $manifest.dependencies.PSObject.Properties) {
        $value = [string]$prop.Value
        if (-not $value.StartsWith("file:")) { continue }
        $relPath = $value.Substring(5)
        $resolved = [IO.Path]::GetFullPath((Join-Path $packagesDir $relPath))
        if (Test-Path $resolved) { continue } # already resolves - nothing to do

        # Walk the relative path's leading ".." segments off Packages\ to find the first missing
        # directory: that's the sibling-repo folder itself (e.g. "...\Convergence.Game\MindAttic.
        # Capture"), not the package subfolder beneath it.
        $segments = $relPath -split '[\\/]'
        $upCount = 0
        while ($upCount -lt $segments.Count -and $segments[$upCount] -eq '..') { $upCount++ }
        if ($upCount -eq 0 -or $upCount -ge $segments.Count) { continue }
        $cursor = $packagesDir
        for ($i = 0; $i -lt $upCount; $i++) { $cursor = Split-Path -Parent $cursor }
        $siblingName = $segments[$upCount]
        $siblingLinkPath = Join-Path $cursor $siblingName
        if (Test-Path $siblingLinkPath) { continue } # exists; the gap is deeper - not ours to fix

        # Only auto-heal inside a "<root>.worktrees\..." tree; never touch the main checkout.
        $realWorkspaceRoot = Resolve-RealWorkspaceRoot $cursor
        if (-not $realWorkspaceRoot) { continue }
        $realSibling = Join-Path $realWorkspaceRoot $siblingName
        if (-not (Test-Path $realSibling)) {
            Write-Host "sibling-links: $($prop.Name) needs $siblingLinkPath but $realSibling does not exist either; leaving as-is." -ForegroundColor Yellow
            continue
        }

        New-Item -ItemType Junction -Path $siblingLinkPath -Target $realSibling | Out-Null
        Write-Host "sibling-links: linked $siblingLinkPath -> $realSibling (GG-T159)" -ForegroundColor Cyan
    }
}
