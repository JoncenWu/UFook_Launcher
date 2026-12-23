namespace UFookLauncher.Core.Minecraft;

/// <summary>版本相关文件在游戏目录中的相对路径推导与路径安全校验。</summary>
public static class VersionPaths
{
    /// <summary>版本详情 JSON 的相对路径：<c>versions/{id}/{id}.json</c>。</summary>
    /// <param name="versionId">版本号。</param>
    public static string VersionJson(string versionId)
    {
        var segment = ValidateSegment(versionId, nameof(versionId));
        return $"versions/{segment}/{segment}.json";
    }

    /// <summary>客户端 JAR 的相对路径：<c>versions/{id}/{id}.jar</c>。</summary>
    /// <param name="versionId">版本号。</param>
    public static string ClientJar(string versionId)
    {
        var segment = ValidateSegment(versionId, nameof(versionId));
        return $"versions/{segment}/{segment}.jar";
    }

    /// <summary>资源索引 JSON 的相对路径：<c>assets/indexes/{assetIndexId}.json</c>。</summary>
    /// <param name="assetIndexId">资源索引标识。</param>
    public static string AssetIndex(string assetIndexId)
    {
        var segment = ValidateSegment(assetIndexId, nameof(assetIndexId));
        return $"assets/indexes/{segment}.json";
    }

    /// <summary>日志配置文件的相对路径：<c>assets/log_configs/{id}</c>。</summary>
    /// <param name="configId">日志配置文件名（如 <c>client-1.21.2.xml</c>）。</param>
    public static string LogConfig(string configId)
    {
        var segment = ValidateSegment(configId, nameof(configId));
        return $"assets/log_configs/{segment}";
    }

    /// <summary>资源对象的相对路径：<c>assets/objects/{hash 前两位}/{hash}</c>。</summary>
    /// <param name="hash">资源对象的 SHA-1 哈希（40 位十六进制，大小写不敏感，规范化为小写）。</param>
    public static string AssetObject(string hash)
    {
        var normalized = ValidateAssetHash(hash, nameof(hash));
        return $"assets/objects/{normalized[..2]}/{normalized}";
    }

    /// <summary>校验并返回小写的 SHA-1 十六进制资源对象哈希。</summary>
    /// <param name="hash">待校验的哈希文本。</param>
    /// <param name="field">用于错误信息的字段名。</param>
    /// <exception cref="FormatException">哈希为空、长度不为 40 或包含非十六进制字符时抛出。</exception>
    public static string ValidateAssetHash(string? hash, string field)
    {
        if (string.IsNullOrWhiteSpace(hash))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        if (hash.Length != 40)
        {
            throw new FormatException($"字段 {field} 不是有效的 SHA-1 十六进制摘要：'{hash}'。");
        }

        foreach (var character in hash)
        {
            if (!char.IsAsciiHexDigit(character))
            {
                throw new FormatException($"字段 {field} 不是有效的 SHA-1 十六进制摘要：'{hash}'。");
            }
        }

        return hash.ToLowerInvariant();
    }

    /// <summary>库文件的相对路径：<c>libraries/{artifactPath}</c>。</summary>
    /// <param name="artifactPath">库条目给出的相对路径（使用 <c>/</c> 分隔）。</param>
    public static string Library(string artifactPath)
    {
        var relativePath = ValidateRelativePath(artifactPath, nameof(artifactPath));
        return $"libraries/{relativePath}";
    }

    /// <summary>校验并返回单个路径段（版本号、资源索引标识等），禁止分隔符与穿越片段。</summary>
    /// <param name="value">待校验的路径段。</param>
    /// <param name="field">用于错误信息的字段名。</param>
    /// <exception cref="FormatException">值为空或包含路径分隔符、冒号、<c>.</c>、<c>..</c> 时抛出。</exception>
    public static string ValidateSegment(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        if (value is "." or ".."
            || value.Contains('/')
            || value.Contains('\\')
            || value.Contains(':'))
        {
            throw new FormatException($"字段 {field} 不是安全的路径段：'{value}'。");
        }

        return value;
    }

    /// <summary>校验并返回使用 <c>/</c> 分隔的相对路径，拒绝绝对路径、反斜杠、冒号与穿越片段。</summary>
    /// <param name="path">待校验的相对路径。</param>
    /// <param name="field">用于错误信息的字段名。</param>
    /// <exception cref="FormatException">路径为空、为绝对路径或包含危险片段时抛出。</exception>
    public static string ValidateRelativePath(string? path, string field)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        if (path.StartsWith('/') || path.Contains('\\') || path.Contains(':'))
        {
            throw new FormatException($"字段 {field} 不是安全的相对路径：'{path}'。");
        }

        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..")
            {
                throw new FormatException($"字段 {field} 不是安全的相对路径：'{path}'。");
            }
        }

        return path;
    }
}
