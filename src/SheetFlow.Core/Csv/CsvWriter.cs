using System.Text;

namespace SheetFlow.Core.Csv;

/// <summary>流式 CSV 写出：必要时加引号，统一换行，原子写入由调用方决定临时文件名。</summary>
public sealed class CsvWriter : IDisposable
{
    private readonly TextWriter _writer;
    private readonly char _delimiter;
    private bool _disposed;

    public CsvWriter(TextWriter writer, char delimiter = ',')
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _delimiter = delimiter;
    }

    public static CsvWriter Create(string path, char delimiter = ',', Encoding? encoding = null)
    {
        var enc = encoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024);
        return new CsvWriter(new StreamWriter(stream, enc), delimiter);
    }

    public void WriteRow(IReadOnlyList<string?> values)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0) _writer.Write(_delimiter);
            _writer.Write(Escape(values[i]));
        }
        _writer.Write('\n');
    }

    private string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var needsQuote = value.Contains(_delimiter) || value.Contains('"')
                         || value.Contains('\n') || value.Contains('\r')
                         || value.StartsWith(' ') || value.EndsWith(' ');

        if (!needsQuote) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public void Flush() => _writer.Flush();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _writer.Dispose();
    }
}
