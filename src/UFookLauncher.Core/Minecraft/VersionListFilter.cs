namespace UFookLauncher.Core.Minecraft;

/// <summary>版本列表的类型筛选范围。</summary>
public enum VersionTypeSelection
{
    /// <summary>仅正式版（<c>release</c>）。</summary>
    Release,

    /// <summary>仅快照（<c>snapshot</c>）。</summary>
    Snapshot,

    /// <summary>仅旧版 Beta（<c>old_beta</c>）。</summary>
    OldBeta,

    /// <summary>仅旧版 Alpha（<c>old_alpha</c>）。</summary>
    OldAlpha,

    /// <summary>全部类型。</summary>
    All,
}

/// <summary>版本清单条目的纯函数筛选与类型标签推导。</summary>
public static class VersionListFilter
{
    /// <summary>按关键词与类型筛选版本条目，保持输入顺序。</summary>
    /// <param name="entries">待筛选的版本条目。</param>
    /// <param name="searchText">版本号关键词；去除首尾空白后为空表示不过滤，匹配不区分大小写。</param>
    /// <param name="selection">类型筛选范围。</param>
    public static IReadOnlyList<VersionEntry> Filter(
        IReadOnlyList<VersionEntry> entries,
        string? searchText,
        VersionTypeSelection selection)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var keyword = searchText?.Trim() ?? string.Empty;
        var hasKeyword = keyword.Length > 0;
        var result = new List<VersionEntry>(entries.Count);
        foreach (var entry in entries)
        {
            if (!MatchesType(entry, selection))
            {
                continue;
            }

            if (hasKeyword && entry.Id.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            result.Add(entry);
        }

        return result;
    }

    /// <summary>判断版本条目的类型是否属于筛选范围。</summary>
    /// <param name="entry">版本条目。</param>
    /// <param name="selection">类型筛选范围。</param>
    public static bool MatchesType(VersionEntry entry, VersionTypeSelection selection)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return selection switch
        {
            VersionTypeSelection.Release => IsType(entry.Type, "release"),
            VersionTypeSelection.Snapshot => IsType(entry.Type, "snapshot"),
            VersionTypeSelection.OldBeta => IsType(entry.Type, "old_beta"),
            VersionTypeSelection.OldAlpha => IsType(entry.Type, "old_alpha"),
            VersionTypeSelection.All => true,
            _ => false,
        };
    }

    /// <summary>返回版本类型的中文标签；未知取值按原文返回，空值返回“未知类型”。</summary>
    /// <param name="type">版本类型原文（如 <c>release</c>）。</param>
    public static string GetTypeLabel(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return "未知类型";
        }

        if (IsType(type, "release"))
        {
            return "正式版";
        }

        if (IsType(type, "snapshot"))
        {
            return "快照";
        }

        if (IsType(type, "old_beta"))
        {
            return "旧版 Beta";
        }

        if (IsType(type, "old_alpha"))
        {
            return "旧版 Alpha";
        }

        return type;
    }

    private static bool IsType(string? type, string expected) =>
        string.Equals(type, expected, StringComparison.OrdinalIgnoreCase);
}
