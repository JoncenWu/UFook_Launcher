namespace UFookLauncher.Core.Minecraft;

/// <summary>按版本条目获取版本详情 JSON 并解析的数据源抽象（实现位于应用层）。</summary>
public interface IVersionMetadataSource
{
    /// <summary>获取并解析指定版本的版本详情。</summary>
    /// <param name="version">版本清单中的条目（提供版本 JSON 地址）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>解析后的版本详情。</returns>
    Task<VersionMetadata> FetchAsync(VersionEntry version, CancellationToken cancellationToken = default);
}
