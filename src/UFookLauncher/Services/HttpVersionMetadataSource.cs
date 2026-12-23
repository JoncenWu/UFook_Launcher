using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>通过 HTTP 获取并解析版本详情 JSON 的数据源实现。</summary>
public sealed class HttpVersionMetadataSource : IVersionMetadataSource
{
    private readonly HttpClient _httpClient;

    /// <summary>创建版本详情数据源。</summary>
    /// <param name="httpClient">用于发起 HTTP 请求的客户端，由调用方创建并管理生命周期。</param>
    public HttpVersionMetadataSource(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<VersionMetadata> FetchAsync(VersionEntry version, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(version);

        using var response = await _httpClient.GetAsync(
                version.Url,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var metadata = VersionMetadataParser.Parse(json);
        if (!string.Equals(metadata.Id, version.Id, StringComparison.Ordinal))
        {
            throw new FormatException($"版本详情 id '{metadata.Id}' 与所选版本 '{version.Id}' 不一致。");
        }

        return metadata;
    }
}
