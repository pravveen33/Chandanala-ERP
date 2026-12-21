Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$staged = git diff --cached --name-only --diff-filter=ACMR
if (-not $staged) { exit 0 }
$stagedPaths = @($staged -split "`r?`n" | Where-Object { $_ -ne "" })
$boxDrawingRegex = '[\u2500-\u257F\u2580-\u259F]'
$badGlyphs = $stagedPaths | Where-Object { $_ -match $boxDrawingRegex }
if ($badGlyphs) {
    Write-Error ("Blocked commit: box-drawing characters in staged paths:`n  " + ($badGlyphs -join "`n  "))
    exit 1
}
$trackedRaw = git ls-files
$trackedPaths = @($trackedRaw -split "`r?`n" | Where-Object { $_ -ne "" })
$byLower = @{}
foreach ($p in ($trackedPaths + $stagedPaths)) {
    $key = $p.ToLowerInvariant()
    if (-not $byLower.ContainsKey($key)) {
        $byLower[$key] = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    }
    [void]$byLower[$key].Add($p)
}
$collisions = @()
foreach ($kv in $byLower.GetEnumerator()) {
    if ($kv.Value.Count -gt 1) {
        $collisions += (($kv.Value | Sort-Object) -join "  <->  ")
    }
}
if ($collisions.Count -gt 0) {
    Write-Error ("Blocked commit: case-collision paths detected:`n  " + ($collisions -join "`n  "))
    exit 1
}
exit 0