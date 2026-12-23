using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>通过 HTTP 从 Mojang 获取并解析版本清单的数据源实现。</summary>
public sealed class HttpVersionManifestSource : IVersionManifestSource
{
    /// <summary>Mojang 官方版本清单（<c>version_manifest_v2.json</c>）地址。</summary>
    public static Uri ManifestUri { get; } =
        new("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");

    private readonly HttpClient _httpClient;

    /// <summary>创建数据源。</summary>
    /// <param name="httpClient">用于发起 HTTP 请求的客户端，由调用方创建并管理生命周期。</param>
    public HttpVersionManifestSource(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<VersionManifest> FetchAsync(CancellationToken cancellationToken = default)
    {
        var json = await _httpClient.GetStringAsync(ManifestUri, cancellationToken).ConfigureAwait(false);
        return VersionManifestParser.Parse(json);
    }
}
