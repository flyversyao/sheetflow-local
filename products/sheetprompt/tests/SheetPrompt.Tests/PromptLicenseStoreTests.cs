using System.Security.Cryptography;
using SheetFlow.Core.Licensing;
using SheetPrompt.Core;

namespace SheetPrompt.Tests;

public sealed class PromptLicenseStoreTests
{
    private static (string PrivatePem, string PublicPem) NewKeyPair()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (ecdsa.ExportPkcs8PrivateKeyPem(), ecdsa.ExportSubjectPublicKeyInfoPem());
    }

    [Fact]
    public void Activate_then_load_roundtrip_with_own_key()
    {
        using var ws = new TempWorkspace();
        var (privatePem, publicPem) = NewKeyPair();
        var info = new LicenseInfo("buyer@example.com", LicenseTier.Pro, new DateOnly(2026, 12, 18), null, "order-1");
        var code = LicenseCodec.Sign(info, privatePem);
        var path = ws.PathOf("license.txt");

        var activated = PromptLicenseStore.Activate(code, path, publicPem);
        Assert.NotNull(activated);
        Assert.Equal(LicenseTier.Pro, activated!.Tier);
        Assert.True(File.Exists(path));

        var loaded = PromptLicenseStore.Load(path, publicPem);
        Assert.NotNull(loaded);
        Assert.Equal("buyer@example.com", loaded!.Email);
        Assert.Equal("order-1", loaded.OrderId);
    }

    [Fact]
    public void Wrong_key_and_garbage_are_rejected_without_writing()
    {
        using var ws = new TempWorkspace();
        var (privatePem, publicPem) = NewKeyPair();
        var (_, otherPublicPem) = NewKeyPair();
        var code = LicenseCodec.Sign(
            new LicenseInfo("buyer@example.com", LicenseTier.Pro, new DateOnly(2026, 1, 1), null, null), privatePem);
        var badPath = ws.PathOf("bad.txt");

        Assert.Null(PromptLicenseStore.Activate(code, badPath, otherPublicPem));
        Assert.False(File.Exists(badPath));
        Assert.Null(PromptLicenseStore.Activate("SFL1.not.a.license", badPath, publicPem));
        Assert.False(File.Exists(badPath));
    }

    [Fact]
    public void Embedded_key_rejects_other_products_license_format_garbage()
    {
        Assert.Null(LicenseCodec.Verify("SFL1.abc.def", PromptLicenseKeys.PublicKeyPem));
        Assert.Contains("BEGIN PUBLIC KEY", PromptLicenseKeys.PublicKeyPem);
    }

    [Fact]
    public void Default_path_honors_environment_variable()
    {
        var old = Environment.GetEnvironmentVariable("SHEETPROMPT_LICENSE_FILE");
        try
        {
            Environment.SetEnvironmentVariable("SHEETPROMPT_LICENSE_FILE", @"C:\temp\custom-license.txt");
            Assert.Equal(@"C:\temp\custom-license.txt", PromptLicenseStore.DefaultPath);
            Environment.SetEnvironmentVariable("SHEETPROMPT_LICENSE_FILE", null);
            Assert.EndsWith(Path.Combine("SheetPrompt", "license.txt"), PromptLicenseStore.DefaultPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SHEETPROMPT_LICENSE_FILE", old);
        }
    }
}
