using SheetFlow.Core.Csv;

namespace SheetFlow.Core.Tables;

public sealed class CsvTableReader : ITableReader
{
    private readonly CsvReader _reader;

    public CsvTableReader(string path, char delimiter = ',')
    {
        _reader = CsvReader.Open(path, delimiter);
        SourceName = Path.GetFileName(path);
        Header = _reader.ReadRow() ?? Array.Empty<string>();
    }

    public string[] Header { get; }

    public string SourceName { get; }

    public bool TryReadRow(out string[] row)
    {
        var value = _reader.ReadRow();
        if (value is null)
        {
            row = Array.Empty<string>();
            return false;
        }

        row = value;
        return true;
    }

    public void Dispose() => _reader.Dispose();
}
