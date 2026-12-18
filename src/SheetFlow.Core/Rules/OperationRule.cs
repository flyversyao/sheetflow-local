namespace SheetFlow.Core.Rules;

/// <summary>保存的规则：记录一次操作的参数，下次换文件直接复用。Kind: merge / split / reconcile。</summary>
public sealed record OperationRule(
    string Kind,
    string? ByColumn = null,
    int? MaxRowsPerFile = null,
    string? NameTemplate = null,
    IReadOnlyList<string>? KeyColumns = null,
    bool AddSourceColumn = false,
    bool AllText = false,
    string Delimiter = ",",
    string OutputFormat = "csv");
