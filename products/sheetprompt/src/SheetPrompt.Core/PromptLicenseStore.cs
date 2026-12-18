using SheetFlow.Core.Licensing;

namespace SheetPrompt.Core;

/// <summary>
/// SheetPrompt 许可证读写（独立密钥，与 SheetFlow 不互通）。
/// 路径优先级：显式路径 &gt; 环境变量 SHEETPROMPT_LICENSE_FILE &gt; %APPDATA%\SheetPrompt\license.txt
/// </summary>
public static class PromptLicenseStore
{
    public static string DefaultPath
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("SHEETPROMPT_LICENSE_FILE");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SheetPrompt");
            return Path.Combine(dir, "license.txt");
        }
    }

    public static LicenseInfo? Load(string? path = null) => Load(path, PromptLicenseKeys.PublicKeyPem);

    public static LicenseInfo? Load(string? path, string publicKeyPem)
    {
        var p = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        if (!File.Exists(p)) return null;
        return LicenseCodec.Verify(File.ReadAllText(p), publicKeyPem);
    }

    public static void Save(string code, string? path = null)
    {
        var p = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        var dir = Path.GetDirectoryName(p);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(p, code.Trim());
    }

    /// <summary>验证并保存；无效则返回 null 且不写文件。</summary>
    public static LicenseInfo? Activate(string code, string? path = null) =>
        Activate(code, path, PromptLicenseKeys.PublicKeyPem);

    public static LicenseInfo? Activate(string code, string? path, string publicKeyPem)
    {
        var info = LicenseCodec.Verify(code, publicKeyPem);
        if (info is null) return null;
        Save(code, path);
        return info;
    }
}
