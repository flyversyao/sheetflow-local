using SheetFlow.Core.Models;
using SheetFlow.Core.Tables;

namespace SheetFlow.Core.Merge;

public sealed record MergeOptions(
    string OutputPath,
    bool AddSourceColumn = false,
    char Delimiter = ',',
    string SourceColumnName = "_source",
    bool AllText = false);

/// <summary>
/// 多表合并：按列名对齐，而不是按列位置。
/// 缺失列留空；重复列名自动加后缀并给出警告。
/// 输出格式由 --out 扩展名决定：.xlsx 写 Excel，其余写 CSV。
/// </summary>
public static class CsvMerger
{
    public static OperationReport Merge(IReadOnlyList<string> inputs, MergeOptions options) =>
        Merge(inputs, options, CancellationToken.None);

    public static OperationReport Merge(IReadOnlyList<string> inputs, MergeOptions options, CancellationToken cancellationToken)
    {
        var report = new OperationReport();
        cancellationToken.ThrowIfCancellationRequested();
        if (inputs.Count == 0)
        {
            report.Error("没有输入文件");
            return report;
        }

        var files = new List<(string Path, string[] Header)>();
        foreach (var path in inputs)
        {
            if (!File.Exists(path))
            {
                report.Error($"文件不存在: {path}");
                continue;
            }

            using var reader = TableFactory.Open(path, options.Delimiter);
            var header = reader.Header;
            if (header.Length == 0)
            {
                report.Warn($"空文件已跳过: {reader.SourceName}");
                continue;
            }

            files.Add((path, NormalizeHeader(header, path, report)));
        }

        if (files.Count == 0)
        {
            report.Error("没有可用的输入文件");
            return report;
        }

        var columns = new List<string>();
        foreach (var f in files)
            foreach (var c in f.Header)
                if (!columns.Contains(c)) columns.Add(c);

        var outputColumns = options.AddSourceColumn
            ? new[] { options.SourceColumnName }.Concat(columns).ToArray()
            : columns.ToArray();

        var extension = Path.GetExtension(options.OutputPath);
        var tmp = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(options.OutputPath)) ?? ".",
            Path.GetFileNameWithoutExtension(options.OutputPath) + ".tmp" + extension);

        try
        {
            using (var writer = TableWriterFactory.Create(tmp, outputColumns,
                       new TableWriteOptions(options.AllText, options.Delimiter)))
            {
                foreach (var (path, header) in files)
                {
                    using var reader = TableFactory.Open(path, options.Delimiter);

                    var index = new Dictionary<string, int>(StringComparer.Ordinal);
                    for (var i = 0; i < header.Length; i++) index[header[i]] = i;

                    var fileRows = 0L;
                    while (reader.TryReadRow(out var row))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (row.Length == 1 && row[0].Length == 0)
                        {
                            report.Warn($"{reader.SourceName} 第 {fileRows + 2} 行为空行，已跳过");
                            continue;
                        }

                        var values = new string?[outputColumns.Length];
                        var offset = options.AddSourceColumn ? 1 : 0;
                        if (options.AddSourceColumn) values[0] = reader.SourceName;

                        for (var c = 0; c < columns.Count; c++)
                        {
                            values[c + offset] = index.TryGetValue(columns[c], out var pos) && pos < row.Length
                                ? row[pos]
                                : string.Empty;
                        }

                        writer.WriteRow(values);
                        fileRows++;
                        report.RowsIn++;
                    }

                    report.Info($"{reader.SourceName}: {fileRows} 行");
                    if (fileRows == 0) report.Warn($"{reader.SourceName} 只有表头");
                }

                writer.Flush();
                if (writer is XlsxTableWriter xlsx)
                {
                    if (xlsx.SheetCount > 1)
                    {
                        report.Warn($"行数超过单表上限，已自动分成 {xlsx.SheetCount} 个工作表");
                    }

                    if (xlsx.RowsWritten > 100_000)
                    {
                        report.Warn($"XLSX 输出 {xlsx.RowsWritten:N0} 行较慢且占用内存，若后续还要程序处理，建议改用 CSV");
                    }
                }
            }

            if (File.Exists(options.OutputPath)) File.Delete(options.OutputPath);
            File.Move(tmp, options.OutputPath);
            report.Outputs.Add(options.OutputPath);
            report.RowsOut = report.RowsIn;
        }
        catch (OperationCanceledException)
        {
            if (File.Exists(tmp)) File.Delete(tmp);
            throw;
        }
        catch (Exception ex)
        {
            report.Error($"合并失败: {ex.Message}");
            if (File.Exists(tmp)) File.Delete(tmp);
        }

        return report;
    }

    private static string[] NormalizeHeader(string[] header, string path, OperationReport report)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new string[header.Length];
        for (var i = 0; i < header.Length; i++)
        {
            var name = string.IsNullOrWhiteSpace(header[i]) ? $"列{i + 1}" : header[i].Trim();
            if (seen.TryGetValue(name, out var n))
            {
                seen[name] = n + 1;
                var renamed = $"{name}_{n + 1}";
                report.Warn($"{Path.GetFileName(path)} 存在重复列名 \"{name}\"，已重命名为 \"{renamed}\"");
                name = renamed;
            }
            else
            {
                seen[name] = 1;
            }
            result[i] = name;
        }
        return result;
    }
}
