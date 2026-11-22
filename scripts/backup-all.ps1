param(
    [string]$OutDir = (Join-Path $PSScriptRoot "..\backups"),
    [string]$OneDriveDir = $env:DFH_ONEDRIVE_BACKUP,
    [string]$ExternalDir = $env:DFH_SSD_BACKUP,
    [string]$Container = "dfh-postgres",
    [string]$User = "dfh",
    [string]$Database = "dynamic_forecast_hub"
)

$ErrorActionPreference = "Stop"

$dump = & (Join-Path $PSScriptRoot "backup-db.ps1") -OutDir $OutDir -Container $Container -User $User -Database $Database
Write-Host "Primary dump: $dump"

function Copy-Backup([string]$destRoot) {
    if ([string]::IsNullOrWhiteSpace($destRoot)) { return }
    if (-not (Test-Path $destRoot)) {
        Write-Warning "Skip missing destination: $destRoot"
        return
    }
    $dest = Join-Path $destRoot (Split-Path $dump -Leaf)
    Copy-Item -Path $dump -Destination $dest -Force
    Write-Host "Copied → $dest"
}

# Defaults: try common OneDrive path if env not set
if ([string]::IsNullOrWhiteSpace($OneDriveDir) -and $env:OneDrive) {
    $OneDriveDir = Join-Path $env:OneDrive "DynamicForecastHub-Backups"
}

Copy-Backup $OneDriveDir
Copy-Backup $ExternalDir

Write-Host @"

Tip: set permanent destinations:
  `$env:DFH_ONEDRIVE_BACKUP = 'C:\Users\...\OneDrive\DynamicForecastHub-Backups'
  `$env:DFH_SSD_BACKUP = 'E:\DFH-Backups'

Schedule daily via Task Scheduler → powershell.exe -File ...\scripts\backup-all.ps1
Raw Excel/CSV uploads are not stored; this dump restores all user datasets.
"@
