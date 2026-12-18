using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SheetFlow.Core.Models;
using SheetFlow.Core.Tables;

namespace SheetPrompt.Core;

/// <summary>
/// 批量执行：读入表格 → 按行渲染模板 → 调模型 → 输出原列 + 结果列/错误列。
/// 完成的行实时写入状态文件（{out}.state.jsonl），取消或崩溃后可用 Resume 续跑；
/// 只有全部完成才原子写出最终文件，取消时不会留下半成品。
/// </summary>
public static class PromptRunner
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int MaxRowsCap = 2_000_000;
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private sealed class StateLine
    {
        public string Type { get; set; } = "";
        public string? InputHash { get; set; }
        public string? TemplateHash { get; set; }
        public int? Index { get; set; }
        public string? Result { get; set; }
        public string? Error { get; set; }
    }

    public static async Task<PromptRunResult> RunAsync(
        PromptRunOptions options,
        IChatCompletionClient? client,
        CancellationToken cancellationToken = default,
        Action<int, int>? progress = null)
    {
        var result = new PromptRunResult();
        var report = result.Report;
        var tempPath = "";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(options.Template)) { report.Error("缺少提示词模板"); return result; }
            if (!File.Exists(options.InputPath)) { report.Error($"输入文件不存在: {options.InputPath}"); return result; }
            if (!options.DryRun)
            {
                if (string.IsNullOrWhiteSpace(options.OutputPath)) { report.Error("缺少输出文件路径"); return result; }
                if (SamePath(options.InputPath, options.OutputPath)) { report.Error("输出文件不能与输入文件相同"); return result; }
                if (client is null) { report.Error("缺少模型客户端"); return result; }
            }

            string[] header;
            var rows = new List<string[]>();
            using (var reader = TableFactory.Open(options.InputPath, options.Delimiter))
            {
                header = reader.Header;
                if (header.Length == 0) { report.Error("输入文件没有表头"); return result; }
                while (reader.TryReadRow(out var row))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    rows.Add(row);
                    if (rows.Count > MaxRowsCap) { report.Error($"输入超过 {MaxRowsCap} 行，请先拆分后再处理"); return result; }
                }
            }
            result.RowsIn = rows.Count;

            var missing = PromptTemplate.Validate(options.Template, header);
            if (missing.Count > 0)
            {
                report.Error("模板引用了不存在的列: " + string.Join(", ", missing));
                return result;
            }

            if (!options.DryRun)
            {
                if (header.Any(h => string.Equals(h.Trim(), options.ResultColumn, StringComparison.OrdinalIgnoreCase)))
                { report.Error($"结果列 \"{options.ResultColumn}\" 与输入表头冲突"); return result; }
                if (header.Any(h => string.Equals(h.Trim(), options.ErrorColumn, StringComparison.OrdinalIgnoreCase)))
                { report.Error($"错误列 \"{options.ErrorColumn}\" 与输入表头冲突"); return result; }
            }

            var limit = options.MaxRows <= 0 ? rows.Count : Math.Min(options.MaxRows, rows.Count);

            if (options.DryRun)
            {
                var shown = 0;
                for (var i = 0; i < limit && shown < 10; i++)
                {
                    if (IsBlank(rows[i])) continue;
                    report.Info($"第 {i + 1} 行: {PromptTemplate.Render(options.Template, header, rows[i])}");
                    shown++;
                }
                if (limit < rows.Count) report.Info($"（仅预览前 {limit} 行）");
                return result;
            }

            var done = new Dictionary<int, (string Result, string? Error)>();
            var statePath = options.OutputPath + ".state.jsonl";
            var meta = new StateLine
            {
                Type = "meta",
                InputHash = Sha256File(options.InputPath),
                TemplateHash = Sha256String(string.Join("\u0001", options.Template, options.SystemPrompt ?? "",
                    options.ResultColumn, options.ErrorColumn))
            };

            if (options.Resume && File.Exists(statePath))
            {
                var (loaded, error) = LoadState(statePath, meta);
                if (error is not null) { report.Error(error); return result; }
                foreach (var kv in loaded!) done[kv.Key] = kv.Value;
                result.Resumed = done.Count;
                report.Info($"续跑：状态文件里已有 {done.Count} 行，将跳过这些行");
            }
            else
            {
                if (File.Exists(statePath)) File.Delete(statePath);
                File.WriteAllText(statePath, JsonSerializer.Serialize(meta, Json) + "\n", Utf8NoBom);
            }

            var pending = new List<int>();
            for (var i = 0; i < limit; i++)
            {
                if (IsBlank(rows[i])) { done[i] = (string.Empty, null); continue; }
                if (done.ContainsKey(i)) continue;
                pending.Add(i);
            }

            var concurrency = Math.Max(1, options.Concurrency);
            using var gate = new SemaphoreSlim(concurrency);
            var stateLock = new object();
            var processed = 0;
            progress?.Invoke(0, pending.Count);

            async Task ProcessAsync(int idx)
            {
                await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    var prompt = PromptTemplate.Render(options.Template, header, rows[idx]);
                    string? value = null;
                    string? lastError = null;
                    for (var attempt = 0; attempt <= Math.Max(0, options.MaxRetries); attempt++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            value = await client!.CompleteAsync(prompt, cancellationToken).ConfigureAwait(false);
                            lastError = null;
                            break;
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            lastError = ex.Message;
                            if (attempt < options.MaxRetries)
                            {
                                var delay = TimeSpan.FromMilliseconds(Math.Min(500 * (1 << attempt), 5000));
                                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                            }
                        }
                    }

                    var resultText = value ?? string.Empty;
                    var errorText = value is null ? Shorten(lastError ?? "未知错误", 300) : null;
                    lock (stateLock)
                    {
                        done[idx] = (resultText, errorText);
                        File.AppendAllText(statePath,
                            JsonSerializer.Serialize(new StateLine { Type = "entry", Index = idx, Result = resultText, Error = errorText }, Json) + "\n",
                            Utf8NoBom);
                    }
                    var p = Interlocked.Increment(ref processed);
                    progress?.Invoke(p, pending.Count);
                }
                finally
                {
                    gate.Release();
                }
            }

            var tasks = pending.Select(ProcessAsync).ToList();
            await Task.WhenAll(tasks).ConfigureAwait(false);

            var outHeader = header.Concat(new[] { options.ResultColumn, options.ErrorColumn }).ToArray();
            var full = Path.GetFullPath(options.OutputPath);
            var dir = Path.GetDirectoryName(full) ?? ".";
            Directory.CreateDirectory(dir);
            tempPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(full) + ".tmp" + Path.GetExtension(full));
            try
            {
                using (var writer = TableWriterFactory.Create(tempPath, outHeader, new TableWriteOptions(options.AllText, options.Delimiter)))
                {
                    var width = header.Length;
                    for (var i = 0; i < rows.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var row = rows[i];
                        var values = new string?[width + 2];
                        for (var c = 0; c < width; c++) values[c] = c < row.Length ? row[c] : string.Empty;
                        var has = done.TryGetValue(i, out var r);
                        values[width] = has ? r.Result : string.Empty;
                        values[width + 1] = has ? r.Error : string.Empty;
                        writer.WriteRow(values);
                    }
                    writer.Flush();
                }
                if (File.Exists(full)) File.Delete(full);
                File.Move(tempPath, full);
                tempPath = "";
                report.Outputs.Add(full);
            }
            catch (OperationCanceledException)
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
                throw;
            }
            catch (Exception ex)
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
                report.Error($"写入输出失败: {ex.Message}");
                return result;
            }

            result.Succeeded = done.Values.Count(v => v.Error is null);
            result.Failed = done.Values.Count(v => v.Error is not null);
            result.Processed = result.Succeeded + result.Failed;
            result.Skipped = Math.Max(0, rows.Count - limit);

            try { File.Delete(statePath); } catch { /* 清理失败不影响结果 */ }

            report.Info($"处理完成：输入 {result.RowsIn} 行，成功 {result.Succeeded} 行，失败 {result.Failed} 行，续跑跳过 {result.Resumed} 行，超出上限原样保留 {result.Skipped} 行");
            if (result.Failed > 0) report.Warn($"有 {result.Failed} 行失败，详见 {options.ErrorColumn} 列");
            return result;
        }
        catch (OperationCanceledException)
        {
            if (tempPath.Length > 0 && File.Exists(tempPath)) File.Delete(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            if (tempPath.Length > 0 && File.Exists(tempPath)) File.Delete(tempPath);
            report.Error($"运行失败: {ex.Message}");
            return result;
        }
    }

    private static (Dictionary<int, (string Result, string? Error)>? Done, string? Error) LoadState(string path, StateLine expected)
    {
        var done = new Dictionary<int, (string Result, string? Error)>();
        try
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0) return (null, "状态文件为空，无法续跑");
            var meta = JsonSerializer.Deserialize<StateLine>(lines[0], Json);
            if (meta is null || meta.Type != "meta") return (null, "状态文件头无效，无法续跑");
            if (meta.InputHash != expected.InputHash)
                return (null, "输入文件已变化，无法续跑；请换输出文件，或删除状态文件后重跑");
            if (meta.TemplateHash != expected.TemplateHash)
                return (null, "模板/结果列设置已变化，无法续跑；请换输出文件，或删除状态文件后重跑");
            for (var i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var entry = JsonSerializer.Deserialize<StateLine>(lines[i], Json);
                if (entry is null || entry.Index is null) return (null, "状态文件损坏，无法续跑");
                done[entry.Index.Value] = (entry.Result ?? string.Empty, entry.Error);
            }
            return (done, null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return (null, "状态文件损坏，无法续跑: " + ex.Message);
        }
    }

    private static bool IsBlank(string[] row) => row.All(string.IsNullOrWhiteSpace);

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static string Shorten(string text, int max)
    {
        var s = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length <= max ? s : s[..max] + "…";
    }

    private static string Sha256File(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string Sha256String(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
