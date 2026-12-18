using System.Text.RegularExpressions;

namespace SheetPrompt.Core;

/// <summary>提示词模板：把 {{列名}} 替换为当前行的单元格文本。</summary>
public static class PromptTemplate
{
    private static readonly Regex Token = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

    public static IReadOnlyList<string> FindVariables(string template)
    {
        var names = new List<string>();
        foreach (Match m in Token.Matches(template))
        {
            var name = m.Groups[1].Value.Trim();
            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
        }
        return names;
    }

    /// <summary>返回模板中引用了但表头里不存在的列名。</summary>
    public static IReadOnlyList<string> Validate(string template, IReadOnlyList<string> header)
    {
        var missing = new List<string>();
        foreach (var name in FindVariables(template))
        {
            if (!header.Any(h => string.Equals(h.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                missing.Add(name);
        }
        return missing;
    }

    public static string Render(string template, IReadOnlyList<string> header, IReadOnlyList<string> row)
    {
        return Token.Replace(template, m =>
        {
            var name = m.Groups[1].Value.Trim();
            var index = -1;
            for (var i = 0; i < header.Count; i++)
            {
                if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            if (index < 0) throw new ArgumentException($"模板引用了不存在的列: {name}");
            return index < row.Count ? row[index] : string.Empty;
        });
    }
}
