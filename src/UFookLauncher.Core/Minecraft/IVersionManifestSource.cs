namespace UFookLauncher.Core.Minecraft;

/// <summary>提供已解析的 Minecraft 版本清单的数据源抽象。</summary>
public interface IVersionManifestSource
{
    /// <summary>获取并解析版本清单。</summary>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解析后的版本清单。</returns>
    Task<VersionManifest> FetchAsync(CancellationToken cancellationToken = default);
}
