using System.Security.Cryptography;
using System.Text;
using SheetFlow.Core.Licensing;

Console.OutputEncoding = new UTF8Encoding(false);

// SheetPrompt 离线许可证签发工具（独立密钥；与 SheetFlow 不共用）。
//   licensegen init-keys [--private <path>] [--public <path>]
//   licensegen issue --email a@b.com --order 12345 [--tier Pro] [--until 2027-12-31]
//                    [--key <path>] [--out license.txt]

var command = args.Length > 0 ? args[0] : string.Empty;
var flags = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
for (var i = 1; i < args.Length; i++)
{
    if (!args[i].StartsWith("--")) continue;
    var name = args[i][2..];
    flags[name] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : null;
}

var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
var defaultPrivate = Path.Combine(appData, "SheetPrompt", "license-private-key.pem");

if (command == "init-keys")
{
    using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var privatePath = flags.GetValueOrDefault("private") ?? defaultPrivate;
    var publicPath = flags.GetValueOrDefault("public") ?? "prompt-license-public.pem";

    var dir = Path.GetDirectoryName(Path.GetFullPath(privatePath));
    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

    File.WriteAllText(privatePath, ecdsa.ExportPkcs8PrivateKeyPem());
    File.WriteAllText(publicPath, ecdsa.ExportSubjectPublicKeyInfoPem());
    Console.WriteLine($"私钥已写入: {privatePath}（不要提交、不要外传；请离线备份）");
    Console.WriteLine($"公钥已写入: {publicPath}（嵌入 PromptLicenseKeys.cs）");
    return 0;
}

if (command == "issue")
{
    var email = flags.GetValueOrDefault("email");
    if (string.IsNullOrWhiteSpace(email))
    {
        Console.Error.WriteLine("缺少 --email");
        return 1;
    }

    var tier = Enum.TryParse<LicenseTier>(flags.GetValueOrDefault("tier") ?? "Pro", true, out var parsed)
        ? parsed
        : LicenseTier.Pro;

    DateOnly? until = null;
    if (flags.GetValueOrDefault("until") is { Length: > 0 } untilText)
    {
        if (!DateOnly.TryParse(untilText, out var parsedUntil))
        {
            Console.Error.WriteLine("--until 日期格式应为 yyyy-MM-dd");
            return 1;
        }
        until = parsedUntil;
    }

    var keyPath = flags.GetValueOrDefault("key") ?? defaultPrivate;
    if (!File.Exists(keyPath))
    {
        Console.Error.WriteLine($"私钥文件不存在: {keyPath}");
        return 1;
    }

    var info = new LicenseInfo(email.Trim(), tier, DateOnly.FromDateTime(DateTime.Now), until,
        flags.GetValueOrDefault("order"));
    var code = LicenseCodec.Sign(info, File.ReadAllText(keyPath));

    if (flags.GetValueOrDefault("out") is { Length: > 0 } outPath)
    {
        File.WriteAllText(outPath, code);
        Console.WriteLine($"许可证已写入: {outPath}");
    }
    else
    {
        Console.WriteLine(code);
    }
    return 0;
}

Console.WriteLine("""
用法:
  licensegen init-keys [--private <path>] [--public <path>]
  licensegen issue --email <邮箱> [--order <订单号>] [--tier Pro] [--until yyyy-MM-dd]
                   [--key <path>] [--out license.txt]
""");
return 1;
