# Benchmark runner: measures elapsed time and peak working set for each scenario.
# ASCII-only on purpose: avoids codepage issues on Windows PowerShell hosts.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $root 'bench-data'
if (-not (Test-Path $data)) { throw "bench-data not found. Run generate.ps1 first." }

$cli = Get-ChildItem -Path (Join-Path $root 'src/SheetFlow.Cli/bin/Release') -Recurse -Filter 'SheetFlow.Cli.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $cli) { throw 'Build first: dotnet build src/SheetFlow.Cli -c Release' }

function Run-Scenario {
    param(
        [string]$Name,
        [long]$Rows,
        [string[]]$Arguments
    )

    $sw = Get-Date
    $proc = Start-Process -FilePath $cli.FullName -ArgumentList $Arguments -PassThru -NoNewWindow
    $peakBytes = 0L
    while (-not $proc.HasExited) {
        try {
            $proc.Refresh()
            if ($proc.WorkingSet64 -gt $peakBytes) { $peakBytes = $proc.WorkingSet64 }
        } catch { }
        Start-Sleep -Milliseconds 100
    }
    $proc.WaitForExit()
    $elapsed = [math]::Round(((Get-Date) - $sw).TotalSeconds, 2)
    $peak = [math]::Round($peakBytes / 1MB, 1)
    $exitCode = if ($null -ne $proc.ExitCode) { $proc.ExitCode } else { 'n/a' }
    Write-Host ("{0}: {1}s, peak {2} MB, exit {3}" -f $Name, $elapsed, $peak, $exitCode)
    return [pscustomobject]@{ Name = $Name; Rows = $Rows; Seconds = $elapsed; PeakMB = $peak; Exit = $exitCode }
}

$results = @()

$results += Run-Scenario -Name 'reconcile-1M' -Rows 1980000 -Arguments @(
    'reconcile',
    '--left',  (Join-Path $data 'orders.csv'),
    '--right', (Join-Path $data 'settlement.csv'),
    '--keys',  'order_id',
    '--out',   (Join-Path $data 'recon')
)

$results += Run-Scenario -Name 'split-by-column-1M' -Rows 1000000 -Arguments @(
    'split',
    '--in',  (Join-Path $data 'orders.csv'),
    '--out', (Join-Path $data 'split'),
    '--by',  'shop'
)

$results += Run-Scenario -Name 'merge-2-files' -Rows 1980000 -Arguments @(
    'merge',
    '--out', (Join-Path $data 'merged.csv'),
    (Join-Path $data 'orders.csv'),
    (Join-Path $data 'settlement.csv')
)

$report = Join-Path $data 'report.md'
$lines = @(
    '# Benchmark report',
    '',
    ('Generated: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')),
    '',
    '| Scenario | Rows | Seconds | Peak MB | Exit |',
    '|---|---|---|---|---|'
)
foreach ($r in $results) {
    $lines += ('| {0} | {1} | {2} | {3} | {4} |' -f $r.Name, $r.Rows, $r.Seconds, $r.PeakMB, $r.Exit)
}
$lines += ''
$lines += '> Synthetic data only. Reference machine is a development Windows host; not a promise for any specific hardware.'

$lines -join "`n" | Set-Content -LiteralPath $report -Encoding UTF8
Write-Host "report -> $report"
