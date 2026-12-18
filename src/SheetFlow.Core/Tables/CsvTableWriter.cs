using SheetFlow.Core.Csv;

namespace SheetFlow.Core.Tables;

public sealed class CsvTableWriter : ITableWriter
{
    private readonly CsvWriter _writer;

    public CsvTableWriter(string path, string[] header, char delimiter = ',')
    {
        Path = path;
        _writer = CsvWriter.Create(path, delimiter);
        _writer.WriteRow(header);
    }

    public string Path { get; }

    public long RowsWritten { get; private set; }

    public void WriteRow(IReadOnlyList<string?> values)
    {
        _writer.WriteRow(values);
        RowsWritten++;
    }

    public void Flush() => _writer.Flush();

    public void Dispose() => _writer.Dispose();
}
