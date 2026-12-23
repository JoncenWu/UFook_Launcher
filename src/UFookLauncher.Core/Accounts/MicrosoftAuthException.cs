namespace UFookLauncher.Core.Accounts;

/// <summary>常见的 Microsoft / Xbox 认证错误码。</summary>
public static class MicrosoftAuthErrorCodes
{
    /// <summary>用户尚未完成设备码授权。</summary>
    public const string AuthorizationPending = "authorization_pending";

    /// <summary>轮询间隔过短。</summary>
    public const string SlowDown = "slow_down";

    /// <summary>设备码已过期。</summary>
    public const string ExpiredToken = "expired_token";

    /// <summary>用户拒绝授权。</summary>
    public const string AuthorizationDeclined = "authorization_declined";

    /// <summary>设备码无效。</summary>
    public const string BadVerificationCode = "bad_verification_code";

    /// <summary>刷新令牌无效或已过期。</summary>
    public const string InvalidGrant = "invalid_grant";

    /// <summary>响应缺少必要字段或轮询状态异常。</summary>
    public const string InvalidResponse = "invalid_response";
}

/// <summary>Microsoft 认证流程失败，携带 OAuth 错误码或 XSTS 的 <c>XErr</c> 代码。</summary>
public sealed class MicrosoftAuthException : Exception
{
    /// <summary>创建认证失败异常。</summary>
    /// <param name="code">错误码（如 <c>expired_token</c> 或 <c>XErr 2148916233</c>）。</param>
    /// <param name="message">面向用户的中文错误说明。</param>
    /// <param name="innerException">内部异常；可为 <see langword="null"/>。</param>
    /// <exception cref="ArgumentException"><paramref name="code"/> 为空白时抛出。</exception>
    public MicrosoftAuthException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("认证错误码不能为空。", nameof(code));
        }

        Code = code;
    }

    /// <summary>错误码。</summary>
    public string Code { get; }
}
