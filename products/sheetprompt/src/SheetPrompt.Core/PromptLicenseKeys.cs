namespace SheetPrompt.Core;

/// <summary>SheetPrompt 内置公钥（与 SheetFlow 的密钥相互独立）。私钥不入库，仅发证工具在受控环境使用。</summary>
public static class PromptLicenseKeys
{
    public const string PublicKeyPem = """
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE4YAmnYul//w+Et8AyyrLthb71nwK
DalTKtIO89qqLKBb8IHVnSnHalgjO8f1DCrVJl5VJfLaKJvZLJf8jP7DRA==
-----END PUBLIC KEY-----
""";
}
