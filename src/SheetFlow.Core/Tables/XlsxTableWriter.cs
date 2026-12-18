using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace SheetFlow.Core.Tables;

/// <summary>
/// XLSX 输出。两个刻意设计：
/// 1. 超过单表行数上限时自动开新工作表，而不是截断或报错；
/// 2. 数字与日期按"保守规则"识别——带前导零、超长数字一律按文本写，
///    避免把订单号 00123 写成 123，或把 20261216 写成一串数字日期。
/// </summary>
public sealed partial class XlsxTableWriter : ITableWriter
{
    /// <summary>Excel 单表最大行数 1,048,576，减去表头一行。</summary>
    public const int MaxDataRowsPerSheet = 1_048_575;

    private readonly XLWorkbook _workbook = new();
    private readonly string[] _header;
    private readonly bool _allText;
    private IXLWorksheet _sheet;
    private int _sheetNo = 1;
    private int _rowInSheet = 1; // 表头占第 1 行

    public XlsxTableWriter(string path, string[] header, bool allText = false)
    {
        Path = path;
        _header = header;
        _allText = allText;
        _sheet = _workbook.Worksheets.Add(SheetName(1));
        WriteHeader();
    }

    public string Path { get; }

    public long RowsWritten { get; private set; }

    public int SheetCount => _sheetNo;

    public void WriteRow(IReadOnlyList<string?> values)
    {
        if (_rowInSheet >= MaxDataRowsPerSheet + 1)
        {
            _sheetNo++;
            _sheet = _workbook.Worksheets.Add(SheetName(_sheetNo));
            WriteHeader();
        }

        _rowInSheet++;
        for (var c = 0; c < values.Count; c++)
        {
            SetCell(_sheet.Cell(_rowInSheet, c + 1), values[c]);
        }
        RowsWritten++;
    }

    private void WriteHeader()
    {
        for (var c = 0; c < _header.Length; c++)
        {
            _sheet.Cell(1, c + 1).Value = _header[c];
            _sheet.Cell(1, c + 1).Style.Font.Bold = true;
        }
        _sheet.SheetView.FreezeRows(1);
        _rowInSheet = 1;
    }

    private void SetCell(IXLCell cell, string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return;

        if (_allText)
        {
            cell.Value = raw;
            cell.Style.NumberFormat.Format = "@";
            return;
        }

        if (TryNumber(raw, out var number))
        {
            cell.Value = number;
            return;
        }

        if (DateTime.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            cell.Value = date;
            cell.Style.DateFormat.Format = "yyyy-mm-dd";
            return;
        }

        cell.Value = raw;
    }

    /// <summary>只接受"看起来就该是数字"的值：无前导零、无千分位、位数在安全范围内。</summary>
    private static bool TryNumber(string raw, out double value)
    {
        value = 0;
        if (!NumberPattern().IsMatch(raw)) return false;
        return double.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value);
    }

    [GeneratedRegex(@"^-?(0|[1-9]\d{0,14})(\.\d{1,6})?$")]
    private static partial Regex NumberPattern();

    private static string SheetName(int index) => index == 1 ? "Sheet1" : $"Sheet{index}";

    public void Flush()
    {
        // ClosedXML 在 SaveAs 时统一落盘，这里无操作。
    }

    public void Dispose()
    {
        try
        {
            _workbook.SaveAs(Path);
        }
        catch (IOException ex)
        {
            throw new IOException($"写入失败，文件可能正被 Excel 打开：{Path}", ex);
        }
        finally
        {
            _workbook.Dispose();
        }
    }
}
