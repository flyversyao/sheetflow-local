using SheetFlow.Core.Models;
using SheetFlow.Core.Tables;

namespace SheetFlow.Core.Split;

public sealed record SplitOptions(
    string OutputDirectory,
    string? ByColumn = null,
    int? MaxRowsPerFile = null,
    string NameTemplate = "{name}_{key}",
    bool DryRun = false,
    char Delimiter = ',',
    string OutputExtension = ".csv",
    bool AllText = false);

public sealed record SplitPlanItem(string FileName, long RowCount);

/// <summary>
/// 拆分：按某列取值分组，或按行数切块。默认先 dry-run 出计划，再执行。
/// 文件名做非法字符清理；同一分组始终写入同一文件；不覆盖已存在文件。
/// 输出格式由 OutputExtension 决定（.csv / .xlsx）。
/// </summary>
public static class CsvSplitter
{
    private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

    public static OperationReport Split(string input, SplitOptions options, out IReadOnlyList<SplitPlanItem> plan) =>
        Split(input, options, CancellationToken.None, out plan);

    public static OperationReport Split(string input, SplitOptions options, CancellationToken cancellationToken, out IReadOnlyList<SplitPlanItem> plan)
    {
        var report = new OperationReport();
        var items = new List<SplitPlanItem>();
        plan = items;
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(input))
        {
            report.Error($"文件不存在: {input}");
            return report;
        }

        if (options.ByColumn is null && options.MaxRowsPerFile is null)
        {
            report.Error("必须指定 --by <列名> 或 --max-rows <行数>");
            return report;
        }

        var extension = options.OutputExtension.StartsWith('.')
            ? options.OutputExtension
            : "." + options.OutputExtension;

        var baseName = Path.GetFileNameWithoutExtension(input);
        var isExcelInput = TableFactory.IsExcel(input);

        using var reader = TableFactory.Open(input, options.Delimiter);
        var header = reader.Header;
        if (header.Length == 0)
        {
            report.Error("输入文件为空");
            return report;
        }

        var keyIndex = -1;
        if (options.ByColumn is not null)
        {
            keyIndex = Array.FindIndex(header, h =>
                string.Equals(h.Trim(), options.ByColumn, StringComparison.OrdinalIgnoreCase));
            if (keyIndex < 0)
            {
                report.Error($"找不到列 \"{options.ByColumn}\"，可用列: {string.Join(", ", header)}");
                return report;
            }
        }

        if (isExcelInput && extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            report.Info($"Excel 输入按单表读取（{reader.SourceName}），输出为 CSV");
        }

        var writers = new Dictionary<string, ITableWriter>(StringComparer.Ordinal);
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        var createdFiles = new Dictionary<string, string>(StringComparer.Ordinal);
        var writeOptions = new TableWriteOptions(options.AllText, options.Delimiter);

        try
        {
            if (options.DryRun)
            {
                var dryCounter = 0;
                long dryRows = 0;

                while (reader.TryReadRow(out var r))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    report.RowsIn++;
                    string fn;
                    if (keyIndex >= 0)
                    {
                        var key = Sanitize(keyIndex < r.Length ? r[keyIndex] : "_empty");
                        fn = options.NameTemplate.Replace("{name}", baseName).Replace("{key}", key) + extension;
                    }
                    else
                    {
                        if (dryRows >= options.MaxRowsPerFile!.Value) { dryCounter++; dryRows = 0; }
                        dryRows++;
                        fn = $"{baseName}_{dryCounter:D4}{extension}";
                    }

                    counts.TryGetValue(fn, out var c);
                    counts[fn] = c + 1;
                }
            }
            else
            {
                Directory.CreateDirectory(options.OutputDirectory);

                if (keyIndex >= 0)
                {
                    while (reader.TryReadRow(out var row))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        report.RowsIn++;
                        var rawKey = keyIndex < row.Length ? row[keyIndex] : string.Empty;
                        var key = Sanitize(string.IsNullOrWhiteSpace(rawKey) ? "_empty" : rawKey);
                        var baseFile = options.NameTemplate.Replace("{name}", baseName).Replace("{key}", key);

                        if (!writers.TryGetValue(key, out var w))
                        {
                            var path = UniquePath(options.OutputDirectory, baseFile, extension, createdFiles);
                            w = TableWriterFactory.Create(path, header, writeOptions);
                            writers[key] = w;
                            createdFiles[key] = Path.GetFileName(path);
                            report.Outputs.Add(path);
                        }

                        w.WriteRow(row);
                        report.RowsOut++;
                        var fn = createdFiles[key];
                        counts.TryGetValue(fn, out var c);
                        counts[fn] = c + 1;
                    }
                }
                else
                {
                    ITableWriter? chunkWriter = null;
                    var chunkIndex = 0;
                    long chunkRows = 0;

                    while (reader.TryReadRow(out var chunkRow))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        report.RowsIn++;

                        if (chunkWriter is null || chunkRows >= options.MaxRowsPerFile!.Value)
                        {
                            chunkWriter?.Flush();
                            chunkWriter?.Dispose();
                            chunkWriter = null;
                            chunkIndex++;
                            chunkRows = 0;

                            var baseFile = $"{baseName}_{chunkIndex:D4}";
                            var path = UniquePath(options.OutputDirectory, baseFile, extension, null);
                            chunkWriter = TableWriterFactory.Create(path, header, writeOptions);
                            createdFiles[$"chunk{chunkIndex}"] = Path.GetFileName(path);
                            report.Outputs.Add(path);
                        }

                        chunkWriter.WriteRow(chunkRow);
                        chunkRows++;
                        report.RowsOut++;
                        var fn = createdFiles[$"chunk{chunkIndex}"];
                        counts.TryGetValue(fn, out var c);
                        counts[fn] = c + 1;
                    }

                    chunkWriter?.Flush();
                    chunkWriter?.Dispose();
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            report.Error($"拆分失败: {ex.Message}");
        }
        finally
        {
            foreach (var w in writers.Values)
            {
                try { w.Flush(); w.Dispose(); }
                catch (Exception ex) { report.Error($"关闭文件失败: {ex.Message}"); }
            }
        }

        foreach (var kv in counts) items.Add(new SplitPlanItem(kv.Key, kv.Value));

        report.Info(options.DryRun
            ? $"dry-run：将生成 {items.Count} 个文件"
            : $"共生成 {items.Count} 个文件");

        return report;
    }

    private static string UniquePath(string dir, string baseFile, string extension, Dictionary<string, string>? created)
    {
        var target = Path.Combine(dir, baseFile + extension);
        var seq = 1;
        while (File.Exists(target) ||
               (created is not null && created.Values.Contains(Path.GetFileName(target))))
        {
            target = Path.Combine(dir, $"{baseFile}_{seq++}{extension}");
        }
        return target;
    }

    private static string Sanitize(string value)
    {
        var chars = value.Trim().Select(c => InvalidChars.Contains(c) || c == ' ' ? '_' : c).ToArray();
        var result = new string(chars);
        if (result.Length > 60) result = result[..60];
        return string.IsNullOrWhiteSpace(result) ? "_empty" : result;
    }
}
