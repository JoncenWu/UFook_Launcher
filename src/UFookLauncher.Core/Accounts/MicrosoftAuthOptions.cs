namespace UFookLauncher.Core.Accounts;

/// <summary>Microsoft OAuth 登录配置。</summary>
public sealed record MicrosoftAuthOptions
{
    /// <summary>默认作用域：Xbox Live 登录与离线访问（用于获取刷新令牌）。</summary>
    public const string DefaultScope = "XboxLive.signin offline_access";

    /// <summary>提供 Microsoft 登录客户端 ID 的环境变量名称。</summary>
    public const string ClientIdEnvironmentVariable = "UFOOKLAUNCHER_MS_CLIENT_ID";

    /// <summary>创建登录配置。</summary>
    /// <param name="clientId">Azure 应用注册的公共客户端 ID。</param>
    /// <param name="scope">OAuth 作用域，默认 <see cref="DefaultScope"/>。</param>
    /// <exception cref="ArgumentException"><paramref name="clientId"/> 或 <paramref name="scope"/> 为空白时抛出。</exception>
    public MicrosoftAuthOptions(string clientId, string scope = DefaultScope)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new ArgumentException("Microsoft 客户端 ID 不能为空。", nameof(clientId));
        }

        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentException("Microsoft 登录作用域不能为空。", nameof(scope));
        }

        ClientId = clientId.Trim();
        Scope = scope.Trim();
    }

    /// <summary>Azure 应用注册的公共客户端 ID。</summary>
    public string ClientId { get; }

    /// <summary>OAuth 作用域。</summary>
    public string Scope { get; }
}
