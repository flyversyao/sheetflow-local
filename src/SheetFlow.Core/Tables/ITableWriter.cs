namespace SheetFlow.Core.Tables;

/// <summary>统一表输出抽象：CSV 与 XLSX 走同一套调用。</summary>
public interface ITableWriter : IDisposable
{
    string Path { get; }
    long RowsWritten { get; }
    void WriteRow(IReadOnlyList<string?> values);
    void Flush();
}

public sealed record TableWriteOptions(bool AllText = false, char CsvDelimiter = ',');
