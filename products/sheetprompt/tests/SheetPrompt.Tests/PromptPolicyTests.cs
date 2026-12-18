using SheetFlow.Core.Licensing;
using SheetPrompt.Core;

namespace SheetPrompt.Tests;

public sealed class PromptPolicyTests
{
    [Fact]
    public void Lite_caps_rows_and_concurrency_with_warning()
    {
        var r = PromptPolicy.Resolve(LicenseTier.Lite, 0, 4, false);
        Assert.Null(r.Error);
        Assert.Equal(50, r.MaxRows);
        Assert.Equal(1, r.Concurrency);
        Assert.NotNull(r.Warning);
    }

    [Fact]
    public void Lite_respects_smaller_requested_rows()
    {
        var r = PromptPolicy.Resolve(LicenseTier.Lite, 20, 1, false);
        Assert.Equal(20, r.MaxRows);
        Assert.Null(r.Warning);
    }

    [Fact]
    public void Lite_rejects_resume()
    {
        var r = PromptPolicy.Resolve(LicenseTier.Lite, 0, 1, true);
        Assert.NotNull(r.Error);
    }

    [Fact]
    public void Pro_is_unrestricted()
    {
        var r = PromptPolicy.Resolve(LicenseTier.Pro, 1000, 4, true);
        Assert.Null(r.Error);
        Assert.Null(r.Warning);
        Assert.Equal(1000, r.MaxRows);
        Assert.Equal(4, r.Concurrency);
    }
}
