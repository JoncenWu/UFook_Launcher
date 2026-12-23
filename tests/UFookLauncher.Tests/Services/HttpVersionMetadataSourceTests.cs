using System.Net;
using System.Net.Http;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class HttpVersionMetadataSourceTests
{
    private const string MinimalMetadata = """
        {
          "id": "1.21.4",
          "type": "release",
          "mainClass": "net.minecraft.client.main.Main",
          "assets": "19",
          "assetIndex": {
            "id": "19",
            "sha1": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "size": 10,
            "url": "https://piston-meta.mojang.com/v1/packages/abc/19.json"
          },
          "downloads": {
            "client": {
              "sha1": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
              "size": 20,
              "url": "https://piston-data.mojang.com/v1/objects/abc/client.jar"
            }
          },
          "javaVersion": { "component": "java-runtime-delta", "majorVersion": 21 },
          "libraries": []
        }
        """;

    [Fact]
    public async Task FetchAsync_Success_RequestsVersionUrlAndParsesMetadata()
    {
        var version = CreateEntry("1.21.4");
        Uri? requestedUri = null;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(MinimalMetadata),
            });
        }));
        var source = new HttpVersionMetadataSource(httpClient);

        var metadata = await source.FetchAsync(version);

        Assert.Equal(version.Url, requestedUri);
        Assert.Equal("1.21.4", metadata.Id);
        Assert.Equal(21, metadata.JavaVersion?.MajorVersion);
        Assert.Equal("java-runtime-delta", metadata.JavaVersion?.Component);
    }

    [Fact]
    public async Task FetchAsync_NonSuccessStatusCode_ThrowsHttpRequestException()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))));
        var source = new HttpVersionMetadataSource(httpClient);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => source.FetchAsync(CreateEntry("1.21.4")));

        Assert.Equal(HttpStatusCode.InternalServerError, exception.StatusCode);
    }

    [Fact]
    public async Task FetchAsync_MetadataIdMismatch_ThrowsFormatException()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(MinimalMetadata),
            })));
        var source = new HttpVersionMetadataSource(httpClient);

        var exception = await Assert.ThrowsAsync<FormatException>(
            () => source.FetchAsync(CreateEntry("1.20.6")));

        Assert.Contains("不一致", exception.Message, StringComparison.Ordinal);
        Assert.Contains("1.21.4", exception.Message, StringComparison.Ordinal);
        Assert.Contains("1.20.6", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FetchAsync_InvalidJson_ThrowsFormatException()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{ not valid json"),
            })));
        var source = new HttpVersionMetadataSource(httpClient);

        await Assert.ThrowsAsync<FormatException>(() => source.FetchAsync(CreateEntry("1.21.4")));
    }

    private static VersionEntry CreateEntry(string id)
    {
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new VersionEntry(
            id,
            "release",
            new Uri($"https://example.test/versions/{id}.json"),
            timestamp,
            timestamp,
            new string('a', 40));
    }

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
