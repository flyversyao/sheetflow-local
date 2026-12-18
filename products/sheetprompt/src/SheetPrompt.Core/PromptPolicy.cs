using SheetFlow.Core.Licensing;

namespace SheetPrompt.Core;

public static class PromptPolicy
{
    public const int LiteMaxRows = 50;

    public sealed record Resolution(int MaxRows, int Concurrency, string? Error, string? Warning);

    public static Resolution Resolve(LicenseTier tier, int requestedMaxRows, int concurrency, bool resume)
    {
        if (tier == LicenseTier.Pro)
            return new(requestedMaxRows, Math.Max(1, concurrency), null, null);

        if (resume)
            return new(0, 1, "断点续跑仅 Pro 版提供；升级后可中断后继续。", null);

        var capped = requestedMaxRows <= 0 ? LiteMaxRows : Math.Min(requestedMaxRows, LiteMaxRows);
        string? warning = null;
        if (requestedMaxRows <= 0 || requestedMaxRows > LiteMaxRows)
            warning = $"Lite 版每次最多处理 {LiteMaxRows} 行，超出部分原样保留。";
        if (concurrency > 1)
            warning = (warning is null ? string.Empty : warning + " ") + "Lite 版并发固定为 1。";
        return new(capped, 1, null, warning);
    }
}
