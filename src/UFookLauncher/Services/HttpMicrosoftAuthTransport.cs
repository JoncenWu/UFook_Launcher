using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using UFookLauncher.Core.Accounts;

namespace UFookLauncher.Services;

/// <summary>
/// 通过 HTTP 实现 Microsoft 设备码登录、Xbox Live / XSTS 认证与 Minecraft 登录各步骤，
/// 并对响应做严格解析与错误映射。
/// </summary>
public sealed class HttpMicrosoftAuthTransport : IMicrosoftAuthTransport
{
    private const int MaxDurationSeconds = 86_400 * 30;

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;

    /// <summary>创建 HTTP 认证传输。</summary>
    /// <param name="httpClient">用于发起认证请求的 HTTP 客户端，由调用方创建并管理生命周期。</param>
    /// <param name="timeProvider">用于计算 Minecraft 令牌过期时间的时钟；默认使用系统时钟。</param>
    public HttpMicrosoftAuthTransport(HttpClient httpClient, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<DeviceCodeChallenge> RequestDeviceCodeAsync(
        MicrosoftAuthOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        using var request = new HttpRequestMessage(HttpMethod.Post, MicrosoftAuthEndpoints.DeviceCode)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = options.ClientId,
                ["scope"] = options.Scope,
            }),
        };

        const string context = "设备码响应";
        var (status, document) = await SendJsonAsync(request, context, cancellationToken);
        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessStatusCode(status))
            {
                ThrowOAuthOrHttpError(root, status, "请求设备码");
            }

            var deviceCode = RequireString(root, "device_code", context);
            var userCode = RequireString(root, "user_code", context);
            var verificationUriText = RequireString(root, "verification_uri", context);
            if (!Uri.TryCreate(verificationUriText, UriKind.Absolute, out var verificationUri)
                || (verificationUri.Scheme != Uri.UriSchemeHttp
                    && verificationUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new FormatException(
                    $"{context}字段 verification_uri 不是有效的 HTTP(S) 地址：'{verificationUriText}'。");
            }

            var expiresInSeconds = RequireDurationSeconds(root, "expires_in", context, allowZero: false);
            var intervalSeconds = root.TryGetProperty("interval", out _)
                ? RequireDurationSeconds(root, "interval", context, allowZero: true)
                : 5;

            return new DeviceCodeChallenge(
                deviceCode,
                userCode,
                verificationUri,
                TimeSpan.FromSeconds(expiresInSeconds),
                TimeSpan.FromSeconds(intervalSeconds),
                TryGetString(root, "message"));
        }
    }

    /// <inheritdoc />
    public async Task<MicrosoftTokenPollResult> PollTokenAsync(
        MicrosoftAuthOptions options,
        string deviceCode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(deviceCode))
        {
            throw new ArgumentException("设备码不能为空。", nameof(deviceCode));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, MicrosoftAuthEndpoints.Token)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = MicrosoftAuthEndpoints.DeviceCodeGrantType,
                ["client_id"] = options.ClientId,
                ["device_code"] = deviceCode,
            }),
        };

        var (status, document) = await SendJsonAsync(request, "令牌响应", cancellationToken);
        using (document)
        {
            return ParseTokenResponse(status, document.RootElement, allowPending: true);
        }
    }

    /// <inheritdoc />
    public async Task<MicrosoftTokenPollResult> RefreshTokenAsync(
        MicrosoftAuthOptions options,
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new ArgumentException("刷新令牌不能为空。", nameof(refreshToken));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, MicrosoftAuthEndpoints.Token)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = options.ClientId,
                ["refresh_token"] = refreshToken,
                ["scope"] = options.Scope,
            }),
        };

        var (status, document) = await SendJsonAsync(request, "令牌响应", cancellationToken);
        using (document)
        {
            return ParseTokenResponse(status, document.RootElement, allowPending: false);
        }
    }

    /// <inheritdoc />
    public async Task<XboxLiveToken> AuthenticateXboxLiveAsync(
        string microsoftAccessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(microsoftAccessToken))
        {
            throw new ArgumentException("Microsoft 访问令牌不能为空。", nameof(microsoftAccessToken));
        }

        var payload = new JsonObject
        {
            ["Properties"] = new JsonObject
            {
                ["AuthMethod"] = "RPS",
                ["SiteName"] = MicrosoftAuthEndpoints.XboxLiveSiteName,
                ["RpsTicket"] = "d=" + microsoftAccessToken,
            },
            ["RelyingParty"] = MicrosoftAuthEndpoints.XboxLiveRelyingParty,
            ["TokenType"] = "JWT",
        };

        const string context = "Xbox Live 认证响应";
        using var request = CreateJsonRequest(MicrosoftAuthEndpoints.XboxLiveAuthenticate, payload);
        var (status, document) = await SendJsonAsync(request, context, cancellationToken);
        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessStatusCode(status))
            {
                throw CreateServiceError(status, root, "Xbox Live 认证");
            }

            return new XboxLiveToken(
                RequireString(root, "Token", context),
                RequireXuiUserHash(root, context));
        }
    }

    /// <inheritdoc />
    public async Task<XboxXstsToken> AuthorizeXboxXstsAsync(
        string xboxLiveToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(xboxLiveToken))
        {
            throw new ArgumentException("Xbox Live 令牌不能为空。", nameof(xboxLiveToken));
        }

        var payload = new JsonObject
        {
            ["Properties"] = new JsonObject
            {
                ["SandboxId"] = MicrosoftAuthEndpoints.XstsSandboxId,
                ["UserTokens"] = new JsonArray(xboxLiveToken),
            },
            ["RelyingParty"] = MicrosoftAuthEndpoints.MinecraftRelyingParty,
            ["TokenType"] = "JWT",
        };

        const string context = "Xbox XSTS 授权响应";
        using var request = CreateJsonRequest(MicrosoftAuthEndpoints.XboxXstsAuthorize, payload);
        var (status, document) = await SendJsonAsync(request, context, cancellationToken);
        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessStatusCode(status))
            {
                var xerr = root.TryGetProperty("XErr", out var xerrElement)
                    ? ReadScalarText(xerrElement)
                    : null;
                if (!string.IsNullOrWhiteSpace(xerr))
                {
                    var detail = TryGetString(root, "Message")
                        ?? TryGetString(root, "message")
                        ?? "XSTS 拒绝授权";
                    throw new MicrosoftAuthException($"XErr {xerr}", $"Xbox 授权失败（XErr {xerr}）：{detail}。");
                }

                throw CreateServiceError(status, root, "Xbox XSTS 授权");
            }

            return new XboxXstsToken(
                RequireString(root, "Token", context),
                RequireXuiUserHash(root, context));
        }
    }

    /// <inheritdoc />
    public async Task<MinecraftAccessToken> LoginMinecraftAsync(
        string xstsToken,
        string userHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(xstsToken))
        {
            throw new ArgumentException("XSTS 令牌不能为空。", nameof(xstsToken));
        }

        if (string.IsNullOrWhiteSpace(userHash))
        {
            throw new ArgumentException("用户哈希不能为空。", nameof(userHash));
        }

        var payload = new JsonObject
        {
            ["identityToken"] = $"XBL3.0 x={userHash};{xstsToken}",
        };

        const string context = "Minecraft 登录响应";
        using var request = CreateJsonRequest(MicrosoftAuthEndpoints.MinecraftLogin, payload);
        var (status, document) = await SendJsonAsync(request, context, cancellationToken);
        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessStatusCode(status))
            {
                throw CreateServiceError(status, root, "Minecraft 登录");
            }

            var accessToken = RequireString(root, "access_token", context);
            var expiresInSeconds = RequireDurationSeconds(root, "expires_in", context, allowZero: false);
            return new MinecraftAccessToken(
                accessToken,
                _timeProvider.GetUtcNow().AddSeconds(expiresInSeconds));
        }
    }

    /// <inheritdoc />
    public async Task<PlayerProfile> GetMinecraftProfileAsync(
        string minecraftAccessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(minecraftAccessToken))
        {
            throw new ArgumentException("Minecraft 访问令牌不能为空。", nameof(minecraftAccessToken));
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, MicrosoftAuthEndpoints.MinecraftProfile);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", minecraftAccessToken);

        const string context = "Minecraft 档案响应";
        var (status, document) = await SendJsonAsync(request, context, cancellationToken);
        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessStatusCode(status))
            {
                throw CreateServiceError(status, root, "获取 Minecraft 档案");
            }

            var id = RequireString(root, "id", context);
            var name = RequireString(root, "name", context);
            if (!Guid.TryParse(id, out _))
            {
                throw new FormatException($"{context}字段 id 不是有效的 UUID：'{id}'。");
            }

            return new PlayerProfile(id, name);
        }
    }

    private static bool IsSuccessStatusCode(HttpStatusCode status) =>
        (int)status is >= 200 and <= 299;

    private static HttpRequestMessage CreateJsonRequest(Uri uri, JsonObject payload) =>
        new(HttpMethod.Post, uri)
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"),
        };

    private static MicrosoftTokenPollResult ParseTokenResponse(
        HttpStatusCode status,
        JsonElement root,
        bool allowPending)
    {
        var error = TryGetString(root, "error");
        if (!string.IsNullOrWhiteSpace(error))
        {
            if (allowPending && error == MicrosoftAuthErrorCodes.AuthorizationPending)
            {
                return MicrosoftTokenPollResult.Pending;
            }

            if (allowPending && error == MicrosoftAuthErrorCodes.SlowDown)
            {
                return MicrosoftTokenPollResult.SlowDown;
            }

            var description = TryGetString(root, "error_description");
            var detail = string.IsNullOrWhiteSpace(description) ? error : description;
            throw new MicrosoftAuthException(error, $"Microsoft 登录失败（{error}）：{detail}");
        }

        if (!IsSuccessStatusCode(status))
        {
            throw CreateServiceError(status, root, "Microsoft 令牌请求");
        }

        var accessToken = RequireString(root, "access_token", "令牌响应");
        var refreshToken = TryGetString(root, "refresh_token");
        return new MicrosoftTokenPollResult(
            MicrosoftTokenPollStatus.Success,
            accessToken,
            string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken);
    }

    private static void ThrowOAuthOrHttpError(JsonElement root, HttpStatusCode status, string operation)
    {
        var error = TryGetString(root, "error");
        if (!string.IsNullOrWhiteSpace(error))
        {
            var description = TryGetString(root, "error_description");
            var detail = string.IsNullOrWhiteSpace(description) ? error : description;
            throw new MicrosoftAuthException(error, $"{operation}失败（{error}）：{detail}");
        }

        throw CreateServiceError(status, root, operation);
    }

    private static HttpRequestException CreateServiceError(
        HttpStatusCode status,
        JsonElement root,
        string operation)
    {
        var message = TryGetString(root, "message")
            ?? TryGetString(root, "Message")
            ?? TryGetString(root, "errorMessage")
            ?? TryGetString(root, "error_description")
            ?? TryGetString(root, "error");
        var detail = string.IsNullOrWhiteSpace(message) ? "响应缺少错误说明" : message;
        return new HttpRequestException(
            $"{operation}失败（HTTP {(int)status}）：{detail}。",
            null,
            status);
    }

    private async Task<(HttpStatusCode Status, JsonDocument Document)> SendJsonAsync(
        HttpRequestMessage request,
        string context,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(body))
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"{context}请求失败：HTTP {(int)response.StatusCode}（响应为空）。",
                    null,
                    response.StatusCode);
            }

            throw new FormatException($"{context}为空。");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"{context}请求失败：HTTP {(int)response.StatusCode}（响应不是有效 JSON）。",
                    ex,
                    response.StatusCode);
            }

            throw new FormatException($"{context}不是有效的 JSON：{ex.Message}", ex);
        }

        return (response.StatusCode, document);
    }

    private static string RequireString(JsonElement element, string propertyName, string context)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"{context}字段 {propertyName} 缺失或不是字符串。");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException($"{context}字段 {propertyName} 不能为空。");
        }

        return text;
    }

    private static string? TryGetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    private static long RequireDurationSeconds(
        JsonElement element,
        string propertyName,
        string context,
        bool allowZero)
    {
        var minimum = allowZero ? 0 : 1;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var seconds)
            || seconds < minimum
            || seconds > MaxDurationSeconds)
        {
            throw new FormatException($"{context}字段 {propertyName} 不是有效的秒数。");
        }

        return seconds;
    }

    private static string RequireXuiUserHash(JsonElement root, string context)
    {
        if (!root.TryGetProperty("DisplayClaims", out var displayClaims)
            || displayClaims.ValueKind != JsonValueKind.Object
            || !displayClaims.TryGetProperty("xui", out var xui)
            || xui.ValueKind != JsonValueKind.Array
            || xui.GetArrayLength() == 0
            || xui[0].ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"{context}缺少有效的 DisplayClaims.xui。");
        }

        return RequireString(xui[0], "uhs", context);
    }

    private static string? ReadScalarText(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null,
        };
}
