# SheetPrompt Local portable installer (no admin required).
# Usage: powershell -ExecutionPolicy Bypass -File install.ps1 [-DesktopShortcut]
param([switch]$DesktopShortcut)
$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $MyInvocation.MyCommand.Path
$target = Join-Path $env:LOCALAPPDATA 'Programs\SheetPrompt.Local'
$versionFile = Join-Path $src 'version.txt'
if (Test-Path $versionFile) { $version = (Get-Content -LiteralPath $versionFile -Raw).Trim() } else { $version = '0.1.0' }

if (Test-Path $target) { Remove-Item -Recurse -Force $target }
New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item -Path (Join-Path $src '*') -Destination $target -Recurse -Force

$exe = Join-Path $target 'SheetPrompt.Local.exe'
if (-not (Test-Path $exe)) { throw 'SheetPrompt.Local.exe not found after copy' }

$ws = New-Object -ComObject WScript.Shell

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
New-Item -ItemType Directory -Force -Path $startMenu | Out-Null
$lnk = $ws.CreateShortcut((Join-Path $startMenu 'SheetPrompt Local.lnk'))
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $target
$lnk.IconLocation = $exe
$lnk.Description = 'SheetPrompt Local'
$lnk.Save()

if ($DesktopShortcut) {
    $desktop = [Environment]::GetFolderPath('Desktop')
    $dlnk = $ws.CreateShortcut((Join-Path $desktop 'SheetPrompt Local.lnk'))
    $dlnk.TargetPath = $exe
    $dlnk.WorkingDirectory = $target
    $dlnk.IconLocation = $exe
    $dlnk.Save()
}

$uninstall = Join-Path $target 'uninstall.ps1'
$regPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SheetPromptLocal'
if (Test-Path $regPath) { Remove-Item -Path $regPath -Recurse -Force }
New-Item -Path $regPath -Force | Out-Null
Set-ItemProperty -Path $regPath -Name DisplayName -Value 'SheetPrompt Local'
Set-ItemProperty -Path $regPath -Name DisplayVersion -Value $version
Set-ItemProperty -Path $regPath -Name Publisher -Value 'flyversyao'
Set-ItemProperty -Path $regPath -Name InstallLocation -Value $target
Set-ItemProperty -Path $regPath -Name DisplayIcon -Value $exe
Set-ItemProperty -Path $regPath -Name UninstallString -Value "powershell.exe -ExecutionPolicy Bypass -File `"$uninstall`""
Set-ItemProperty -Path $regPath -Name NoModify -Value 1 -Type DWord
Set-ItemProperty -Path $regPath -Name NoRepair -Value 1 -Type DWord

Write-Host "Installed SheetPrompt Local $version to $target"
