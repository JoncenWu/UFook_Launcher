namespace UFookLauncher.Core.Configuration;

/// <summary>
/// 游戏目录路径的校验与规范化（纯函数，不访问文件系统）。
/// </summary>
public static class GameDirectoryPath
{
    /// <summary>尝试校验并规范化游戏目录路径。</summary>
    /// <param name="path">待校验的游戏目录路径。</param>
    /// <param name="normalized">校验通过时的规范化绝对路径；失败时为空字符串。</param>
    /// <param name="error">校验失败时的中文原因；成功时为空字符串。</param>
    /// <returns>路径有效且已规范化为绝对路径时返回 <see langword="true"/>。</returns>
    public static bool TryNormalize(string? path, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            error = "游戏目录不能为空。";
            return false;
        }

        var trimmed = path.Trim();
        if (trimmed.IndexOf('\0') >= 0 || trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            error = "游戏目录包含非法字符。";
            return false;
        }

        if (!Path.IsPathFullyQualified(trimmed))
        {
            error = $"游戏目录必须为绝对路径：'{trimmed}'。";
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(trimmed);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = $"游戏目录不是有效路径：{ex.Message}";
            return false;
        }

        normalized = Path.TrimEndingDirectorySeparator(fullPath);
        error = string.Empty;
        return true;
    }

    /// <summary>校验并规范化游戏目录路径。</summary>
    /// <param name="path">待校验的游戏目录路径。</param>
    /// <returns>规范化后的绝对路径。</returns>
    /// <exception cref="FormatException">路径为空、包含非法字符或不是绝对路径时抛出。</exception>
    public static string Normalize(string? path)
    {
        if (!TryNormalize(path, out var normalized, out var error))
        {
            throw new FormatException(error);
        }

        return normalized;
    }
}
