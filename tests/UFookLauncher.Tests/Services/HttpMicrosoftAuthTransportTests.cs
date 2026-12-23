using System.Net;
using System.Text;
using System.Text.Json;
using UFookLauncher.Core.Accounts;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class HttpMicrosoftAuthTransportTests
{
    private static readonly MicrosoftAuthOptions Options = new("client-id");
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private const string DeviceCodeJson = """
        {
          "device_code": "secret-device",
          "user_code": "ABCD-1234",
          "verification_uri": "https://microsoft.com/devicelogin",
          "expires_in": 900,
          "interval": 7,
          "message": "hello"
        }
        """;

    [Fact]
    public async Task RequestDeviceCodeAsync_Success_SendsFormAndParsesChallenge()
    {
        var (transport, handler) = CreateTransport(static _ => Json(HttpStatusCode.OK, DeviceCodeJson));

        var challenge = await transport.RequestDeviceCodeAsync(Options);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(MicrosoftAuthEndpoints.DeviceCode, request.Uri);
        var form = ParseForm(request.Body);
        Assert.Equal("client-id", form["client_id"]);
        Assert.Equal(MicrosoftAuthOptions.DefaultScope, form["scope"]);
        Assert.Equal("secret-device", challenge.DeviceCode);
        Assert.Equal("ABCD-1234", challenge.UserCode);
        Assert.Equal(new Uri("https://microsoft.com/devicelogin"), challenge.VerificationUri);
        Assert.Equal(TimeSpan.FromSeconds(900), challenge.ExpiresIn);
        Assert.Equal(TimeSpan.FromSeconds(7), challenge.Interval);
        Assert.Equal("hello", challenge.Message);
        Assert.DoesNotContain("secret-device", challenge.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestDeviceCodeAsync_MissingInterval_DefaultsToFiveSeconds()
    {
        var json = DeviceCodeJson.Replace(",\n  \"interval\": 7", string.Empty, StringComparison.Ordinal);
        var (transport, _) = CreateTransport(_ => Json(HttpStatusCode.OK, json));

        var challenge = await transport.RequestDeviceCodeAsync(Options);

        Assert.Equal(TimeSpan.FromSeconds(5), challenge.Interval);
        Assert.Equal("hello", challenge.Message);
    }

    [Fact]
    public async Task RequestDeviceCodeAsync_OAuthError_ThrowsMicrosoftAuthException()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.BadRequest,
            """{"error":"invalid_client","error_description":"bad client"}"""));

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(
            () => transport.RequestDeviceCodeAsync(Options));

        Assert.Equal("invalid_client", ex.Code);
        Assert.Contains("bad client", ex.Message, StringComparison.Ordinal);
    }

    public static TheoryData<string> InvalidDeviceCodeJson() =>
    [
        DeviceCodeJson.Replace("\"device_code\": \"secret-device\",", string.Empty, StringComparison.Ordinal),
        DeviceCodeJson.Replace("\"user_code\": \"ABCD-1234\",", string.Empty, StringComparison.Ordinal),
        DeviceCodeJson.Replace(
            "https://microsoft.com/devicelogin",
            "ftp://microsoft.com/devicelogin",
            StringComparison.Ordinal),
        DeviceCodeJson.Replace("\"expires_in\": 900", "\"expires_in\": 0", StringComparison.Ordinal),
        DeviceCodeJson.Replace("\"interval\": 7", "\"interval\": -1", StringComparison.Ordinal),
        DeviceCodeJson.Replace("\"user_code\": \"ABCD-1234\"", "\"user_code\": 1234", StringComparison.Ordinal),
    ];

    [Theory]
    [MemberData(nameof(InvalidDeviceCodeJson))]
    public async Task RequestDeviceCodeAsync_InvalidResponse_ThrowsFormatException(string json)
    {
        var (transport, _) = CreateTransport(_ => Json(HttpStatusCode.OK, json));

        await Assert.ThrowsAsync<FormatException>(() => transport.RequestDeviceCodeAsync(Options));
    }

    [Fact]
    public async Task PollTokenAsync_PendingAndSlowDown_ReturnStates()
    {
        var (transport, handler) = CreateTransport(static _ =>
            Json(HttpStatusCode.BadRequest, """{"error":"authorization_pending"}"""));

        var pending = await transport.PollTokenAsync(Options, "secret-device");

        Assert.Equal(MicrosoftTokenPollStatus.Pending, pending.Status);
        Assert.Null(pending.AccessToken);
        var form = ParseForm(Assert.Single(handler.Requests).Body);
        Assert.Equal(MicrosoftAuthEndpoints.DeviceCodeGrantType, form["grant_type"]);
        Assert.Equal("client-id", form["client_id"]);
        Assert.Equal("secret-device", form["device_code"]);

        var (slowTransport, _) = CreateTransport(static _ =>
            Json(HttpStatusCode.BadRequest, """{"error":"slow_down"}"""));

        var slowDown = await slowTransport.PollTokenAsync(Options, "secret-device");

        Assert.Equal(MicrosoftTokenPollStatus.SlowDown, slowDown.Status);
    }

    [Fact]
    public async Task PollTokenAsync_Success_ReturnsTokens()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"access_token":"ms-access","refresh_token":"ms-refresh","expires_in":3600}"""));

        var result = await transport.PollTokenAsync(Options, "secret-device");

        Assert.Equal(MicrosoftTokenPollStatus.Success, result.Status);
        Assert.Equal("ms-access", result.AccessToken);
        Assert.Equal("ms-refresh", result.RefreshToken);
    }

    [Fact]
    public async Task PollTokenAsync_SuccessWithoutRefreshToken_ReturnsNullRefreshToken()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"access_token":"ms-access","expires_in":3600}"""));

        var result = await transport.PollTokenAsync(Options, "secret-device");

        Assert.Equal(MicrosoftTokenPollStatus.Success, result.Status);
        Assert.Equal("ms-access", result.AccessToken);
        Assert.Null(result.RefreshToken);
    }

    [Fact]
    public async Task PollTokenAsync_TerminalOAuthError_ThrowsMicrosoftAuthException()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.BadRequest,
            """{"error":"expired_token","error_description":"code expired"}"""));

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(
            () => transport.PollTokenAsync(Options, "secret-device"));

        Assert.Equal(MicrosoftAuthErrorCodes.ExpiredToken, ex.Code);
        Assert.Contains("code expired", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PollTokenAsync_NonJsonError_ThrowsHttpRequestExceptionWithStatus()
    {
        var (transport, _) = CreateTransport(static _ =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("<html>unavailable</html>", Encoding.UTF8, "text/html"),
            });

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => transport.PollTokenAsync(Options, "secret-device"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
    }

    [Fact]
    public async Task PollTokenAsync_ErrorJsonWithoutErrorField_ThrowsHttpRequestException()
    {
        var (transport, _) = CreateTransport(static _ =>
            Json(HttpStatusCode.InternalServerError, """{"message":"boom"}"""));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => transport.PollTokenAsync(Options, "secret-device"));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Contains("boom", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshTokenAsync_Success_SendsRefreshGrant()
    {
        var (transport, handler) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"access_token":"ms-access-2","expires_in":3600}"""));

        var result = await transport.RefreshTokenAsync(Options, "old-refresh");

        var form = ParseForm(Assert.Single(handler.Requests).Body);
        Assert.Equal("refresh_token", form["grant_type"]);
        Assert.Equal("client-id", form["client_id"]);
        Assert.Equal("old-refresh", form["refresh_token"]);
        Assert.Equal(MicrosoftAuthOptions.DefaultScope, form["scope"]);
        Assert.Equal(MicrosoftTokenPollStatus.Success, result.Status);
        Assert.Equal("ms-access-2", result.AccessToken);
        Assert.Null(result.RefreshToken);
    }

    [Fact]
    public async Task RefreshTokenAsync_InvalidGrant_ThrowsMicrosoftAuthException()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.BadRequest,
            """{"error":"invalid_grant","error_description":"refresh token expired"}"""));

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(
            () => transport.RefreshTokenAsync(Options, "old-refresh"));

        Assert.Equal(MicrosoftAuthErrorCodes.InvalidGrant, ex.Code);
    }

    [Fact]
    public async Task AuthenticateXboxLiveAsync_Success_SendsRpsTicketAndParsesUserHash()
    {
        var (transport, handler) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"Token":"xbl-token","DisplayClaims":{"xui":[{"uhs":"xbl-uhs"}]}}"""));

        var result = await transport.AuthenticateXboxLiveAsync("ms-access");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(MicrosoftAuthEndpoints.XboxLiveAuthenticate, request.Uri);
        using var document = JsonDocument.Parse(request.Body);
        var root = document.RootElement;
        Assert.Equal("RPS", root.GetProperty("Properties").GetProperty("AuthMethod").GetString());
        Assert.Equal(
            "user.auth.xboxlive.com",
            root.GetProperty("Properties").GetProperty("SiteName").GetString());
        Assert.Equal(
            "d=ms-access",
            root.GetProperty("Properties").GetProperty("RpsTicket").GetString());
        Assert.Equal("http://auth.xboxlive.com", root.GetProperty("RelyingParty").GetString());
        Assert.Equal("JWT", root.GetProperty("TokenType").GetString());
        Assert.Equal("xbl-token", result.Token);
        Assert.Equal("xbl-uhs", result.UserHash);
    }

    [Fact]
    public async Task AuthenticateXboxLiveAsync_NonSuccess_ThrowsHttpRequestException()
    {
        var (transport, _) = CreateTransport(static _ =>
            Json(HttpStatusCode.Unauthorized, """{"message":"bad ticket"}"""));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => transport.AuthenticateXboxLiveAsync("ms-access"));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Contains("bad ticket", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthorizeXboxXstsAsync_Success_SendsPayloadAndParsesUserHash()
    {
        var (transport, handler) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"Token":"xsts-token","DisplayClaims":{"xui":[{"uhs":"xsts-uhs"}]}}"""));

        var result = await transport.AuthorizeXboxXstsAsync("xbl-token");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(MicrosoftAuthEndpoints.XboxXstsAuthorize, request.Uri);
        using var document = JsonDocument.Parse(request.Body);
        var root = document.RootElement;
        Assert.Equal("RETAIL", root.GetProperty("Properties").GetProperty("SandboxId").GetString());
        Assert.Equal(
            "xbl-token",
            root.GetProperty("Properties").GetProperty("UserTokens")[0].GetString());
        Assert.Equal("rp://api.minecraftservices.com/", root.GetProperty("RelyingParty").GetString());
        Assert.Equal("JWT", root.GetProperty("TokenType").GetString());
        Assert.Equal("xsts-token", result.Token);
        Assert.Equal("xsts-uhs", result.UserHash);
    }

    [Fact]
    public async Task AuthorizeXboxXstsAsync_XErr_ThrowsMicrosoftAuthExceptionWithCode()
    {
        var (transport, _) = CreateTransport(static _ =>
            Json(
                HttpStatusCode.Unauthorized,
                """{"XErr":2148916233,"Message":"The account doesn't have an Xbox account"}"""));

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(
            () => transport.AuthorizeXboxXstsAsync("xbl-token"));

        Assert.Equal("XErr 2148916233", ex.Code);
        Assert.Contains("2148916233", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Xbox account", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthorizeXboxXstsAsync_MissingUserHash_ThrowsFormatException()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"Token":"xsts-token","DisplayClaims":{"xui":[]}}"""));

        await Assert.ThrowsAsync<FormatException>(() => transport.AuthorizeXboxXstsAsync("xbl-token"));
    }

    [Fact]
    public async Task LoginMinecraftAsync_Success_SendsIdentityTokenAndComputesExpiry()
    {
        var (transport, handler) = CreateTransport(
            static _ => Json(HttpStatusCode.OK, """{"access_token":"mc-token","expires_in":86400}"""));

        var result = await transport.LoginMinecraftAsync("xsts-token", "xsts-uhs");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(MicrosoftAuthEndpoints.MinecraftLogin, request.Uri);
        using var document = JsonDocument.Parse(request.Body);
        Assert.Equal(
            "XBL3.0 x=xsts-uhs;xsts-token",
            document.RootElement.GetProperty("identityToken").GetString());
        Assert.Equal("mc-token", result.AccessToken);
        Assert.Equal(Now.AddSeconds(86400), result.ExpiresAt);
    }

    [Fact]
    public async Task LoginMinecraftAsync_MissingAccessToken_ThrowsFormatException()
    {
        var (transport, _) = CreateTransport(static _ =>
            Json(HttpStatusCode.OK, """{"expires_in":86400}"""));

        await Assert.ThrowsAsync<FormatException>(
            () => transport.LoginMinecraftAsync("xsts-token", "xsts-uhs"));
    }

    [Fact]
    public async Task GetMinecraftProfileAsync_Success_SendsBearerAndNormalizesUuid()
    {
        var (transport, handler) = CreateTransport(static _ => Json(
            HttpStatusCode.OK,
            """{"id":"069A79F444E94726A5BEFCA90E38AAF5","name":"Notch"}"""));

        var profile = await transport.GetMinecraftProfileAsync("mc-token");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(MicrosoftAuthEndpoints.MinecraftProfile, request.Uri);
        Assert.Equal("Bearer mc-token", request.Authorization);
        Assert.Equal("069a79f4-44e9-4726-a5be-fca90e38aaf5", profile.Id);
        Assert.Equal("Notch", profile.Name);
    }

    [Fact]
    public async Task GetMinecraftProfileAsync_NotFound_ThrowsHttpRequestException()
    {
        var (transport, _) = CreateTransport(static _ => Json(
            HttpStatusCode.NotFound,
            """{"path":"/minecraft/profile","errorType":"NOT_FOUND","error":"Not Found"}"""));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => transport.GetMinecraftProfileAsync("mc-token"));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Contains("Not Found", ex.Message, StringComparison.Ordinal);
    }

    private static (HttpMicrosoftAuthTransport Transport, StubHandler Handler) CreateTransport(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHandler(responder);
        var httpClient = new HttpClient(handler);
        var transport = new HttpMicrosoftAuthTransport(httpClient, new FixedTimeProvider(Now));
        return (transport, handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(static pair => pair.Split('=', 2))
            .ToDictionary(
                static parts => Decode(parts[0]),
                static parts => parts.Length > 1 ? Decode(parts[1]) : string.Empty);

    private static string Decode(string value) =>
        Uri.UnescapeDataString(value.Replace('+', ' '));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri!,
                body,
                request.Headers.Authorization?.ToString()));
            return responder(request);
        }
    }

    private sealed record RecordedRequest(
        HttpMethod Method,
        Uri Uri,
        string Body,
        string? Authorization);
}
