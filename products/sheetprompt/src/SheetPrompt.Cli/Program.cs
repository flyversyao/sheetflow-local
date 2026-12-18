using System.Text;
using SheetFlow.Core.Licensing;
using SheetPrompt.Core;

Console.OutputEncoding = new UTF8Encoding(false);
return Cli.Run(args);

internal static class Cli
{
    public static int Run(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            PrintHelp();
            return args.Length == 0 ? 1 : 0;
        }

        var command = args[0];
        var (flags, _) = Parse(args.Skip(1).ToArray());
        try
        {
            return command switch
            {
                "run" => Run(flags),
                "test" => Test(flags),
                "version" => PrintVersion(),
                _ => Unknown(command)
            };
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("已取消");
            return 130;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"执行失败: {ex.Message}");
            return 2;
        }
    }

    private static int Run(Dictionary<string, string?> flags)
    {
        var input = Require(flags, "in");
        var template = Require(flags, "template");
        var dryRun = flags.ContainsKey("dry-run");
        var maxRows = flags.TryGetValue("max-rows", out var mr) && int.TryParse(mr, out var n) ? n : 0;
        var concurrency = flags.TryGetValue("concurrency", out var cs) && int.TryParse(cs, out var c) ? c : 1;
        var retries = flags.TryGetValue("retries", out var rs) && int.TryParse(rs, out var r) ? r : 2;
        var resume = flags.ContainsKey("resume");
        var license = PromptLicenseStore.Load(flags.GetValueOrDefault("license"));
        var tier = license?.Tier ?? LicenseTier.Lite;

        if (!dryRun)
        {
            var policy = PromptPolicy.Resolve(tier, maxRows, concurrency, resume);
            if (policy.Error is not null)
            {
                Console.Error.WriteLine(policy.Error);
                return 2;
            }
            if (policy.Warning is not null) Console.Error.WriteLine("提示: " + policy.Warning);
            maxRows = policy.MaxRows;
            concurrency = policy.Concurrency;
        }

        Console.WriteLine($"许可: {LicensePolicy.Describe(license)}");
        var baseUrl = flags.GetValueOrDefault("base-url") ?? "";
        var model = flags.GetValueOrDefault("model") ?? "";
        var output = flags.GetValueOrDefault("out") ?? "";
        if (!dryRun)
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) throw new ArgumentException("缺少参数 --base-url");
            if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("缺少参数 --model");
            if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("缺少参数 --out");
        }

        var options = new PromptRunOptions(
            input,
            output,
            template,
            flags.GetValueOrDefault("system"),
            maxRows,
            concurrency,
            retries,
            GetDelimiter(flags),
            flags.ContainsKey("all-text"),
            resume,
            dryRun);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        IChatCompletionClient? client = null;
        if (!dryRun)
            client = new OpenAiCompatibleClient(http, baseUrl, model, GetApiKey(flags), flags.GetValueOrDefault("system"));

        var result = PromptRunner.RunAsync(options, client).GetAwaiter().GetResult();
        foreach (var entry in result.Report.Entries) Console.WriteLine($"[{entry.Level}] {entry.Message}");
        if (!dryRun)
            Console.WriteLine($"统计: 输入 {result.RowsIn} 行 | 成功 {result.Succeeded} | 失败 {result.Failed} | 续跑跳过 {result.Resumed} | 超限保留 {result.Skipped}");
        return result.Report.HasError ? 2 : 0;
    }

    private static int Test(Dictionary<string, string?> flags)
    {
        var baseUrl = Require(flags, "base-url");
        var model = Require(flags, "model");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var client = new OpenAiCompatibleClient(http, baseUrl, model, GetApiKey(flags), flags.GetValueOrDefault("system"));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var reply = client.CompleteAsync("Reply with the single word: OK").GetAwaiter().GetResult();
        sw.Stop();
        Console.WriteLine($"连接成功 ({sw.ElapsedMilliseconds} ms)，模型回复: {reply}");
        return 0;
    }

    private static string? GetApiKey(Dictionary<string, string?> flags)
    {
        var key = flags.GetValueOrDefault("api-key");
        if (!string.IsNullOrWhiteSpace(key)) return key;
        return Environment.GetEnvironmentVariable("SHEETPROMPT_API_KEY");
    }

    private static char GetDelimiter(Dictionary<string, string?> flags) =>
        flags.GetValueOrDefault("delim") is { Length: > 0 } d ? d[0] : ',';

    private static string Require(Dictionary<string, string?> flags, string name)
    {
        if (flags.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)) return value;
        throw new ArgumentException($"缺少参数 --{name}");
    }

    private static int PrintVersion()
    {
        var informational = typeof(Cli).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion;
        Console.WriteLine(informational ?? typeof(Cli).Assembly.GetName().Version?.ToString() ?? "0.0.0");
        return 0;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"未知命令: {command}");
        PrintHelp();
        return 1;
    }

    private static (Dictionary<string, string?>, List<string>) Parse(string[] args)
    {
        var flags = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (!a.StartsWith("--"))
            {
                positional.Add(a);
                continue;
            }
            var name = a[2..];
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
            {
                flags[name] = args[++i];
            }
            else
            {
                flags[name] = null;
            }
        }
        return (flags, positional);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
SheetPrompt Local — 本地 LLM 批量处理 CSV/XLSX（原型）

用法:
  sheetprompt run --in <orders.csv|orders.xlsx> --out <out.csv|out.xlsx> --template "<模板>" --base-url <URL> --model <模型> [--system "..."] [--api-key <key>] [--max-rows N] [--concurrency N] [--retries N] [--resume] [--all-text] [--delim ,] [--license <文件>]
  sheetprompt run --in <文件> --template "<模板>" --dry-run [--max-rows 3]
  sheetprompt test --base-url <URL> --model <模型> [--api-key <key>]
  sheetprompt version

说明:
  - 模板用 {{列名}} 引用当前行；例如 "把这条评价分为正面/负面: {{review}}"
  - Base URL 是 OpenAI 兼容前缀，如 http://localhost:11434/v1；会自动追加 /chat/completions
  - 输出 = 原列 + ai_result + ai_error；不覆盖输入；取消时不写半成品
  - 断点续跑：状态文件为 <out>.state.jsonl；仅 Pro
  - Lite：每次最多 50 行、并发固定为 1；Pro：不限，可续跑
  - 许可：--license <文件> 或环境变量 SHEETPROMPT_LICENSE_FILE（默认 %APPDATA%\SheetPrompt\license.txt）；与 SheetFlow 许可证不通用
  - API Key 可用 --api-key 或环境变量 SHEETPROMPT_API_KEY（不会打印）
""");
    }
}
