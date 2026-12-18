using SheetFlow.Core.Licensing;
using SheetFlow.Core.Rules;
using Xunit;

namespace SheetFlow.Tests;

public sealed class RuleTests
{
    private static string TempFile(string name)
    {
        var dir = Path.Combine(Path.GetTempPath(), "sheetflow-rule-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, name);
    }

    [Fact]
    public void Save_and_load_roundtrip()
    {
        var path = TempFile("split.json");
        try
        {
            var rule = new OperationRule("split", ByColumn: "shop", MaxRowsPerFile: 500, NameTemplate: "{name}_{key}",
                AllText: true, Delimiter: ";", OutputFormat: ".XLSX");
            RuleStore.Save(path, rule);

            var loaded = RuleStore.Load(path);

            Assert.NotNull(loaded);
            Assert.Equal("split", loaded!.Kind);
            Assert.Equal("shop", loaded.ByColumn);
            Assert.Equal(500, loaded.MaxRowsPerFile);
            Assert.Equal("{name}_{key}", loaded.NameTemplate);
            Assert.True(loaded.AllText);
            Assert.Equal(";", loaded.Delimiter);
            Assert.Equal("xlsx", loaded.OutputFormat);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Fact]
    public void Reconcile_rule_keeps_key_columns()
    {
        var path = TempFile("recon.json");
        try
        {
            RuleStore.Save(path, new OperationRule("reconcile", KeyColumns: new[] { "order_id", "shop" }, OutputFormat: "csv"));
            var loaded = RuleStore.Load(path);
            Assert.NotNull(loaded);
            Assert.Equal(new[] { "order_id", "shop" }, loaded!.KeyColumns);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Fact]
    public void Invalid_or_missing_rule_returns_null()
    {
        var path = TempFile("bad.json");
        try
        {
            Assert.Null(RuleStore.Load(Path.Combine(Path.GetDirectoryName(path)!, "missing.json")));
            File.WriteAllText(path, "{not json");
            Assert.Null(RuleStore.Load(path));
            File.WriteAllText(path, "{}");
            Assert.Null(RuleStore.Load(path));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Fact]
    public void Rules_are_pro_only()
    {
        Assert.NotNull(LicensePolicy.CheckRules(LicenseTier.Lite));
        Assert.Null(LicensePolicy.CheckRules(LicenseTier.Pro));
    }
}
