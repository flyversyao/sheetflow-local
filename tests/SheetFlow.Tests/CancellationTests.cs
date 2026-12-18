using SheetFlow.Core.Merge;
using SheetFlow.Core.Reconcile;
using SheetFlow.Core.Split;
using Xunit;

namespace SheetFlow.Tests;

public sealed class CancellationTests
{
    [Fact]
    public void Merge_throws_when_cancelled()
    {
        using var ws = new TempWorkspace();
        var csv = ws.File("a.csv", "id\n1\n2\n");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            CsvMerger.Merge(new[] { csv }, new MergeOptions(Path.Combine(ws.Root, "out.csv")), cts.Token));
        Assert.False(File.Exists(Path.Combine(ws.Root, "out.csv")));
    }

    [Fact]
    public void Split_throws_when_cancelled()
    {
        using var ws = new TempWorkspace();
        var csv = ws.File("orders.csv", "id,shop\n1,a\n2,b\n");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            CsvSplitter.Split(csv, new SplitOptions(Path.Combine(ws.Root, "out"), ByColumn: "shop"), cts.Token, out _));
    }

    [Fact]
    public void Reconcile_throws_when_cancelled()
    {
        using var ws = new TempWorkspace();
        var left = ws.File("l.csv", "order_id,amount\nA,1\n");
        var right = ws.File("r.csv", "order_id,amount\nA,1\n");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            CsvReconciler.Reconcile(new ReconcileOptions(left, right, new[] { "order_id" }, Path.Combine(ws.Root, "out")), cts.Token, out _));
    }
}
