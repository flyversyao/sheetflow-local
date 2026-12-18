namespace SheetFlow.Core.Models;

public enum ReportLevel
{
    Info,
    Warning,
    Error
}

public sealed class ReportEntry
{
    public ReportLevel Level { get; init; }
    public string Message { get; init; } = string.Empty;

    public override string ToString() => $"[{Level}] {Message}";
}

public class OperationReport
{
    public List<ReportEntry> Entries { get; } = new();
    public long RowsIn { get; set; }
    public long RowsOut { get; set; }
    public List<string> Outputs { get; } = new();

    public bool HasError => Entries.Any(e => e.Level == ReportLevel.Error);

    public void Info(string message) => Entries.Add(new ReportEntry { Level = ReportLevel.Info, Message = message });
    public void Warn(string message) => Entries.Add(new ReportEntry { Level = ReportLevel.Warning, Message = message });
    public void Error(string message) => Entries.Add(new ReportEntry { Level = ReportLevel.Error, Message = message });

    public string ToSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"输入行数: {RowsIn}");
        sb.AppendLine($"输出行数: {RowsOut}");
        sb.AppendLine($"输出文件: {Outputs.Count}");
        foreach (var group in Entries.GroupBy(e => e.Level))
        {
            sb.AppendLine($"[{group.Key}] {group.Count()} 条");
            foreach (var e in group.Take(20)) sb.AppendLine("  " + e.Message);
        }
        return sb.ToString();
    }
}
