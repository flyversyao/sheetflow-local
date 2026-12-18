namespace SheetFlow.Core.Tables;

public static class TableWriterFactory
{
    public static ITableWriter Create(string path, string[] header, TableWriteOptions? options = null)
    {
        var o = options ?? new TableWriteOptions();

        var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        return TableFactory.IsExcel(path)
            ? new XlsxTableWriter(path, header, o.AllText)
            : new CsvTableWriter(path, header, o.CsvDelimiter);
    }
}
