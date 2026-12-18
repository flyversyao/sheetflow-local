# Local pre-flight: mirrors CI order. Run before committing/pushing.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/verify.ps1
# Validation only - does not modify sources.

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Step($name, $block) {
    Write-Host "== $name" -ForegroundColor Cyan
    & $block
    if ($LASTEXITCODE -ne 0) {
        Write-Host "FAILED: $name" -ForegroundColor Red
        exit 1
    }
}

Step 'restore' { dotnet restore --nologo -v q }
Step 'build-release' { dotnet build -c Release --no-restore --nologo -v q }
Step 'test' { dotnet test -c Release --no-build --nologo -v q }

Step 'fixtures' { dotnet run --project tools/SheetFlow.Fixtures -c Release --no-build -- bench-data/fixtures }
Step 'smoke-merge-csv' { dotnet run --project src/SheetFlow.Cli -c Release --no-build -- merge --out bench-data/fixtures/merged.csv bench-data/fixtures/orders.xlsx bench-data/fixtures/orders_extra.csv }
Step 'smoke-merge-xlsx' { dotnet run --project src/SheetFlow.Cli -c Release --no-build -- merge --out bench-data/fixtures/merged.xlsx bench-data/fixtures/orders.xlsx bench-data/fixtures/orders_extra.csv }
Step 'smoke-split-xlsx' { dotnet run --project src/SheetFlow.Cli -c Release --no-build -- split --in bench-data/fixtures/orders.xlsx --out bench-data/fixtures/split-x --by shop --format xlsx }

$privKey = Join-Path $env:APPDATA 'SheetFlow\license-private-key.pem'
if (Test-Path $privKey) {
    Step 'issue-test-license' { dotnet run --project tools/SheetFlow.LicenseGen -c Release --no-build -- issue --email ci@test.local --order CI-TEST --until 2027-12-31 --key $privKey --out bench-data/ci-license.txt }
    Step 'smoke-reconcile-xlsx' { dotnet run --project src/SheetFlow.Cli -c Release --no-build -- reconcile --license bench-data/ci-license.txt --left bench-data/fixtures/orders.xlsx --right bench-data/fixtures/settlement.csv --keys order_id --out bench-data/fixtures/recon-x --format xlsx }
} else {
    Write-Host '== smoke-reconcile skipped (no local private key)'
}

Write-Host ''
Write-Host 'ALL CHECKS PASSED' -ForegroundColor Green
