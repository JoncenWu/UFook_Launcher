using System.Text;

namespace UFookLauncher.Core.Launch;

/// <summary>将一行命令行参数文本拆分为参数列表的纯函数工具。</summary>
public static class ArgumentLineSplitter
{
    /// <summary>拆分参数文本。</summary>
    /// <param name="commandLine">参数文本；为 <see langword="null"/> 或空白时返回空列表。</param>
    /// <returns>
    /// 按空白字符分隔的参数列表。成对单引号或双引号内的空白保留在同一参数内，引号本身不包含在结果中，
    /// 反斜杠始终按字面处理（便于 Windows 路径），相邻的带引号片段与普通文本会拼接为同一参数。
    /// </returns>
    /// <exception cref="FormatException">单引号或双引号未闭合时抛出。</exception>
    public static IReadOnlyList<string> Split(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return [];
        }

        var result = new List<string>();
        var current = new StringBuilder();
        var hasToken = false;
        var quote = '\0';
        foreach (var ch in commandLine)
        {
            if (quote != '\0')
            {
                if (ch == quote)
                {
                    quote = '\0';
                }
                else
                {
                    current.Append(ch);
                }

                continue;
            }

            if (ch is '"' or '\'')
            {
                quote = ch;
                hasToken = true;
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (hasToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }

                continue;
            }

            current.Append(ch);
            hasToken = true;
        }

        if (quote != '\0')
        {
            throw new FormatException($"参数文本中的引号 {quote} 未闭合。");
        }

        if (hasToken)
        {
            result.Add(current.ToString());
        }

        return result;
    }
}
