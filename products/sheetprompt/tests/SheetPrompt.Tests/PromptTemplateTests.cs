using SheetPrompt.Core;

namespace SheetPrompt.Tests;

public sealed class PromptTemplateTests
{
    private static readonly string[] Header = { "id", "review", "shop" };

    [Fact]
    public void Validate_finds_missing_columns_case_insensitive()
    {
        Assert.Empty(PromptTemplate.Validate("id={{id}} review={{ REVIEW }} shop={{shop}}", Header));
        var missing = PromptTemplate.Validate("{{nope}} and {{id}}", Header);
        Assert.Equal(new[] { "nope" }, missing);
    }

    [Fact]
    public void Render_replaces_tokens_and_pads_short_rows()
    {
        var text = PromptTemplate.Render("id={{id}}|review={{ review }}|shop={{shop}}", Header, new[] { "1", "good" });
        Assert.Equal("id=1|review=good|shop=", text);
    }

    [Fact]
    public void Render_does_not_expand_values()
    {
        var text = PromptTemplate.Render("{{note}}", new[] { "note" }, new[] { "{{id}}" });
        Assert.Equal("{{id}}", text);
    }

    [Fact]
    public void Render_throws_for_unknown_column()
    {
        Assert.Throws<ArgumentException>(() =>
            PromptTemplate.Render("{{missing}}", Header, new[] { "1", "good", "a" }));
    }
}
