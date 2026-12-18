using System.Globalization;
using System.Text;
using ExcelDataReader;
using SheetFlow.Core.Csv;

namespace SheetFlow.Core.Tables;

/// <summary>
/// 读取 .xlsx / .xlsm / .xls 的**第一个工作表**。
/// 只支持单表：多表文件会在报告里给出警告，避免用户以为整本都读了。
/// </summary>
public sealed class XlsxTableReader : ITableReader
{
    private static bool _providerReady;

    private readonly FileStream _stream;
    private readonly IExcelDataReader _reader;
    private readonly bool _hasHeader;

    public XlsxTableReader(string path, bool firstRowIsHeader = true)
    {
        EncodingDetector.EnsureCodePages();
        if (!_providerReady)
        {
            // ExcelDataReader 解析部分旧格式时需要代码页
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _providerReady = true;
        }

        _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        _reader = ExcelReaderFactory.CreateReader(_stream);

        SheetName = _reader.Name ?? "Sheet1";
        SheetCount = _reader.FieldCount > 0 ? 1 : 0;

        _hasHeader = firstRowIsHeader;

        if (_hasHeader && !_reader.Read())
        {
            Header = Array.Empty<string>();
            SourceName = $"{Path.GetFileName(path)}[{SheetName}]";
            return;
        }

        Header = _hasHeader ? ReadCurrentRow() : Array.Empty<string>();
        SourceName = $"{Path.GetFileName(path)}[{SheetName}]";

        if (!_hasHeader)
        {
            // 无表头模式：把第一行留在缓冲区，由调用方按列号处理
            _pending = ReadCurrentRow();
        }
    }

    private string[]? _pending;

    public string[] Header { get; }

    public string SourceName { get; }

    public string SheetName { get; }

    public int SheetCount { get; }

    public bool TryReadRow(out string[] row)
    {
        if (_pending is not null)
        {
            row = _pending;
            _pending = null;
            return true;
        }

        if (!_reader.Read())
        {
            row = Array.Empty<string>();
            return false;
        }

        row = ReadCurrentRow();
        return true;
    }

    private string[] ReadCurrentRow()
    {
        var count = _reader.FieldCount;
        var row = new string[count];
        for (var i = 0; i < count; i++)
        {
            row[i] = Format(_reader.GetValue(i));
        }
        return row;
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTime dt => dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "TRUE" : "FALSE",
        double d => d.ToString("G15", CultureInfo.InvariantCulture),
        float f => f.ToString("G7", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }
}
