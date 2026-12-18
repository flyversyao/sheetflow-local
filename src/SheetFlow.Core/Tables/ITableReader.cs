namespace SheetFlow.Core.Tables;

/// <summary>统一的表读取抽象：CSV 与 Excel 走同一套调用。</summary>
public interface ITableReader : IDisposable
{
    /// <summary>表头（已去除首尾空白）。</summary>
    string[] Header { get; }

    /// <summary>来源显示名，用于报告（文件名或 文件名[工作表]）。</summary>
    string SourceName { get; }

    /// <summary>读取下一行数据；返回 false 表示结束。</summary>
    bool TryReadRow(out string[] row);
}
