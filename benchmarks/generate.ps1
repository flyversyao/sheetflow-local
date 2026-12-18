param(
    [int]$Rows = 1000000,
    [string]$OutDir = "bench-data"
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$leftPath = Join-Path $OutDir "orders.csv"
$rightPath = Join-Path $OutDir "settlement.csv"
$enc = New-Object System.Text.UTF8Encoding($false)
$shops = @('shop-a', 'shop-b', 'shop-c', 'shop-d')

# ---- 左表：订单 ----
$start = Get-Date
$fs = [System.IO.File]::Create($leftPath)
$w = New-Object System.IO.StreamWriter($fs, $enc, 65536)
try {
    $w.WriteLine('order_id,shop,sku,qty,amount,currency,created_at,note')
    for ($i = 1; $i -le $Rows; $i++) {
        $id = 'ORD' + $i.ToString('D9')
        $shop = $shops[$i % 4]
        $sku = 'SKU-' + ($i % 200).ToString('D4')
        $qty = ($i % 9) + 1
        $amount = [math]::Round((($i % 5000) + 9.99), 2)
        $month = (($i % 12) + 1).ToString('D2')
        $day = (($i % 28) + 1).ToString('D2')
        $note = if ($i % 97 -eq 0) { '"含逗号,需转义"' } else { '' }
        $w.WriteLine("$id,$shop,$sku,$qty,$amount,USD,2026-$month-$day,$note")
    }
}
finally {
    $w.Dispose()
    $fs.Dispose()
}
$secs = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)
$mb = [math]::Round((Get-Item -LiteralPath $leftPath).Length / 1MB, 1)
Write-Host ("orders.csv : {0} 行, {1} MB, {2}s" -f $Rows, $mb, $secs)

# ---- 右表：结算（约 2% 仅在左表，0.2% 金额差异）----
$start = Get-Date
$fs = [System.IO.File]::Create($rightPath)
$w = New-Object System.IO.StreamWriter($fs, $enc, 65536)
$written = 0
try {
    $w.WriteLine('order_id,amount,settled_at')
    for ($i = 1; $i -le $Rows; $i++) {
        if ($i % 50 -eq 0) { continue }
        $amount = [math]::Round((($i % 5000) + 9.99), 2)
        if ($i % 499 -eq 0) { $amount = [math]::Round($amount + 0.01, 2) }
        $id = 'ORD' + $i.ToString('D9')
        $w.WriteLine("$id,$amount,2026-12-13")
        $written++
    }
}
finally {
    $w.Dispose()
    $fs.Dispose()
}
$secs = [math]::Round(((Get-Date) - $start).TotalSeconds, 2)
$mb = [math]::Round((Get-Item -LiteralPath $rightPath).Length / 1MB, 1)
Write-Host ("settlement.csv : {0} 行, {1} MB, {2}s" -f $written, $mb, $secs)
