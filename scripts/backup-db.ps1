param(
    [string]$OutDir = (Join-Path $PSScriptRoot "..\backups"),
    [string]$Container = "dfh-postgres",
    [string]$User = "dfh",
    [string]$Database = "dynamic_forecast_hub"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir | Out-Null
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$outFile = Join-Path $OutDir "dfh-$stamp.sql"

Write-Host "Dumping $Database from container $Container → $outFile"
docker exec $Container pg_dump -U $User -d $Database --clean --if-exists | Set-Content -Path $outFile -Encoding utf8

if (-not (Test-Path $outFile) -or (Get-Item $outFile).Length -lt 32) {
    throw "Backup failed or dump file is empty: $outFile"
}

Write-Host "OK: $outFile"
return $outFile
