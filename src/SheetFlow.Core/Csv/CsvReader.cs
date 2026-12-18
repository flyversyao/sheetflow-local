using System.Text;

namespace SheetFlow.Core.Csv;

/// <summary>
/// 流式 CSV/TSV 读取器：逐行产出字段数组，支持引号包裹、引号内换行、转义双引号。
/// 不把整表读进内存。
/// </summary>
public sealed class CsvReader : IDisposable
{
    private readonly TextReader _reader;
    private readonly char _delimiter;
    private bool _disposed;

    public CsvReader(TextReader reader, char delimiter = ',')
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _delimiter = delimiter;
    }

    /// <summary>打开文件，自动检测编码与分隔符（, ; 制表符）。</summary>
    public static CsvReader Open(string path, char? delimiter = null, Encoding? encoding = null)
    {
        var detected = encoding ?? EncodingDetector.Detect(path);
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024);
        var textReader = new StreamReader(stream, detected, detectEncodingFromByteOrderMarks: true, 64 * 1024);
        var delim = delimiter ?? SniffDelimiter(path, detected);
        return new CsvReader(textReader, delim);
    }

    public static char SniffDelimiter(string path, Encoding encoding)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs, encoding, detectEncodingFromByteOrderMarks: true);
        var firstLine = sr.ReadLine() ?? string.Empty;

        var comma = firstLine.Count(c => c == ',');
        var semi = firstLine.Count(c => c == ';');
        var tab = firstLine.Count(c => c == '\t');

        if (tab > comma && tab > semi) return '\t';
        if (semi > comma) return ';';
        return ',';
    }

    /// <summary>逐行读取，返回 null 表示结束。</summary>
    public string[]? ReadRow()
    {
        var row = new List<string>(16);
        var sb = new StringBuilder(64);
        var inQuotes = false;
        var fieldStarted = false;

        while (true)
        {
            var ch = _reader.Read();
            if (ch < 0)
            {
                if (row.Count == 0 && !fieldStarted && sb.Length == 0) return null;
                row.Add(sb.ToString());
                return row.ToArray();
            }

            var c = (char)ch;

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (_reader.Peek() == '"') { _reader.Read(); sb.Append('"'); }
                    else inQuotes = false;
                }
                else sb.Append(c);
                continue;
            }

            if (c == '"' && sb.Length == 0 && !fieldStarted)
            {
                inQuotes = true;
                fieldStarted = true;
                continue;
            }

            if (c == _delimiter)
            {
                row.Add(sb.ToString());
                sb.Clear();
                fieldStarted = false;
                continue;
            }

            if (c == '\r')
            {
                if (_reader.Peek() == '\n') _reader.Read();
                row.Add(sb.ToString());
                return row.ToArray();
            }

            if (c == '\n')
            {
                row.Add(sb.ToString());
                return row.ToArray();
            }

            sb.Append(c);
            fieldStarted = true;
        }
    }

    public IEnumerable<string[]> ReadAll()
    {
        string[]? row;
        while ((row = ReadRow()) != null) yield return row;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _reader.Dispose();
    }
}
