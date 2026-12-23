namespace UFookLauncher.Core.Minecraft;

/// <summary>下载计划项的类型。</summary>
public enum DownloadKind
{
    /// <summary>版本详情 JSON。</summary>
    VersionJson,

    /// <summary>客户端 JAR。</summary>
    Client,

    /// <summary>当前平台适用的库文件。</summary>
    Library,

    /// <summary>旧版格式中按平台选择的 natives 分类器 JAR。</summary>
    Native,

    /// <summary>资源索引 JSON。</summary>
    AssetIndex,

    /// <summary>日志配置文件。</summary>
    LogConfig,

    /// <summary>资源索引引用的资源对象（<c>assets/objects/{前两位}/{hash}</c>）。</summary>
    AssetObject,
}

/// <summary>下载计划中的单个文件。</summary>
/// <param name="Kind">文件类型。</param>
/// <param name="RelativePath">相对于游戏目录的路径（使用 <c>/</c> 分隔）。</param>
/// <param name="Url">下载地址。</param>
/// <param name="Sha1">期望的 SHA-1 十六进制摘要。</param>
/// <param name="Size">期望的字节数；未知时为 <see langword="null"/>（如版本清单未提供版本 JSON 尺寸）。</param>
public sealed record DownloadItem(DownloadKind Kind, string RelativePath, Uri Url, string Sha1, long? Size);

/// <summary>某个版本在当前平台上的完整下载计划。</summary>
/// <param name="VersionId">版本号。</param>
/// <param name="Items">按下载顺序排列且相对路径唯一的计划项。</param>
public sealed record DownloadPlan(string VersionId, IReadOnlyList<DownloadItem> Items);

/// <summary>根据版本条目与版本详情构建下载计划的纯函数入口。</summary>
public static class DownloadPlanBuilder
{
    /// <summary>构建下载计划。</summary>
    /// <param name="version">版本清单中的条目（提供版本 JSON 地址与哈希）。</param>
    /// <param name="metadata">解析后的版本详情。</param>
    /// <param name="platform">目标平台信息。</param>
    /// <returns>下载计划，顺序为版本详情、客户端、资源索引，随后是清单顺序的库文件与 natives。</returns>
    /// <exception cref="FormatException">
    /// 版本条目与版本详情的 id 不一致、版本号或路径不安全、库条目缺少构件路径时抛出。
    /// </exception>
    public static DownloadPlan Build(VersionEntry version, VersionMetadata metadata, PlatformInfo platform)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(platform);

        if (!string.Equals(version.Id, metadata.Id, StringComparison.Ordinal))
        {
            throw new FormatException($"版本详情 id '{metadata.Id}' 与所选版本 '{version.Id}' 不一致。");
        }

        var items = new List<DownloadItem>();
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);

        void Add(DownloadItem item)
        {
            if (seenPaths.Add(item.RelativePath))
            {
                items.Add(item);
            }
        }

        Add(new DownloadItem(
            DownloadKind.VersionJson,
            VersionPaths.VersionJson(version.Id),
            version.Url,
            version.Sha1,
            null));
        Add(new DownloadItem(
            DownloadKind.Client,
            VersionPaths.ClientJar(version.Id),
            metadata.Client.Url,
            metadata.Client.Sha1,
            metadata.Client.Size));
        Add(new DownloadItem(
            DownloadKind.AssetIndex,
            VersionPaths.AssetIndex(metadata.AssetIndex.Id),
            metadata.AssetIndex.Url,
            metadata.AssetIndex.Sha1,
            metadata.AssetIndex.Size));

        if (metadata.Logging is { Client.File: var logConfig })
        {
            Add(new DownloadItem(
                DownloadKind.LogConfig,
                VersionPaths.LogConfig(logConfig.Id),
                logConfig.Url,
                logConfig.Sha1,
                logConfig.Size));
        }

        foreach (var library in metadata.Libraries)
        {
            if (!RuleEvaluator.IsAllowed(library.Rules, platform))
            {
                continue;
            }

            if (library.Downloads.Artifact is { } artifact)
            {
                Add(new DownloadItem(
                    DownloadKind.Library,
                    VersionPaths.Library(RequireArtifactPath(artifact, library.Name)),
                    artifact.Url,
                    artifact.Sha1,
                    artifact.Size));
            }

            if (TryResolveNative(library, platform, out var native))
            {
                Add(new DownloadItem(
                    DownloadKind.Native,
                    VersionPaths.Library(RequireArtifactPath(native, library.Name)),
                    native.Url,
                    native.Sha1,
                    native.Size));
            }
        }

        return new DownloadPlan(version.Id, items);
    }

    private static string RequireArtifactPath(DownloadInfo download, string libraryName) =>
        download.Path ?? throw new FormatException($"库 {libraryName} 的下载项缺少路径。");

    internal static bool TryResolveNative(Library library, PlatformInfo platform, out DownloadInfo native)
    {
        native = null!;
        if (library.Natives.Count == 0
            || !TryGetIgnoreCase(library.Natives, platform.OsName, out var classifierKey))
        {
            return false;
        }

        var archBits = platform.Arch is "x86" or "arm32" ? "32" : "64";
        classifierKey = classifierKey.Replace("${arch}", archBits, StringComparison.Ordinal);

        return TryGetIgnoreCase(library.Downloads.Classifiers, classifierKey, out native);
    }

    private static bool TryGetIgnoreCase<T>(
        IReadOnlyDictionary<string, T> dictionary,
        string key,
        out T value)
    {
        if (dictionary.TryGetValue(key, out value!))
        {
            return true;
        }

        foreach (var (candidate, candidateValue) in dictionary)
        {
            if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase))
            {
                value = candidateValue;
                return true;
            }
        }

        value = default!;
        return false;
    }
}
