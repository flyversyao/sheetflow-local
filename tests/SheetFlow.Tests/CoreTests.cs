using System.Text;
using SheetFlow.Core.Csv;
using SheetFlow.Core.Merge;
using SheetFlow.Core.Reconcile;
using SheetFlow.Core.Split;
using Xunit;

namespace SheetFlow.Tests;

public sealed class TempWorkspace : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "sheetflow-test-" + Guid.NewGuid().ToString("N"));

    public TempWorkspace() => Directory.CreateDirectory(Root);

    public string File(string name, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch { /* 测试清理失败不影响结论 */ }
    }
}

public sealed class CsvReaderTests
{
    [Fact]
    public void Reads_quoted_field_with_comma_and_newline()
    {
        using var ws = new TempWorkspace();
        var path = ws.File("a.csv", "id,note\n1,\"hello, world\"\n2,\"line1\nline2\"\n");

        using var reader = CsvReader.Open(path, ',');
        var header = reader.ReadRow();
        Assert.Equal(new[] { "id", "note" }, header);

        var row1 = reader.ReadRow();
        Assert.Equal("hello, world", row1![1]);

        var row2 = reader.ReadRow();
        Assert.Equal("line1\nline2", row2![1]);
    }

    [Fact]
    public void Reads_escaped_quotes()
    {
        using var ws = new TempWorkspace();
        var path = ws.File("b.csv", "id,note\n1,\"say \"\"hi\"\"\"\n");

        using var reader = CsvReader.Open(path, ',');
        reader.ReadRow();
        var row = reader.ReadRow();
        Assert.Equal("say \"hi\"", row![1]);
    }

    [Fact]
    public void Sniffs_tab_delimiter()
    {
        using var ws = new TempWorkspace();
        var path = ws.File("c.tsv", "id\tname\n1\tfoo\n");

        using var reader = CsvReader.Open(path);
        var header = reader.ReadRow();
        Assert.Equal(new[] { "id", "name" }, header);
    }

    [Fact]
    public void Detects_gb18030_without_bom()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var gb = Encoding.GetEncoding("GB18030");
        var bytes = gb.GetBytes("订单号,金额\nA001,19.9\n");

        var detected = EncodingDetector.Detect(bytes);
        Assert.Equal(gb.WebName, detected.WebName);
    }
}

public sealed class MergerTests
{
    [Fact]
    public void Aligns_columns_by_name_not_position()
    {
        using var ws = new TempWorkspace();
        var a = ws.File("a.csv", "id,name\n1,foo\n");
        var b = ws.File("b.csv", "name,id,extra\nbar,2,x\n");
        var output = Path.Combine(ws.Root, "merged.csv");

        var report = CsvMerger.Merge(new[] { a, b }, new MergeOptions(output));

        Assert.False(report.HasError);
        var lines = System.IO.File.ReadAllLines(output);
        Assert.Equal("id,name,extra", lines[0]);
        Assert.Equal("1,foo,", lines[1]);
        Assert.Equal("2,bar,x", lines[2]);
        Assert.Equal(2, report.RowsOut);
    }

    [Fact]
    public void Adds_source_column()
    {
        using var ws = new TempWorkspace();
        var a = ws.File("orders-1.csv", "id\n1\n");
        var b = ws.File("orders-2.csv", "id\n2\n");
        var output = Path.Combine(ws.Root, "merged.csv");

        CsvMerger.Merge(new[] { a, b }, new MergeOptions(output, AddSourceColumn: true));

        var lines = System.IO.File.ReadAllLines(output);
        Assert.Equal("_source,id", lines[0]);
        Assert.Equal("orders-1.csv,1", lines[1]);
        Assert.Equal("orders-2.csv,2", lines[2]);
    }

    [Fact]
    public void Refuses_missing_input()
    {
        using var ws = new TempWorkspace();
        var report = CsvMerger.Merge(new[] { Path.Combine(ws.Root, "nope.csv") }, new MergeOptions(Path.Combine(ws.Root, "o.csv")));
        Assert.True(report.HasError);
    }
}

public sealed class SplitterTests
{
    [Fact]
    public void Splits_by_column_value()
    {
        using var ws = new TempWorkspace();
        var input = ws.File("orders.csv", "id,shop\n1,A\n2,B\n3,A\n");
        var dir = Path.Combine(ws.Root, "out");

        var report = CsvSplitter.Split(input, new SplitOptions(dir, ByColumn: "shop"), out var plan);

        Assert.False(report.HasError);
        Assert.Equal(2, plan.Count);
        Assert.True(System.IO.File.Exists(Path.Combine(dir, "orders_A.csv")));
        var lines = System.IO.File.ReadAllLines(Path.Combine(dir, "orders_A.csv"));
        Assert.Equal(3, lines.Length); // 表头 + 2 行
    }

    [Fact]
    public void Dry_run_writes_nothing()
    {
        using var ws = new TempWorkspace();
        var input = ws.File("orders.csv", "id,shop\n1,A\n2,B\n");
        var dir = Path.Combine(ws.Root, "out");

        var report = CsvSplitter.Split(input, new SplitOptions(dir, ByColumn: "shop", DryRun: true), out var plan);

        Assert.False(report.HasError);
        Assert.Equal(2, plan.Count);
        Assert.False(Directory.Exists(dir) && Directory.GetFiles(dir).Length > 0);
    }

    [Fact]
    public void Chunks_by_max_rows()
    {
        using var ws = new TempWorkspace();
        var input = ws.File("big.csv", "id\n1\n2\n3\n4\n5\n");
        var dir = Path.Combine(ws.Root, "out");

        var report = CsvSplitter.Split(input, new SplitOptions(dir, MaxRowsPerFile: 2), out _);

        Assert.False(report.HasError);
        Assert.Equal(3, Directory.GetFiles(dir, "*.csv").Length);
        Assert.Equal(5, report.RowsOut);
    }

    [Fact]
    public void Rejects_unknown_column()
    {
        using var ws = new TempWorkspace();
        var input = ws.File("orders.csv", "id,shop\n1,A\n");
        var report = CsvSplitter.Split(input, new SplitOptions(Path.Combine(ws.Root, "out"), ByColumn: "nope"), out _);
        Assert.True(report.HasError);
    }
}

public sealed class ReconcilerTests
{
    [Fact]
    public void Reports_only_left_only_right_changed_and_duplicates()
    {
        using var ws = new TempWorkspace();
        var left = ws.File("left.csv", "order_id,amount\nA001,10\nA002,20\nA003,30\nA004,40\nA004,41\n");
        var right = ws.File("right.csv", "order_id,amount\nA001,10\nA002,25\nA003,30\nA005,90\n");
        var dir = Path.Combine(ws.Root, "recon");

        var report = CsvReconciler.Reconcile(new ReconcileOptions(left, right, new[] { "order_id" }, dir), out var counts);

        Assert.False(report.HasError);
        Assert.Equal(2, counts.OnlyInLeft);   // A004 两行（重复键）
        Assert.Equal(1, counts.OnlyInRight);  // A005
        Assert.Equal(1, counts.Changed);      // A002 金额变化
        Assert.Equal(1, counts.DuplicateKeys);
        Assert.Equal(3, counts.Matched);      // A001 A002 A003

        Assert.True(System.IO.File.Exists(Path.Combine(dir, "only_left.csv")));
        Assert.True(System.IO.File.Exists(Path.Combine(dir, "only_right.csv")));
        Assert.True(System.IO.File.Exists(Path.Combine(dir, "changed.csv")));
        Assert.True(System.IO.File.Exists(Path.Combine(dir, "duplicates.csv")));
    }

    [Fact]
    public void Rejects_missing_key_column()
    {
        using var ws = new TempWorkspace();
        var left = ws.File("l.csv", "id,amount\nA001,10\n");
        var right = ws.File("r.csv", "id,amount\nA001,10\n");

        var report = CsvReconciler.Reconcile(new ReconcileOptions(left, right, new[] { "order_id" }), out _);
        Assert.True(report.HasError);
    }
}
