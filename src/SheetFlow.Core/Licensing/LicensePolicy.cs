using System.Globalization;

namespace SheetFlow.Core.Licensing;

/// <summary>Lite 版限制与提示；返回 null 表示允许，否则为拒绝原因。</summary>
public static class LicensePolicy
{
    public const int LiteMaxFiles = 3;
    public const int LiteMaxRows = 50_000;

    public static string? CheckMerge(LicenseTier tier, int fileCount, long totalRows)
    {
        if (tier == LicenseTier.Pro) return null;
        if (fileCount > LiteMaxFiles)
            return $"Lite 版每次最多合并 {LiteMaxFiles} 个文件（当前 {fileCount} 个）。升级 Pro 可解除限制。";
        if (totalRows > LiteMaxRows)
            return $"Lite 版每次最多处理 {LiteMaxRows.ToString("N0", CultureInfo.InvariantCulture)} 行（当前 {totalRows.ToString("N0", CultureInfo.InvariantCulture)} 行）。升级 Pro 可解除限制。";
        return null;
    }

    public static string? CheckSplit(LicenseTier tier, long totalRows)
    {
        if (tier == LicenseTier.Pro) return null;
        if (totalRows > LiteMaxRows)
            return $"Lite 版每次最多处理 {LiteMaxRows.ToString("N0", CultureInfo.InvariantCulture)} 行（当前 {totalRows.ToString("N0", CultureInfo.InvariantCulture)} 行）。升级 Pro 可解除限制。";
        return null;
    }

    public static string? CheckReconcile(LicenseTier tier) =>
        tier == LicenseTier.Pro ? null : "对账功能仅 Pro 版提供。升级后可使用按关键列对账。";

    public static string? CheckRules(LicenseTier tier) =>
        tier == LicenseTier.Pro ? null : "保存/复用规则仅 Pro 版提供。升级后可保存规则并在下次直接复用。";

    public static string Describe(LicenseInfo? info) =>
        info is { IsPro: true } ? $"Pro · {info.Email}" : "Lite · 未激活 Pro";
}
