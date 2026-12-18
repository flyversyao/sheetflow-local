namespace SheetFlow.Core.Licensing;

/// <summary>内置公钥。私钥不入库，仅由发证工具在受控环境使用。</summary>
public static class LicenseKeys
{
    public const string PublicKeyPem = """
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEqcIUaGAGOz6gwMroFM3H24sH44mH
y+BPvNLrS/V+k+uZJAutO94t+AegsV92u3AT/Fl0b/WAB+KWvnSIuW+oLA==
-----END PUBLIC KEY-----
""";
}
