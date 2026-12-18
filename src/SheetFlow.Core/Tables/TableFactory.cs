namespace SheetFlow.Core.Tables;

public static class TableFactory
{
    private static readonly HashSet<string> ExcelExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".xlsx", ".xlsm", ".xls"
    };

    public static bool IsExcel(string path) =>
        ExcelExtensions.Contains(Path.GetExtension(path));

    /// <summary>按扩展名选择读取器。CSV/TSV 交给流式读取，Excel 交给 ExcelDataReader。</summary>
    public static ITableReader Open(string path, char csvDelimiter = ',')
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"文件不存在: {path}", path);

        return IsExcel(path)
            ? new XlsxTableReader(path)
            : new CsvTableReader(path, csvDelimiter);
    }
}
