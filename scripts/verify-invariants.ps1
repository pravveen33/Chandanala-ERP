$ErrorActionPreference = "Stop"
$repoRoot = if ($PSScriptRoot) { (Resolve-Path (Join-Path $PSScriptRoot "..")).Path } else { (Get-Location).Path }
Set-Location $repoRoot
Write-Host "=== ENG-INVARIANTS-001: READ-ONLY STRUCTURAL VERIFICATION ===" -ForegroundColor Cyan
# 1. Zero pending EF Core model changes across all 6 DbContexts
$contexts = @(
    @{ Name = "AppDbContext";      Proj = "src/Chandanala.ERP.Web" },
    @{ Name = "CoreDbContext";     Proj = "src/Chandanala.ERP.Infrastructure" },
    @{ Name = "CatalogDbContext";  Proj = "src/Chandanala.ERP.Infrastructure" },
    @{ Name = "FinanceDbContext";  Proj = "src/Chandanala.ERP.Infrastructure" },
    @{ Name = "DocIntelDbContext"; Proj = "src/Chandanala.ERP.Infrastructure" },
    @{ Name = "AiFabricDbContext"; Proj = "src/Chandanala.ERP.Infrastructure" }
)
foreach ($ctx in $contexts) {
    $out = dotnet ef migrations has-pending-model-changes --no-build --context $ctx.Name --project $ctx.Proj --startup-project src/Chandanala.ERP.Web 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "FAIL [ModelDrift]: $($ctx.Name) reported pending model changes: $out"
    }
    Write-Host "[PASS] ModelDrift: $($ctx.Name)" -ForegroundColor Green
}
# 2. ICatalogDbContext <-> CatalogDbContext DbSet parity
$catalogSets = (Select-String -Path "src/Chandanala.ERP.Infrastructure/Persistence/CatalogDbContext.cs" -Pattern "DbSet<(\w+)>" -AllMatches).Matches | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$ifaceSets   = (Select-String -Path "src/Chandanala.ERP.Application/Abstractions/Persistence/ICatalogDbContext.cs" -Pattern "DbSet<(\w+)>" -AllMatches).Matches | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$diff = Compare-Object -ReferenceObject $catalogSets -DifferenceObject $ifaceSets
if ($diff) {
    $details = ($diff | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" }) -join "; "
    throw "FAIL [CatalogInterfaceParity]: Mismatch between CatalogDbContext and ICatalogDbContext ($details)"
}
Write-Host "[PASS] CatalogInterfaceParity: $($catalogSets.Count) DbSets aligned" -ForegroundColor Green
# 3. Zero stray .bak / .tmp / .orig artifacts under src/
$stray = Get-ChildItem -Path "src" -Recurse -File -Include "*.bak","*.tmp","*.orig"
if ($stray) {
    throw "FAIL [StrayArtifacts]: Found backup/temp files: $($stray.FullName -join ', ')"
}
Write-Host "[PASS] StrayArtifacts: None found in src/" -ForegroundColor Green
# 4. Zero UTF-8 BOM on .ps1, .yml, .yaml files under scripts/ and .github/
$bomFiles = @()
foreach ($dir in @("scripts", ".github")) {
    if (-not (Test-Path $dir)) { continue }
    $files = Get-ChildItem -Path $dir -Recurse -File -Include "*.ps1","*.yml","*.yaml"
    foreach ($f in $files) {
        $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
        if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
            $bomFiles += $f.FullName
        }
    }
}
if ($bomFiles.Count -gt 0) {
    throw "FAIL [NoUtf8Bom]: UTF-8 BOM detected in: $($bomFiles -join ', ')"
}
Write-Host "[PASS] NoUtf8Bom: Clean UTF-8 without BOM on scripts/workflows" -ForegroundColor Green
Write-Host "=== ALL ENG-INVARIANTS-001 CHECKS PASSED ===" -ForegroundColor Cyan