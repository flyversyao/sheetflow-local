using ClosedXML.Excel;

// 生成演示/冒烟用的合成数据。全部为虚构值，可安全用于截图与文档。
// 用法: dotnet run --project tools/SheetFlow.Fixtures -- <输出目录> [行数]
var outDir = args.Length > 0 ? args[0] : "bench-data/fixtures";
var orderRows = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 200;
Directory.CreateDirectory(outDir);

var ordersXlsx = Path.Combine(outDir, "orders.xlsx");
var settlementCsv = Path.Combine(outDir, "settlement.csv");
var extraCsv = Path.Combine(outDir, "orders_extra.csv");

// 订单表：xlsx，含日期与小数
using (var wb = new XLWorkbook())
{
    var ws = wb.Worksheets.Add("订单");
    string[] header = { "order_id", "shop", "sku", "qty", "amount", "created_at" };
    for (var c = 0; c < header.Length; c++) ws.Cell(1, c + 1).Value = header[c];

    var shops = new[] { "shop-a", "shop-b", "shop-c" };
    for (var i = 1; i <= orderRows; i++)
    {
        var r = i + 1;
        ws.Cell(r, 1).Value = $"ORD{i:D4}";
        ws.Cell(r, 2).Value = shops[i % 3];
        ws.Cell(r, 3).Value = $"SKU-{i % 20:D3}";
        ws.Cell(r, 4).Value = (i % 9) + 1;
        ws.Cell(r, 5).Value = Math.Round((i % 500) + 9.99, 2);
        ws.Cell(r, 6).Value = new DateTime(2026, 12, (i % 28) + 1);
    }

    ws.Columns().AdjustToContents();
    wb.SaveAs(ordersXlsx);
}

// 结算表：CSV，缺少 2% 的订单，另有一些行的金额不一致
var lines = new List<string> { "order_id,amount,settled_at" };
for (var i = 1; i <= orderRows; i++)
{
    if (i % 50 == 0) continue;
    var amount = Math.Round((i % 500) + 9.99, 2);
    if (i % 37 == 0) amount = Math.Round(amount + 0.01, 2);
    lines.Add($"ORD{i:D4},{amount},2026-12-30");
}
File.WriteAllLines(settlementCsv, lines, new System.Text.UTF8Encoding(false));

// 第二个订单文件：列顺序不同、含缺失列
File.WriteAllLines(extraCsv, new[]
{
    "amount,order_id,shop,note",
    "19.99,ORD0101,shop-a,补录",
    "29.50,ORD0102,shop-b,"
}, new System.Text.UTF8Encoding(false));

Console.WriteLine($"已生成: {ordersXlsx}, {settlementCsv}, {extraCsv}");
Console.WriteLine($"orders.xlsx 数据行数: {orderRows}");
