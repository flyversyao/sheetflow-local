# SheetPrompt Local uninstaller. Safe to run repeatedly.
$ErrorActionPreference = 'SilentlyContinue'
$target = Join-Path $env:LOCALAPPDATA 'Programs\SheetPrompt.Local'

$regPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SheetPromptLocal'
if (Test-Path $regPath) { Remove-Item -Path $regPath -Recurse -Force }

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\SheetPrompt Local.lnk'
Remove-Item -Path $startMenu -Force

$desktop = [Environment]::GetFolderPath('Desktop')
Remove-Item -Path (Join-Path $desktop 'SheetPrompt Local.lnk') -Force

Set-Location $env:TEMP
if (Test-Path $target) { Remove-Item -Path $target -Recurse -Force }
Write-Host 'SheetPrompt Local removed (license files under %APPDATA%\SheetFlow are kept).'
