using System.Text;
using SheetFlow.Core.Csv;
using SheetFlow.Core.Licensing;
using SheetFlow.Core.Merge;
using SheetFlow.Core.Models;
using SheetFlow.Core.Reconcile;
using SheetFlow.Core.Rules;
using SheetFlow.Core.Split;
using SheetFlow.Core.Tables;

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
        var rest = args.Skip(1).ToArray();
        var (flags, positional) = Parse(rest);

        try
        {
            return command switch
            {
                "merge" => Merge(flags, positional),
                "split" => Split(flags),
                "reconcile" => Reconcile(flags),
                "version" => PrintVersion(),
                _ => Unknown(command)
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"执行失败: {ex.Message}");
            return 2;
        }
    }

    private static int Merge(Dictionary<string, string?> flags, List<string> positional)
    {
        var output = Require(flags, "out");
        var license = LoadLicense(flags);
        var tier = license?.Tier ?? LicenseTier.Lite;
        if (tier != LicenseTier.Pro && UsesRule(flags))
        {
            Console.Error.WriteLine(LicensePolicy.CheckRules(tier));
            return 2;
        }
        var rule = LoadRule(flags, "merge");

        var delimiter = flags.ContainsKey("delim")
            ? GetDelimiter(flags)
            : rule is { Delimiter.Length: > 0 } ? rule.Delimiter[0] : ',';
        var addSource = flags.ContainsKey("source-column") || (rule?.AddSourceColumn ?? false);
        var allText = flags.ContainsKey("all-text") || (rule?.AllText ?? false);

        var gate = GateMerge(tier, positional);
        if (gate is not null)
        {
            Console.Error.WriteLine(gate);
            return 2;
        }

        Console.WriteLine($"许可: {LicensePolicy.Describe(license)}");
        var options = new MergeOptions(output, addSource, delimiter, "_source", allText);
        var report = CsvMerger.Merge(positional, options);
        SaveRuleIfRequested(flags,
            new OperationRule("merge", AddSourceColumn: addSource, AllText: allText, Delimiter: delimiter.ToString()),
            report);
        return Print(report);
    }

    private static int Split(Dictionary<string, string?> flags)
    {
        var input = Require(flags, "in");
        var dir = Require(flags, "out");
        var license = LoadLicense(flags);
        var tier = license?.Tier ?? LicenseTier.Lite;
        if (tier != LicenseTier.Pro && UsesRule(flags))
        {
            Console.Error.WriteLine(LicensePolicy.CheckRules(tier));
            return 2;
        }
        var rule = LoadRule(flags, "split");
        if (tier != LicenseTier.Pro)
        {
            var rows = CountRows(new[] { input }, LicensePolicy.LiteMaxRows);
            var gate = LicensePolicy.CheckSplit(tier, rows);
            if (gate is not null)
            {
                Console.Error.WriteLine(gate);
                return 2;
            }
        }

        var by = flags.GetValueOrDefault("by") ?? rule?.ByColumn;
        var maxRows = flags.TryGetValue("max-rows", out var mr) && int.TryParse(mr, out var n) ? n : rule?.MaxRowsPerFile;
        var nameTemplate = flags.GetValueOrDefault("name") ?? rule?.NameTemplate ?? "{name}_{key}";
        var delimiter = flags.ContainsKey("delim")
            ? GetDelimiter(flags)
            : rule is { Delimiter.Length: > 0 } ? rule.Delimiter[0] : ',';
        var format = flags.ContainsKey("format")
            ? GetExtension(flags)
            : rule?.OutputFormat == "xlsx" ? ".xlsx" : ".csv";
        var allText = flags.ContainsKey("all-text") || (rule?.AllText ?? false);

        Console.WriteLine($"许可: {LicensePolicy.Describe(license)}");
        var options = new SplitOptions(
            dir,
            by,
            maxRows,
            nameTemplate,
            flags.ContainsKey("dry-run"),
            delimiter,
            format,
            allText);

        var report = CsvSplitter.Split(input, options, out var plan);
        Console.WriteLine("计划:");
        foreach (var item in plan.Take(50)) Console.WriteLine($"  {item.FileName}  ({item.RowCount} 行)");
        if (plan.Count > 50) Console.WriteLine($"  ... 其余 {plan.Count - 50} 个文件");
        SaveRuleIfRequested(flags,
            new OperationRule("split", ByColumn: by, MaxRowsPerFile: maxRows, NameTemplate: nameTemplate,
                AllText: allText, Delimiter: delimiter.ToString(), OutputFormat: format.TrimStart('.')),
            report);
        return Print(report);
    }

    private static int Reconcile(Dictionary<string, string?> flags)
    {
        var license = LoadLicense(flags);
        var tier = license?.Tier ?? LicenseTier.Lite;
        var gate = LicensePolicy.CheckReconcile(tier);
        if (gate is not null)
        {
            Console.Error.WriteLine(gate);
            return 2;
        }
        var rule = LoadRule(flags, "reconcile");
        var keys = flags.GetValueOrDefault("keys") is { Length: > 0 } rawKeys
            ? rawKeys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : rule?.KeyColumns?.ToArray() ?? Array.Empty<string>();
        if (keys.Length == 0) throw new ArgumentException("缺少参数 --keys（或规则文件中的 KeyColumns）");

        var delimiter = flags.ContainsKey("delim")
            ? GetDelimiter(flags)
            : rule is { Delimiter.Length: > 0 } ? rule.Delimiter[0] : ',';
        var format = flags.ContainsKey("format")
            ? GetExtension(flags)
            : rule?.OutputFormat == "xlsx" ? ".xlsx" : ".csv";
        var allText = flags.ContainsKey("all-text") || (rule?.AllText ?? false);

        var options = new ReconcileOptions(
            Require(flags, "left"),
            Require(flags, "right"),
            keys,
            flags.GetValueOrDefault("out"),
            delimiter,
            format,
            allText);

        var report = CsvReconciler.Reconcile(options, out var counts);
        Console.WriteLine($"仅左表 {counts.OnlyInLeft} 行 | 仅右表 {counts.OnlyInRight} 行 | 变化 {counts.Changed} 处 | 重复键 {counts.DuplicateKeys} | 匹配 {counts.Matched}");
        SaveRuleIfRequested(flags,
            new OperationRule("reconcile", KeyColumns: keys, AllText: allText, Delimiter: delimiter.ToString(),
                OutputFormat: format.TrimStart('.')),
            report);
        return Print(report);
    }

    private static bool UsesRule(Dictionary<string, string?> flags) =>
        flags.ContainsKey("rule") || flags.ContainsKey("save-rule");

    private static OperationRule? LoadRule(Dictionary<string, string?> flags, string expectedKind)
    {
        var path = flags.GetValueOrDefault("rule");
        if (string.IsNullOrWhiteSpace(path)) return null;
        var rule = RuleStore.Load(path);
        if (rule is null) throw new ArgumentException($"规则文件无效: {path}");
        if (!string.Equals(rule.Kind, expectedKind, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"规则类型不匹配: 需要 {expectedKind}，实际 {rule.Kind}");
        return rule;
    }

    private static void SaveRuleIfRequested(Dictionary<string, string?> flags, OperationRule rule, OperationReport report)
    {
        var path = flags.GetValueOrDefault("save-rule");
        if (string.IsNullOrWhiteSpace(path)) return;
        if (report.HasError)
        {
            Console.Error.WriteLine("操作有错误，未保存规则");
            return;
        }
        RuleStore.Save(path, rule);
        Console.WriteLine($"规则已保存: {path}");
    }

    private static LicenseInfo? LoadLicense(Dictionary<string, string?> flags) =>
        LicenseStore.Load(flags.GetValueOrDefault("license"));

    private static string? GateMerge(LicenseTier tier, List<string> files)
    {
        if (tier == LicenseTier.Pro) return null;
        if (files.Count > LicensePolicy.LiteMaxFiles)
            return LicensePolicy.CheckMerge(tier, files.Count, 0);

        var rows = CountRows(files, LicensePolicy.LiteMaxRows);
        return LicensePolicy.CheckMerge(tier, files.Count, rows);
    }

    private static long CountRows(IEnumerable<string> files, long limit)
    {
        long total = 0;
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            try
            {
                using var reader = TableFactory.Open(file);
                while (reader.TryReadRow(out _))
                {
                    total++;
                    if (total > limit) return total;
                }
            }
            catch
            {
                // 交给正式流程报告格式/访问错误
            }
        }
        return total;
    }

    private static char GetDelimiter(Dictionary<string, string?> flags) =>
        flags.GetValueOrDefault("delim") is { Length: > 0 } d ? d[0] : ',';

    private static string GetExtension(Dictionary<string, string?> flags) =>
        string.Equals(flags.GetValueOrDefault("format"), "xlsx", StringComparison.OrdinalIgnoreCase)
            ? ".xlsx"
            : ".csv";

    private static string Require(Dictionary<string, string?> flags, string name)
    {
        if (flags.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)) return value;
        throw new ArgumentException($"缺少参数 --{name}");
    }

    private static int Print(OperationReport report)
    {
        Console.WriteLine(report.ToSummary());
        return report.HasError ? 2 : 0;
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
SheetFlow Local — 本地 CSV 批处理

用法:
  sheetflow merge --out <结果.csv|结果.xlsx> [--source-column] [--all-text] [--delim ,] <文件...>
  sheetflow split --in <源.csv|源.xlsx> --out <目录> (--by <列名> | --max-rows <N>) [--format csv|xlsx] [--dry-run]
  sheetflow reconcile --left <左表> --right <右表> --keys <列1,列2> [--out <目录>] [--format csv|xlsx]

说明:
  - 所有处理在本地完成，不上传任何文件
  - 原文件只读，结果写入新文件，绝不覆盖
  - 输出格式：merge 看 --out 扩展名；split/reconcile 用 --format 指定
  - --all-text：所有单元格按文本写入（保留前导零、避免 Excel 自动改格式）
  - Excel 输入只读第一个工作表；超过单表上限会自动分工作表
  - 许可：未激活时为 Lite（≤3 文件、≤5 万行、不含对账）；--license <文件> 或环境变量 SHEETFLOW_LICENSE_FILE 指定 Pro 许可证
  - 规则（Pro）：--save-rule <file.json> 成功后保存本次参数；--rule <file.json> 复用规则，显式参数优先
""");
    }
}
