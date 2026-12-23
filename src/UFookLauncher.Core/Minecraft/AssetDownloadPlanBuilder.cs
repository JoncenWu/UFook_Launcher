namespace UFookLauncher.Core.Minecraft;

/// <summary>根据资源索引生成资源对象下载计划的纯函数入口。</summary>
public static class AssetDownloadPlanBuilder
{
    /// <summary>Mojang 官方资源对象下载地址前缀。</summary>
    public const string ResourceBaseUrl = "https://resources.download.minecraft.net/";

    /// <summary>构建资源对象下载计划。</summary>
    /// <param name="index">资源索引。</param>
    /// <returns>
    /// 按资源名首次出现顺序排列且按哈希去重的下载项；相对路径为 <c>assets/objects/{前两位}/{hash}</c>。
    /// </returns>
    /// <exception cref="FormatException">
    /// 资源对象哈希不是 40 位十六进制或大小为负时抛出。
    /// </exception>
    public static IReadOnlyList<DownloadItem> Build(AssetIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);

        var items = new List<DownloadItem>();
        var seenHashes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, asset) in index.Objects)
        {
            if (asset is null)
            {
                throw new FormatException($"字段 objects['{name}'] 不能为 null。");
            }

            var hash = VersionPaths.ValidateAssetHash(asset.Hash, $"objects['{name}'].hash");
            if (!seenHashes.Add(hash))
            {
                continue;
            }

            if (asset.Size < 0)
            {
                throw new FormatException($"字段 objects['{name}'].size 不能为负数：{asset.Size}。");
            }

            items.Add(new DownloadItem(
                DownloadKind.AssetObject,
                VersionPaths.AssetObject(hash),
                new Uri($"{ResourceBaseUrl}{hash[..2]}/{hash}"),
                hash,
                asset.Size));
        }

        return items;
    }
}

/// <summary>旧版资源映射中的单个复制项：把对象文件复制到目标相对路径。</summary>
/// <param name="SourceHash">源资源对象的 SHA-1 哈希（位于 <c>assets/objects/{前两位}/{hash}</c>）。</param>
/// <param name="TargetRelativePath">相对于游戏目录的目标路径（使用 <c>/</c> 分隔）。</param>
public sealed record LegacyAssetCopy(string SourceHash, string TargetRelativePath);

/// <summary>根据资源索引的旧版标志生成资源副本计划的纯函数入口。</summary>
public static class AssetLayoutPlanner
{
    /// <summary>构建旧版资源映射计划。</summary>
    /// <param name="index">资源索引。</param>
    /// <param name="assetIndexId">资源索引标识（用于 <c>assets/virtual/{id}/</c> 路径）。</param>
    /// <returns>
    /// 按资源名顺序排列的复制项：<see cref="AssetIndex.Virtual"/> 为真时生成
    /// <c>assets/virtual/{id}/{资源名}</c>，<see cref="AssetIndex.MapToResources"/> 为真时生成
    /// <c>resources/{资源名}</c>。
    /// </returns>
    /// <exception cref="FormatException">索引标识或资源名、哈希不合法时抛出。</exception>
    public static IReadOnlyList<LegacyAssetCopy> Build(AssetIndex index, string assetIndexId)
    {
        ArgumentNullException.ThrowIfNull(index);
        var segment = VersionPaths.ValidateSegment(assetIndexId, nameof(assetIndexId));
        if (!index.Virtual && !index.MapToResources)
        {
            return [];
        }

        var copies = new List<LegacyAssetCopy>();
        foreach (var (name, asset) in index.Objects)
        {
            if (asset is null)
            {
                throw new FormatException($"字段 objects['{name}'] 不能为 null。");
            }

            var safeName = VersionPaths.ValidateRelativePath(name, $"objects['{name}']");
            var hash = VersionPaths.ValidateAssetHash(asset.Hash, $"objects['{name}'].hash");
            if (index.Virtual)
            {
                copies.Add(new LegacyAssetCopy(hash, $"assets/virtual/{segment}/{safeName}"));
            }

            if (index.MapToResources)
            {
                copies.Add(new LegacyAssetCopy(hash, $"resources/{safeName}"));
            }
        }

        return copies;
    }
}
