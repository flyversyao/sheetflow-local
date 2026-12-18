namespace SheetFlow.Core.Licensing;

public enum LicenseTier
{
    Lite = 0,
    Pro = 1
}

/// <summary>许可信息。UpdatesUntil 表示可获取更新的截止日（不阻止继续使用旧版本）。</summary>
public sealed record LicenseInfo(
    string Email,
    LicenseTier Tier,
    DateOnly IssuedOn,
    DateOnly? UpdatesUntil,
    string? OrderId)
{
    public bool IsPro => Tier == LicenseTier.Pro;
}

public sealed record LicensePayload(
    string Email,
    string Tier,
    string IssuedOn,
    string? UpdatesUntil,
    string? OrderId);
