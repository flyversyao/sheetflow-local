using SheetFlow.Core.Csv;
using SheetFlow.Core.Models;
using SheetFlow.Core.Tables;

namespace SheetFlow.Core.Reconcile;

public sealed record ReconcileOptions(
    string LeftPath,
    string RightPath,
    IReadOnlyList<string> KeyColumns,
    string? OutputDirectory = null,
    char Delimiter = ',',
    string OutputExtension = ".csv",
    bool AllText = false);

public sealed record ReconcileCounts(
    int OnlyInLeft,
    int OnlyInRight,
    int Changed,
    int DuplicateKeys,
    int Matched);

/// <summary>
/// 双表对账：按关键列匹配，产出 仅左 / 仅右 / 字段变化 / 重复键 四份明细。
/// 键值比较使用 Ordinal，不做数值归一化——避免"看起来一样"被误判为相同。
/// </summary>
public static class CsvReconciler
{
    private const int MaxRows = 2_000_000;

    private sealed record LoadedTable(string[] Header, Dictionary<string, List<string[]>> Rows);

    public static OperationReport Reconcile(ReconcileOptions options, out ReconcileCounts counts) =>
        Reconcile(options, CancellationToken.None, out counts);

    public static OperationReport Reconcile(ReconcileOptions options, CancellationToken cancellationToken, out ReconcileCounts counts)
    {
        counts = new ReconcileCounts(0, 0, 0, 0, 0);
        var report = new OperationReport();
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(options.LeftPath)) { report.Error($"左表不存在: {options.LeftPath}"); return report; }
        if (!File.Exists(options.RightPath)) { report.Error($"右表不存在: {options.RightPath}"); return report; }
        if (options.KeyColumns.Count == 0) { report.Error("必须指定至少一个关键列"); return report; }

        var left = Load(options.LeftPath, options.Delimiter, options.KeyColumns, report, "左表", cancellationToken);
        if (left is null) return report;
        var right = Load(options.RightPath, options.Delimiter, options.KeyColumns, report, "右表", cancellationToken);
        if (right is null) return report;

        var leftTable = left.Rows;
        var rightTable = right.Rows;
        var leftHeader = left.Header;
        var rightHeader = right.Header;

        var valueColumns = leftHeader
            .Where(h => !IsKey(h, options.KeyColumns) && rightHeader.Contains(h, StringComparer.Ordinal))
            .ToList();

        var outDir = options.OutputDirectory ?? Path.GetDirectoryName(Path.GetFullPath(options.LeftPath))!;
        Directory.CreateDirectory(outDir);

        var onlyLeft = new List<string?[]> { leftHeader };
        var onlyRight = new List<string?[]> { rightHeader };
        var changed = new List<string?[]> { new[] { "key", "column", "left_value", "right_value" } };
        var duplicates = new List<string?[]> { new[] { "side", "key", "occurrences" } };

        var onlyLeftCount = 0;
        var onlyRightCount = 0;
        var changedCount = 0;
        var dupCount = 0;
        var matched = 0;

        foreach (var kv in leftTable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = kv.Key;
            var rows = kv.Value;

            if (rows.Count > 1)
            {
                duplicates.Add(new[] { "left", key, rows.Count.ToString() });
                dupCount += rows.Count - 1;
            }

            if (!rightTable.TryGetValue(key, out var other))
            {
                foreach (var r in rows)
                    onlyLeft.Add(leftHeader.Select((_, i) => i < r.Length ? r[i] : string.Empty).ToArray());
                onlyLeftCount += rows.Count;
                continue;
            }

            matched++;
            var l = rows[0];
            var r0 = other[0];

            foreach (var col in valueColumns)
            {
                var li = Array.IndexOf(leftHeader, col);
                var ri = Array.IndexOf(rightHeader, col);
                var lv = li >= 0 && li < l.Length ? l[li] : string.Empty;
                var rv = ri >= 0 && ri < r0.Length ? r0[ri] : string.Empty;
                if (!string.Equals(lv, rv, StringComparison.Ordinal))
                {
                    changed.Add(new[] { key, col, lv, rv });
                    changedCount++;
                }
            }
        }

        foreach (var kv in rightTable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = kv.Key;
            var rows = kv.Value;

            if (rows.Count > 1)
            {
                duplicates.Add(new[] { "right", key, rows.Count.ToString() });
                dupCount += rows.Count - 1;
            }

            if (leftTable.ContainsKey(key)) continue;

            foreach (var r in rows)
                onlyRight.Add(rightHeader.Select((_, i) => i < r.Length ? r[i] : string.Empty).ToArray());
            onlyRightCount += rows.Count;
        }

        var ext = options.OutputExtension.StartsWith('.')
            ? options.OutputExtension
            : "." + options.OutputExtension;
        var writeOptions = new TableWriteOptions(options.AllText, options.Delimiter);

        var onlyLeftPath = Path.Combine(outDir, "only_left" + ext);
        var onlyRightPath = Path.Combine(outDir, "only_right" + ext);
        var changedPath = Path.Combine(outDir, "changed" + ext);
        var duplicatesPath = Path.Combine(outDir, "duplicates" + ext);

        WriteTable(onlyLeftPath, onlyLeft, writeOptions, cancellationToken);
        WriteTable(onlyRightPath, onlyRight, writeOptions, cancellationToken);
        WriteTable(changedPath, changed, writeOptions, cancellationToken);
        WriteTable(duplicatesPath, duplicates, writeOptions, cancellationToken);

        report.Outputs.AddRange(new[] { onlyLeftPath, onlyRightPath, changedPath, duplicatesPath });

        counts = new ReconcileCounts(onlyLeftCount, onlyRightCount, changedCount, dupCount, matched);
        report.RowsIn = leftTable.Values.Sum(v => (long)v.Count) + rightTable.Values.Sum(v => (long)v.Count);
        report.RowsOut = onlyLeftCount + onlyRightCount + changedCount;

        report.Info($"仅左表 {onlyLeftCount} 行，仅右表 {onlyRightCount} 行，字段变化 {changedCount} 处，重复键 {dupCount} 个，匹配 {matched} 个");
        if (dupCount > 0) report.Warn($"检测到重复键，已写入 duplicates{ext}，请人工确认");
        return report;
    }

    private static bool IsKey(string column, IReadOnlyList<string> keys) =>
        keys.Any(k => string.Equals(k, column, StringComparison.OrdinalIgnoreCase));

    private static LoadedTable? Load(
        string path,
        char delimiter,
        IReadOnlyList<string> keys,
        OperationReport report,
        string label,
        CancellationToken cancellationToken)
    {
        using var reader = TableFactory.Open(path, delimiter);
        var header = reader.Header;
        if (header.Length == 0) { report.Error($"{label}为空"); return null; }

        var keyIndexes = new List<int>();
        foreach (var key in keys)
        {
            var idx = Array.FindIndex(header, h => string.Equals(h.Trim(), key, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
            {
                report.Error($"{label}找不到关键列 \"{key}\"，可用列: {string.Join(", ", header)}");
                return null;
            }
            keyIndexes.Add(idx);
        }

        var table = new Dictionary<string, List<string[]>>(StringComparer.Ordinal);
        string[]? row;
        var n = 0L;
        while (reader.TryReadRow(out row))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++n > MaxRows)
            {
                report.Error($"{label}超过 {MaxRows} 行，请先按关键列拆分后再对账");
                return null;
            }

            var key = string.Join('\u0001', keyIndexes.Select(i => i < row.Length ? row[i] : string.Empty));
            if (key.All(c => c == '\u0001')) continue;

            if (!table.TryGetValue(key, out var list))
            {
                list = new List<string[]>(1);
                table[key] = list;
            }
            list.Add(row);
        }

        return new LoadedTable(header, table);
    }

    private static void WriteTable(string path, List<string?[]> rows, TableWriteOptions options, CancellationToken cancellationToken)
    {
        var header = rows[0].Select(x => x ?? string.Empty).ToArray();
        using var writer = TableWriterFactory.Create(path, header, options);
        for (var i = 1; i < rows.Count; i++)
        {
            if ((i & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            writer.WriteRow(rows[i]!);
        }
        writer.Flush();
    }
}
