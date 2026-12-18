using System.Security.Cryptography;
using SheetFlow.Core.Licensing;
using Xunit;

namespace SheetFlow.Tests;

public sealed class LicenseTests
{
    private static (string PrivatePem, string PublicPem) NewKeys()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (ecdsa.ExportPkcs8PrivateKeyPem(), ecdsa.ExportSubjectPublicKeyInfoPem());
    }

    private static LicenseInfo Sample() =>
        new("buyer@example.com", LicenseTier.Pro, new DateOnly(2026, 12, 18), new DateOnly(2027, 12, 18), "order-1");

    [Fact]
    public void Sign_and_verify_roundtrip()
    {
        var (priv, pub) = NewKeys();
        var code = LicenseCodec.Sign(Sample(), priv);

        var verified = LicenseCodec.Verify(code, pub);

        Assert.NotNull(verified);
        Assert.Equal("buyer@example.com", verified!.Email);
        Assert.Equal(LicenseTier.Pro, verified.Tier);
        Assert.Equal(new DateOnly(2026, 12, 18), verified.IssuedOn);
        Assert.Equal(new DateOnly(2027, 12, 18), verified.UpdatesUntil);
        Assert.Equal("order-1", verified.OrderId);
        Assert.True(verified.IsPro);
    }

    [Fact]
    public void Tampered_or_garbage_code_is_rejected()
    {
        var (priv, pub) = NewKeys();
        var code = LicenseCodec.Sign(Sample(), priv);
        var parts = code.Split('.');

        Assert.Null(LicenseCodec.Verify(parts[0] + "." + parts[1] + "x." + parts[2], pub));
        // 篡改签名中间一个字符
        var sig = parts[2];
        var flip = sig[5] == 'A' ? 'B' : 'A';
        var tamperedSig = sig[..5] + flip + sig[6..];
        Assert.Null(LicenseCodec.Verify(parts[0] + "." + parts[1] + "." + tamperedSig, pub));
        Assert.Null(LicenseCodec.Verify("not-a-license", pub));
        Assert.Null(LicenseCodec.Verify("", pub));
        Assert.Null(LicenseCodec.Verify(null, pub));
    }

    [Fact]
    public void Code_signed_by_other_key_is_rejected()
    {
        var (priv, _) = NewKeys();
        var (_, otherPub) = NewKeys();
        var code = LicenseCodec.Sign(Sample(), priv);

        Assert.Null(LicenseCodec.Verify(code, otherPub));
    }

    [Fact]
    public void Lite_policy_limits()
    {
        Assert.Null(LicensePolicy.CheckMerge(LicenseTier.Lite, 3, 50_000));
        Assert.NotNull(LicensePolicy.CheckMerge(LicenseTier.Lite, 4, 10));
        Assert.NotNull(LicensePolicy.CheckMerge(LicenseTier.Lite, 1, 50_001));
        Assert.Null(LicensePolicy.CheckSplit(LicenseTier.Lite, 50_000));
        Assert.NotNull(LicensePolicy.CheckSplit(LicenseTier.Lite, 50_001));
        Assert.NotNull(LicensePolicy.CheckReconcile(LicenseTier.Lite));
    }

    [Fact]
    public void Pro_policy_has_no_limits()
    {
        Assert.Null(LicensePolicy.CheckMerge(LicenseTier.Pro, 100, 5_000_000));
        Assert.Null(LicensePolicy.CheckSplit(LicenseTier.Pro, 5_000_000));
        Assert.Null(LicensePolicy.CheckReconcile(LicenseTier.Pro));
    }

    [Fact]
    public void Store_returns_null_when_file_missing_or_invalid()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sheetflow-license-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Null(LicenseStore.Load(Path.Combine(dir, "missing.txt")));

            var bad = Path.Combine(dir, "bad.txt");
            File.WriteAllText(bad, "garbage");
            Assert.Null(LicenseStore.Load(bad));
            Assert.Null(LicenseStore.Activate("garbage", Path.Combine(dir, "out.txt")));
            Assert.False(File.Exists(Path.Combine(dir, "out.txt")));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Embedded_public_key_is_valid_pem()
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(LicenseKeys.PublicKeyPem);
        Assert.Equal(256, ecdsa.KeySize);
    }
}
