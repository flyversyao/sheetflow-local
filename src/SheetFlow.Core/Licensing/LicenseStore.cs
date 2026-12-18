namespace SheetFlow.Core.Licensing;

/// <summary>
/// 许可证读写。优先级：显式路径 &gt; 环境变量 SHEETFLOW_LICENSE_FILE &gt; %APPDATA%\SheetFlow\license.txt
/// </summary>
public static class LicenseStore
{
    public static string DefaultPath
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("SHEETFLOW_LICENSE_FILE");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SheetFlow");
            return Path.Combine(dir, "license.txt");
        }
    }

    public static LicenseInfo? Load(string? path = null)
    {
        var p = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        if (!File.Exists(p)) return null;
        return LicenseCodec.Verify(File.ReadAllText(p), LicenseKeys.PublicKeyPem);
    }

    public static void Save(string code, string? path = null)
    {
        var p = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        var dir = Path.GetDirectoryName(p);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(p, code.Trim());
    }

    /// <summary>验证并保存；无效则返回 null 且不写文件。</summary>
    public static LicenseInfo? Activate(string code, string? path = null)
    {
        var info = LicenseCodec.Verify(code, LicenseKeys.PublicKeyPem);
        if (info is null) return null;
        Save(code, path);
        return info;
    }
}
