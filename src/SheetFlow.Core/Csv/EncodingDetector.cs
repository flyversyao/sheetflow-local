using System.Text;

namespace SheetFlow.Core.Csv;

/// <summary>
/// 编码检测：优先 BOM，其次 UTF-8 严格校验，最后回退 GB18030。
/// 只读取样本字节，不加载整个文件。
/// </summary>
public static class EncodingDetector
{
    private static bool _providerRegistered;

    public static void EnsureCodePages()
    {
        if (_providerRegistered) return;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _providerRegistered = true;
    }

    public static Encoding Detect(string path, int sampleBytes = 64 * 1024)
    {
        EnsureCodePages();

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var buffer = new byte[(int)Math.Min(sampleBytes, Math.Max(fs.Length, 1))];
        var read = fs.Read(buffer, 0, buffer.Length);
        return Detect(buffer.AsSpan(0, read));
    }

    public static Encoding Detect(ReadOnlySpan<byte> sample)
    {
        EnsureCodePages();

        if (sample.Length >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
            return new UTF8Encoding(true);
        if (sample.Length >= 2 && sample[0] == 0xFF && sample[1] == 0xFE)
            return Encoding.Unicode;
        if (sample.Length >= 2 && sample[0] == 0xFE && sample[1] == 0xFF)
            return Encoding.BigEndianUnicode;

        try
        {
            new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(sample);
            return new UTF8Encoding(false);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding("GB18030");
        }
    }
}
