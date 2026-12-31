<#
.SYNOPSIS
    Safe, idempotent in-place enrichment wrapper for Raintech placeholder suppliers (RT-SUP-*).

.DESCRIPTION
    Reads a Raintech supplier master CSV export, validates headers, rejects duplicate SupplierIDs
    before touching PostgreSQL, flags malformed GSTINs (length != 15), normalizes SupplierCode
    as RT-SUP-{SupplierID}, and runs scripts/procurement/enrich-suppliers.sql.

    Defaults strictly to DRY-RUN (ROLLBACK). Pass -Apply explicitly to COMMIT updates.

    Expected CSV template for exporting from Raintech:
        SupplierID,SupplierName,GSTIN,DLNo,City
        26,"Sri Sai Pharma Distributors",36AABCS1234F1Z5,TS/WLR/2023-12345,Warangal

.PARAMETER CsvPath
    Path to the supplier master CSV export. Defaults to D:\Raintech-Recovery\MasterExports\Suppliers.csv.

.PARAMETER Apply
    Explicitly COMMIT in-place updates. Omitted = safe ROLLBACK dry-run.

.EXAMPLE
    # Dry-run preview (default, ROLLBACK)
    pwsh -NoProfile -File .\scripts\procurement\Invoke-SupplierEnrichment.ps1 -CsvPath "D:\Raintech-Recovery\MasterExports\Suppliers.csv"

.EXAMPLE
    # Apply changes in-place, then run a second time to verify UPDATE 0 idempotency
    pwsh -NoProfile -File .\scripts\procurement\Invoke-SupplierEnrichment.ps1 -CsvPath "D:\Raintech-Recovery\MasterExports\Suppliers.csv" -Apply
#>
[CmdletBinding()]
param(
    [string]$CsvPath = "D:\Raintech-Recovery\MasterExports\Suppliers.csv",
    [switch]$Apply,
    [string]$PsqlPath = "C:\Program Files\PostgreSQL\17\bin\psql.exe",
    [string]$WebProjectPath = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($WebProjectPath)) {
    $WebProjectPath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\..\src\Chandanala.ERP.Web\Chandanala.ERP.Web.csproj"))
}

$sqlScriptPath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "enrich-suppliers.sql"))
if (-not (Test-Path -LiteralPath $sqlScriptPath)) {
    throw "SQL script not found: $sqlScriptPath"
}

if (-not (Test-Path -LiteralPath $CsvPath)) {
    throw "Supplier CSV not found: $CsvPath"
}

if (-not (Test-Path -LiteralPath $PsqlPath)) {
    throw "psql executable not found: $PsqlPath"
}

# 1. Parse and validate CSV before touching PostgreSQL
$rows = @(Import-Csv -LiteralPath $CsvPath)
if ($rows.Count -eq 0) {
    throw "CSV contains no data rows: $CsvPath"
}

$requiredHeaders = @("SupplierID", "SupplierName", "GSTIN", "DLNo", "City")
$actualHeaders = @($rows[0].PSObject.Properties.Name | ForEach-Object { $_.Trim() })
$missingHeaders = @($requiredHeaders | Where-Object { $actualHeaders -notcontains $_ })
if ($missingHeaders.Count -gt 0) {
    throw "CSV is missing required header(s): $($missingHeaders -join ', '). Expected: $($requiredHeaders -join ', ')"
}

$seenIds = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$duplicates = New-Object 'System.Collections.Generic.List[string]'
$malformedGstins = New-Object 'System.Collections.Generic.List[string]'
$normalizedRows = New-Object 'System.Collections.Generic.List[object]'

foreach ($row in $rows) {
    $rawId = if ($null -ne $row.SupplierID) { "$($row.SupplierID)".Trim() } else { "" }
    if ([string]::IsNullOrWhiteSpace($rawId)) {
        throw "CSV contains a row with an empty SupplierID."
    }

    if (-not $seenIds.Add($rawId)) {
        $duplicates.Add($rawId)
        continue
    }

    $name = if ($null -ne $row.SupplierName) { "$($row.SupplierName)".Trim() } else { "" }
    $gstin = if ($null -ne $row.GSTIN) { "$($row.GSTIN)".Trim().ToUpperInvariant() } else { "" }
    $dlNo = if ($null -ne $row.DLNo) { "$($row.DLNo)".Trim() } else { "" }
    $city = if ($null -ne $row.City) { "$($row.City)".Trim() } else { "" }

    if ($gstin.Length -gt 0 -and $gstin.Length -ne 15) {
        $malformedGstins.Add("RT-SUP-$rawId ('$gstin', len=$($gstin.Length))")
    }

    $normalizedRows.Add([PSCustomObject]@{
        supplier_code       = "RT-SUP-$rawId"
        supplier_name       = $name
        gstin               = $gstin
        drug_license_number = $dlNo
        city                = $city
    })
}

if ($duplicates.Count -gt 0) {
    throw "Duplicate SupplierID(s) rejected before DB execution: $(($duplicates | Select-Object -Unique) -join ', ')"
}

Write-Host "CSV validated: $($normalizedRows.Count) unique supplier row(s)."
if ($malformedGstins.Count -gt 0) {
    Write-Warning "Malformed GSTIN(s) detected (will be flagged & skipped in SQL): $($malformedGstins -join '; ')"
}

# 2. Read ConnectionStrings:DefaultConnection strictly in memory from User Secrets
$secretsPlain = dotnet user-secrets list --project $WebProjectPath 2>$null
$kvLine = $secretsPlain | Where-Object { $_ -like 'ConnectionStrings:DefaultConnection =*' } | Select-Object -First 1
if (-not $kvLine) {
    throw "ConnectionStrings:DefaultConnection not found in User Secrets for $WebProjectPath"
}
$connStr = $kvLine.Substring($kvLine.IndexOf('=') + 1).Trim()
$connMap = @{}
foreach ($part in $connStr.Split(';', [System.StringSplitOptions]::RemoveEmptyEntries)) {
    $idx = $part.IndexOf('=')
    if ($idx -gt 0) {
        $connMap[$part.Substring(0, $idx).Trim().ToLowerInvariant()] = $part.Substring($idx + 1).Trim()
    }
}

$dbHost = if ($connMap.ContainsKey('host')) { $connMap['host'] } elseif ($connMap.ContainsKey('server')) { $connMap['server'] } else { 'localhost' }
$dbPort = if ($connMap.ContainsKey('port')) { $connMap['port'] } else { '5432' }
$dbName = if ($connMap.ContainsKey('database')) { $connMap['database'] } else { 'chandanala_erp' }
$dbUser = if ($connMap.ContainsKey('username')) { $connMap['username'] } elseif ($connMap.ContainsKey('user id')) { $connMap['user id'] } else { 'postgres' }
$dbPass = if ($connMap.ContainsKey('password')) { $connMap['password'] } else { '' }

$tempCsv = Join-Path $env:TEMP ("supplier-enrichment-" + [Guid]::NewGuid().ToString("N") + ".csv")
try {
    $normalizedRows | Export-Csv -LiteralPath $tempCsv -Encoding UTF8

    # Strip UTF-8 BOM from temp CSV so PostgreSQL \copy reads header 'supplier_code' cleanly
    $rawBytes = [System.IO.File]::ReadAllBytes($tempCsv)
    if ($rawBytes.Length -ge 3 -and $rawBytes[0] -eq 0xEF -and $rawBytes[1] -eq 0xBB -and $rawBytes[2] -eq 0xBF) {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllText($tempCsv, [System.Text.Encoding]::UTF8.GetString($rawBytes, 3, $rawBytes.Length - 3), $utf8NoBom)
    }

    if (-not [string]::IsNullOrEmpty($dbPass)) {
        $env:PGPASSWORD = $dbPass
    }

    Write-Host "=== PREFLIGHT READ-ONLY SNAPSHOT ==="
    $preflightSql = @"
BEGIN READ ONLY;
SELECT
    (SELECT COUNT(*) FROM procurement.suppliers) AS total_suppliers,
    (SELECT COUNT(*) FROM procurement.suppliers WHERE "SupplierName" LIKE 'Raintech Supplier %') AS placeholder_names,
    (SELECT COUNT(*) FROM procurement.purchases) AS total_purchases;
ROLLBACK;
"@
    $preflightSql | & $PsqlPath -w -h $dbHost -p $dbPort -U $dbUser -d $dbName -v ON_ERROR_STOP=1
    if ($LASTEXITCODE -ne 0) {
        throw "Preflight snapshot failed with exit code $LASTEXITCODE"
    }

    $applyFlag = if ($Apply) { 1 } else { 0 }
    $csvForPsql = $tempCsv.Replace('\', '/').Replace("'", "''")
    $sqlContent = [System.IO.File]::ReadAllText($sqlScriptPath).Replace("__CSV_FILE__", $csvForPsql)
    Write-Host "=== EXECUTING enrich-suppliers.sql (mode: $(if ($Apply) { 'APPLY / COMMIT' } else { 'DRY-RUN / ROLLBACK' })) ==="
    $sqlContent | & $PsqlPath -w -h $dbHost -p $dbPort -U $dbUser -d $dbName -v ON_ERROR_STOP=1 -v "apply=$applyFlag"
    if ($LASTEXITCODE -ne 0) {
        throw "enrich-suppliers.sql failed with exit code $LASTEXITCODE"
    }

    if ($Apply) {
        Write-Host ""
        Write-Host "Applied successfully. Run this exact command a second time to verify UPDATE 0 idempotency:"
        Write-Host "  pwsh -NoProfile -File `"$PSCommandPath`" -CsvPath `"$CsvPath`" -Apply"
    }
    else {
        Write-Host ""
        Write-Host "Dry-run rolled back cleanly. Pass -Apply to commit the previewed updates."
    }
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    $dbPass = $null
    $connStr = $null
    $connMap.Clear()
    if (Test-Path -LiteralPath $tempCsv) {
        Remove-Item -LiteralPath $tempCsv -Force -ErrorAction SilentlyContinue
    }
}
