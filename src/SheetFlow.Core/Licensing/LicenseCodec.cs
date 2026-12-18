using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SheetFlow.Core.Licensing;

/// <summary>
/// 离线许可证编解码。
/// 格式：SFL1.&lt;base64url(payload json)&gt;.&lt;base64url(ECDSA P-256 SHA-256 签名)&gt;
/// 只验证签名与字段，不联网。
/// </summary>
public static class LicenseCodec
{
    private const string Prefix = "SFL1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Sign(LicenseInfo info, string privateKeyPem)
    {
        var payload = new LicensePayload(
            info.Email,
            info.Tier.ToString(),
            info.IssuedOn.ToString("yyyy-MM-dd"),
            info.UpdatesUntil?.ToString("yyyy-MM-dd"),
            info.OrderId);

        var body = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload, Json));
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(privateKeyPem);
        var signature = ecdsa.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{Prefix}.{body}.{Base64UrlEncode(signature)}";
    }

    public static LicenseInfo? Verify(string? code, string publicKeyPem)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var parts = code.Trim().Split('.');
            if (parts.Length != 3 || parts[0] != Prefix) return null;

            var body = parts[1];
            var signature = Base64UrlDecode(parts[2]);

            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);
            if (!ecdsa.VerifyData(Encoding.ASCII.GetBytes(body), signature, HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            {
                return null;
            }

            var payload = JsonSerializer.Deserialize<LicensePayload>(Base64UrlDecode(body), Json);
            if (payload is null) return null;
            if (!Enum.TryParse<LicenseTier>(payload.Tier, true, out var tier)) return null;
            if (!DateOnly.TryParse(payload.IssuedOn, out var issued)) return null;

            DateOnly? until = null;
            if (!string.IsNullOrWhiteSpace(payload.UpdatesUntil))
            {
                if (!DateOnly.TryParse(payload.UpdatesUntil, out var parsed)) return null;
                until = parsed;
            }

            return new LicenseInfo(payload.Email, tier, issued, until, payload.OrderId);
        }
        catch
        {
            return null;
        }
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }
        return Convert.FromBase64String(s);
    }
}
