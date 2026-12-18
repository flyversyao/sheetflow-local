using ClosedXML.Excel;
using SheetFlow.Core.Merge;
using SheetFlow.Core.Reconcile;
using SheetFlow.Core.Split;
using SheetFlow.Core.Tables;
using Xunit;

namespace SheetFlow.Tests;

public sealed class ExcelTests
{
    private static string WriteWorkbook(string dir, string name, string sheet, params object?[][] rows)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheet);
        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                var v = rows[r][c];
                if (v is not null) ws.Cell(r + 1, c + 1).Value = XLCellValue.FromObject(v);
            }
        }
        wb.SaveAs(path);
        return path;
    }

    [Fact]
    public void Reads_first_sheet_header_and_rows()
    {
        using var ws = new TempWorkspace();
        var path = WriteWorkbook(ws.Root, "orders.xlsx", "订单",
            new object?[] { "order_id", "amount", "created_at" },
            new object?[] { "A001", 10.5, new DateTime(2026, 12, 1) });

        using var reader = TableFactory.Open(path);
        Assert.Equal(new[] { "order_id", "amount", "created_at" }, reader.Header);
        Assert.True(reader.TryReadRow(out var row));
        Assert.Equal("A001", row[0]);
        Assert.Equal("10.5", row[1]);
        Assert.Equal("2026-12-01", row[2]);
        Assert.False(reader.TryReadRow(out _));
        Assert.Contains("订单", reader.SourceName);
        Assert.True(TableFactory.IsExcel(path));
    }

    [Fact]
    public void Merges_xlsx_and_csv_by_column_name()
    {
        using var ws = new TempWorkspace();
        var xlsx = WriteWorkbook(ws.Root, "a.xlsx", "S1",
            new object?[] { "order_id", "amount" },
            new object?[] { "A001", 10 });
        var csv = ws.File("b.csv", "amount,order_id,note\n20,A002,ok\n");
        var output = Path.Combine(ws.Root, "merged.csv");

        var report = CsvMerger.Merge(new[] { xlsx, csv }, new MergeOptions(output));

        Assert.False(report.HasError);
        var lines = File.ReadAllLines(output);
        Assert.Equal("order_id,amount,note", lines[0]);
        Assert.Equal("A001,10,", lines[1]);
        Assert.Equal("A002,20,ok", lines[2]);
    }

    [Fact]
    public void Splits_xlsx_into_csv_files()
    {
        using var ws = new TempWorkspace();
        var xlsx = WriteWorkbook(ws.Root, "orders.xlsx", "S1",
            new object?[] { "order_id", "shop" },
            new object?[] { "A001", "shop-a" },
            new object?[] { "A002", "shop-b" },
            new object?[] { "A003", "shop-a" });
        var dir = Path.Combine(ws.Root, "out");

        var report = CsvSplitter.Split(xlsx, new SplitOptions(dir, ByColumn: "shop"), out var plan);

        Assert.False(report.HasError);
        Assert.Equal(2, plan.Count);
        var files = Directory.GetFiles(dir, "*.csv");
        Assert.Equal(2, files.Length);
        Assert.Empty(Directory.GetFiles(dir, "*.xlsx"));
        var a = File.ReadAllLines(Path.Combine(dir, "orders_shop-a.csv"));
        Assert.Equal(3, a.Length); // 表头 + 2 行
    }

    [Fact]
    public void Reconciles_xlsx_against_csv()
    {
        using var ws = new TempWorkspace();
        var xlsx = WriteWorkbook(ws.Root, "left.xlsx", "S1",
            new object?[] { "order_id", "amount" },
            new object?[] { "A001", 10 },
            new object?[] { "A002", 20 });
        var csv = ws.File("right.csv", "order_id,amount\nA001,10\nA002,25\nA003,30\n");
        var dir = Path.Combine(ws.Root, "recon");

        var report = CsvReconciler.Reconcile(new ReconcileOptions(xlsx, csv, new[] { "order_id" }, dir), out var counts);

        Assert.False(report.HasError);
        Assert.Equal(0, counts.OnlyInLeft);
        Assert.Equal(1, counts.OnlyInRight);   // A003
        Assert.Equal(1, counts.Changed);       // A002 金额不同
        Assert.Equal(2, counts.Matched);       // A001、A002 两边都有
    }

    [Fact]
    public void Writes_xlsx_output_with_typed_cells()
    {
        using var ws = new TempWorkspace();
        var csv = ws.File("a.csv", "order_id,amount,created_at,note\n00123,10.5,2026-12-01,ok\n");
        var output = Path.Combine(ws.Root, "out.xlsx");

        var report = CsvMerger.Merge(new[] { csv }, new MergeOptions(output));

        Assert.False(report.HasError);
        Assert.True(File.Exists(output));

        using var wb = new XLWorkbook(output);
        var sheet = wb.Worksheet(1);
        Assert.Equal("order_id", sheet.Cell(1, 1).GetString());
        // 前导零必须保留为文本，不能被 Excel 当数字吃掉
        Assert.Equal(XLDataType.Text, sheet.Cell(2, 1).DataType);
        Assert.Equal("00123", sheet.Cell(2, 1).GetString());
        // 金额按数字写入，才能在 Excel 里求和
        Assert.Equal(XLDataType.Number, sheet.Cell(2, 2).DataType);
        Assert.Equal(10.5, sheet.Cell(2, 2).GetDouble());
        // 日期按日期写入
        Assert.Equal(XLDataType.DateTime, sheet.Cell(2, 3).DataType);
    }

    [Fact]
    public void All_text_keeps_every_cell_as_text()
    {
        using var ws = new TempWorkspace();
        var csv = ws.File("a.csv", "amount\n10.5\n");
        var output = Path.Combine(ws.Root, "out.xlsx");

        CsvMerger.Merge(new[] { csv }, new MergeOptions(output, AllText: true));

        using var wb = new XLWorkbook(output);
        Assert.Equal(XLDataType.Text, wb.Worksheet(1).Cell(2, 1).DataType);
    }

    [Fact]
    public void Splits_into_xlsx_files()
    {
        using var ws = new TempWorkspace();
        var csv = ws.File("orders.csv", "id,shop\n1,a\n2,b\n3,a\n");
        var dir = Path.Combine(ws.Root, "out");

        var report = CsvSplitter.Split(csv, new SplitOptions(dir, ByColumn: "shop", OutputExtension: ".xlsx"), out var plan);

        Assert.False(report.HasError);
        Assert.Equal(2, plan.Count);
        Assert.Equal(2, Directory.GetFiles(dir, "*.xlsx").Length);
        Assert.Empty(Directory.GetFiles(dir, "*.csv"));
    }

    [Fact]
    public void Reconcile_writes_xlsx_details()
    {
        using var ws = new TempWorkspace();
        var left = ws.File("l.csv", "order_id,amount\nA001,10\nA002,20\n");
        var right = ws.File("r.csv", "order_id,amount\nA001,10\nA002,25\n");
        var dir = Path.Combine(ws.Root, "recon");

        var report = CsvReconciler.Reconcile(
            new ReconcileOptions(left, right, new[] { "order_id" }, dir, OutputExtension: ".xlsx"),
            out var counts);

        Assert.False(report.HasError);
        Assert.Equal(1, counts.Changed);
        foreach (var name in new[] { "only_left", "only_right", "changed", "duplicates" })
        {
            Assert.True(File.Exists(Path.Combine(dir, name + ".xlsx")), name);
        }
    }
}
