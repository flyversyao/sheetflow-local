namespace SheetPrompt.Core;

public sealed record PromptRunOptions(
    string InputPath,
    string OutputPath = "",
    string Template = "",
    string? SystemPrompt = null,
    int MaxRows = 0,
    int Concurrency = 1,
    int MaxRetries = 2,
    char Delimiter = ',',
    bool AllText = false,
    bool Resume = false,
    bool DryRun = false,
    string ResultColumn = "ai_result",
    string ErrorColumn = "ai_error");

public sealed class PromptRunResult
{
    public SheetFlow.Core.Models.OperationReport Report { get; } = new();
    public int RowsIn { get; internal set; }
    public int Processed { get; internal set; }
    public int Succeeded { get; internal set; }
    public int Failed { get; internal set; }
    public int Skipped { get; internal set; }
    public int Resumed { get; internal set; }
}
