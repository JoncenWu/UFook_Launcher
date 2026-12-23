using System.Net;
using System.Net.Http;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class HttpAdoptiumJavaRuntimeSourceTests
{
    private const string Sha256 = "e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1";

    [Fact]
    public async Task FindLatestAsync_RequestHasExpectedAdoptiumParametersAndReturnsRelease()
    {
        Uri? requestedUri = null;
        var json = CreateAssetsJson(21, "OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip", "https://example.test/runtime.zip");
        using var httpClient = new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json),
            });
        }));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        var release = await source.FindLatestAsync(21, new PlatformInfo("windows", "x64"));

        Assert.NotNull(requestedUri);
        Assert.Equal("/v3/assets/latest/21/hotspot", requestedUri.AbsolutePath);
        var query = requestedUri.Query;
        Assert.Contains("architecture=x64", query, StringComparison.Ordinal);
        Assert.Contains("heap_size=normal", query, StringComparison.Ordinal);
        Assert.Contains("image_type=jre", query, StringComparison.Ordinal);
        Assert.Contains("os=windows", query, StringComparison.Ordinal);
        Assert.Contains("vendor=eclipse", query, StringComparison.Ordinal);
        Assert.NotNull(release);
        Assert.Equal(21, release.MajorVersion);
        Assert.Equal("OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip", release.ArchiveFileName);
    }

    [Fact]
    public async Task FindLatestAsync_MapsMacAndArm64Parameters()
    {
        Uri? requestedUri = null;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]"),
            });
        }));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        var release = await source.FindLatestAsync(17, new PlatformInfo("osx", "arm64"));

        Assert.Null(release);
        Assert.NotNull(requestedUri);
        Assert.Equal("/v3/assets/latest/17/hotspot", requestedUri.AbsolutePath);
        Assert.Contains("architecture=aarch64", requestedUri.Query, StringComparison.Ordinal);
        Assert.Contains("os=mac", requestedUri.Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""[{ "release_name": "jdk-17.0.9+9", "version": { "major": 17 }, "binary": { "package": { "name": "a.zip", "link": "https://example.test/a.zip", "checksum": "e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1", "size": 10 } } }]""")]
    public async Task FindLatestAsync_NoMatchingMajor_ReturnsNull(string json)
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json),
            })));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        var release = await source.FindLatestAsync(21, new PlatformInfo("windows", "x64"));

        Assert.Null(release);
    }

    [Fact]
    public async Task FindLatestAsync_NonSuccessStatusCode_ThrowsHttpRequestException()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => source.FindLatestAsync(21, new PlatformInfo("windows", "x64")));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [Fact]
    public async Task FindLatestAsync_InvalidJson_ThrowsFormatException()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{ broken"),
            })));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        await Assert.ThrowsAsync<FormatException>(() => source.FindLatestAsync(21, new PlatformInfo("windows", "x64")));
    }

    [Fact]
    public async Task FindLatestAsync_UnsupportedPlatform_ThrowsWithoutRequest()
    {
        var requested = false;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((_, _) =>
        {
            requested = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        await Assert.ThrowsAsync<NotSupportedException>(
            () => source.FindLatestAsync(21, new PlatformInfo("unknown", "x64")));

        Assert.False(requested);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task FindLatestAsync_InvalidMajorVersion_ThrowsArgumentOutOfRangeException(int majorVersion)
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        var source = new HttpAdoptiumJavaRuntimeSource(httpClient);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => source.FindLatestAsync(majorVersion, new PlatformInfo("windows", "x64")));
    }

    private static string CreateAssetsJson(int major, string fileName, string link) => $$"""
        [
          {
            "release_name": "jdk-21.0.13.1+2",
            "version": { "major": {{major}}, "minor": 0 },
            "binary": {
              "package": {
                "name": "{{fileName}}",
                "link": "{{link}}",
                "checksum": "{{Sha256}}",
                "size": 49108427
              }
            }
          }
        ]
        """;

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => sendAsync(request, cancellationToken);
    }
}
