# Build SheetPrompt Local portable package: self-contained single-file GUI + CLI + README + install scripts.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/package-sheetprompt.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

[xml]$props = Get-Content -LiteralPath (Join-Path $root 'products\sheetprompt\Directory.Build.props') -Encoding UTF8
$version = $props.Project.PropertyGroup.Version
if (-not $version) { $version = '0.1.0' }
$rid = 'win-x64'

$pubGui = Join-Path $root 'publish\sheetprompt-gui'
$pubCli = Join-Path $root 'publish\sheetprompt-cli'
$dist = Join-Path $root 'dist'
$stage = Join-Path $dist "SheetPrompt.Local-$version-$rid"

foreach ($p in $pubGui, $pubCli, $stage) {
    if (Test-Path $p) { Remove-Item -Recurse -Force $p }
}
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Write-Host '== restore (win-x64, NuGetAudit off)'
dotnet restore products/sheetprompt/src/SheetPrompt.Gui -r $rid -p:NuGetAudit=false --nologo -v q
if ($LASTEXITCODE -ne 0) { exit 1 }
dotnet restore products/sheetprompt/src/SheetPrompt.Cli -r $rid -p:NuGetAudit=false --nologo -v q
if ($LASTEXITCODE -ne 0) { exit 1 }

Write-Host '== publish GUI (self-contained, single-file)'
dotnet publish products/sheetprompt/src/SheetPrompt.Gui -c Release -r $rid --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $pubGui
if ($LASTEXITCODE -ne 0) { exit 1 }

Write-Host '== publish CLI (self-contained, single-file)'
dotnet publish products/sheetprompt/src/SheetPrompt.Cli -c Release -r $rid --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $pubCli
if ($LASTEXITCODE -ne 0) { exit 1 }

Copy-Item (Join-Path $pubGui 'SheetPrompt.Local.exe') $stage
Copy-Item (Join-Path $pubCli 'SheetPrompt.Cli.exe') $stage
Copy-Item (Join-Path $root 'products\sheetprompt\README.md') $stage
Copy-Item (Join-Path $root 'packaging\sheetprompt\install.ps1') $stage
Copy-Item (Join-Path $root 'packaging\sheetprompt\uninstall.ps1') $stage
Set-Content -Path (Join-Path $stage 'version.txt') -Value $version -Encoding ASCII

$zip = Join-Path $dist "SheetPrompt.Local-$version-$rid.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force

Write-Host ''
Write-Host "Portable package: $zip"
Write-Host ("Size: {0:N1} MB" -f ((Get-Item $zip).Length / 1MB))
