using System.Net;
using System.Net.Http;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class HttpVersionManifestSourceTests
{
    [Fact]
    public async Task FetchAsync_NonSuccessStatusCode_ThrowsHttpRequestException()
    {
        Uri? requestedUri = null;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }));
        var source = new HttpVersionManifestSource(httpClient);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => source.FetchAsync());

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Equal(HttpVersionManifestSource.ManifestUri, requestedUri);
    }

    [Fact]
    public async Task FetchAsync_ExceedsTimeout_ThrowsOperationCanceledExceptionWithoutCallerCancellation()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            }))
        {
            Timeout = TimeSpan.FromMilliseconds(100),
        };
        var source = new HttpVersionManifestSource(httpClient);
        using var callerCts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => source.FetchAsync(callerCts.Token))
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(callerCts.IsCancellationRequested);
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
