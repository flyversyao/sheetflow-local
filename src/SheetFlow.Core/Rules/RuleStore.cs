using System.Text.Encodings.Web;
using System.Text.Json;

namespace SheetFlow.Core.Rules;

/// <summary>规则文件读写（JSON，可读可手改）。</summary>
public static class RuleStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string NormalizeKind(string kind) => kind.Trim().ToLowerInvariant();

    private static OperationRule Normalize(OperationRule rule) => rule with
    {
        Kind = NormalizeKind(rule.Kind),
        Delimiter = string.IsNullOrEmpty(rule.Delimiter) ? "," : rule.Delimiter[..1],
        OutputFormat = string.IsNullOrWhiteSpace(rule.OutputFormat)
            ? "csv"
            : rule.OutputFormat.Trim().TrimStart('.').ToLowerInvariant()
    };

    public static void Save(string path, OperationRule rule)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(full, JsonSerializer.Serialize(Normalize(rule), Json));
    }

    /// <summary>文件不存在、JSON 无效或缺少 Kind 时返回 null。</summary>
    public static OperationRule? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var rule = JsonSerializer.Deserialize<OperationRule>(File.ReadAllText(path), Json);
            if (rule is null || string.IsNullOrWhiteSpace(rule.Kind)) return null;
            return Normalize(rule);
        }
        catch
        {
            return null;
        }
    }
}
