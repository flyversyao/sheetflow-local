# SheetFlow Local uninstaller. Safe to run repeatedly.
$ErrorActionPreference = 'SilentlyContinue'
$target = Join-Path $env:LOCALAPPDATA 'Programs\SheetFlow.Local'

$regPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SheetFlowLocal'
if (Test-Path $regPath) { Remove-Item -Path $regPath -Recurse -Force }

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\SheetFlow Local.lnk'
Remove-Item -Path $startMenu -Force

$desktop = [Environment]::GetFolderPath('Desktop')
Remove-Item -Path (Join-Path $desktop 'SheetFlow Local.lnk') -Force

Set-Location $env:TEMP
if (Test-Path $target) { Remove-Item -Path $target -Recurse -Force }
Write-Host 'SheetFlow Local removed (settings and license files under %APPDATA%\SheetFlow are kept).'
