using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>通过 Adoptium API 查询最新 Temurin JRE 发行版的实现。</summary>
public sealed class HttpAdoptiumJavaRuntimeSource : IJavaRuntimeSource
{
    private readonly HttpClient _httpClient;

    /// <summary>创建数据源。</summary>
    /// <param name="httpClient">用于发起 HTTP 请求的客户端，由调用方创建并管理生命周期。</param>
    public HttpAdoptiumJavaRuntimeSource(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<JavaRuntimeRelease?> FindLatestAsync(
        int majorVersion,
        PlatformInfo platform,
        CancellationToken cancellationToken = default)
    {
        if (majorVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(majorVersion), majorVersion, "Java 主版本号必须大于 0。");
        }

        ArgumentNullException.ThrowIfNull(platform);
        var (os, architecture) = AdoptiumPlatform.GetQueryParameters(platform);
        var uri = new Uri(
            $"{AdoptiumEndpoints.LatestAssetsBaseUrl}/{majorVersion}/hotspot" +
            $"?architecture={architecture}&heap_size=normal&image_type=jre&os={os}&vendor=eclipse");

        using var response = await _httpClient.GetAsync(
                uri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var releases = AdoptiumJavaRuntimeParser.ParseAssets(json);
        return releases.FirstOrDefault(release => release.MajorVersion == majorVersion);
    }
}
