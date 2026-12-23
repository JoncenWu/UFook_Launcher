namespace UFookLauncher.Core.Accounts;

/// <summary>Product OAuth 2.0 设备码挑战信息。</summary>
public sealed class DeviceCodeChallenge
{
    /// <summary>创建设备码挑战。</summary>
    /// <param name="deviceCode">设备码（用于轮询令牌，属于敏感信息）。</param>
    /// <param name="userCode">用户在验证页面输入的用户码。</param>
    /// <param name="verificationUri">用户访问的验证页面地址。</param>
    /// <param name="expiresIn">设备码有效期，必须大于 0。</param>
    /// <param name="interval">轮询最小间隔，不能为负。</param>
    /// <param name="message">服务端返回的提示消息，可为 <see langword="null"/>。</param>
    /// <exception cref="ArgumentException">参数为空或超出有效范围时抛出。</exception>
    public DeviceCodeChallenge(
        string deviceCode,
        string userCode,
        Uri verificationUri,
        TimeSpan expiresIn,
        TimeSpan interval,
        string? message = null)
    {
        if (string.IsNullOrWhiteSpace(deviceCode))
        {
            throw new ArgumentException("设备码不能为空。", nameof(deviceCode));
        }

        if (string.IsNullOrWhiteSpace(userCode))
        {
            throw new ArgumentException("用户码不能为空。", nameof(userCode));
        }

        ArgumentNullException.ThrowIfNull(verificationUri);
        if (!verificationUri.IsAbsoluteUri
            || (verificationUri.Scheme != Uri.UriSchemeHttp && verificationUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("验证地址必须是 HTTP 或 HTTPS 绝对地址。", nameof(verificationUri));
        }

        if (expiresIn <= TimeSpan.Zero)
        {
            throw new ArgumentException("设备码有效期必须大于 0。", nameof(expiresIn));
        }

        if (interval < TimeSpan.Zero)
        {
            throw new ArgumentException("轮询间隔不能为负。", nameof(interval));
        }

        DeviceCode = deviceCode;
        UserCode = userCode;
        VerificationUri = verificationUri;
        ExpiresIn = expiresIn;
        Interval = interval;
        Message = string.IsNullOrWhiteSpace(message) ? string.Empty : message;
    }

    /// <summary>设备码（用于轮询令牌，属于敏感信息，不包含在 <see cref="ToString"/> 中）。</summary>
    public string DeviceCode { get; }

    /// <summary>用户在验证页面输入的用户码。</summary>
    public string UserCode { get; }

    /// <summary>用户访问的验证页面地址。</summary>
    public Uri VerificationUri { get; }

    /// <summary>设备码有效期。</summary>
    public TimeSpan ExpiresIn { get; }

    /// <summary>轮询最小间隔。</summary>
    public TimeSpan Interval { get; }

    /// <summary>服务端提示消息；未提供时为空字符串。</summary>
    public string Message { get; }

    /// <inheritdoc />
    public override string ToString() => $"{UserCode} @ {VerificationUri}";
}
