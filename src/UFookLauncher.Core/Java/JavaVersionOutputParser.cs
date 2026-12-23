using System.Text.RegularExpressions;

namespace UFookLauncher.Core.Java;

/// <summary>从 <c>java -version</c> 输出中解析 Java 版本。</summary>
public static class JavaVersionOutputParser
{
    private static readonly Regex QuotedVersionPattern = new(
        "\\bversion\\s+\"(?<version>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex BareVersionPattern = new(
        "\\b(?:openjdk|java)\\s+(?<version>\\d[^\\s]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>尝试从 <c>java -version</c> 输出（stdout 与 stderr 合并文本）解析版本。</summary>
    /// <param name="output">进程输出文本。</param>
    /// <param name="version">解析得到的版本；失败时为 <see langword="null"/>。</param>
    /// <returns>解析成功时为 <see langword="true"/>。</returns>
    public static bool TryParse(string? output, out JavaVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        try
        {
            string? token = null;
            var match = QuotedVersionPattern.Match(output);
            if (match.Success)
            {
                token = match.Groups["version"].Value;
            }
            else
            {
                match = BareVersionPattern.Match(output);
                if (match.Success)
                {
                    token = match.Groups["version"].Value;
                }
            }

            return token is not null && JavaVersion.TryParse(token, out version);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
