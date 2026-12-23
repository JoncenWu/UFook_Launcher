namespace UFookLauncher.Core.Accounts;

/// <summary>当前登录账户的会话记录。</summary>
public sealed record AccountSession
{
    /// <summary>创建账户会话并校验令牌不变量。</summary>
    /// <param name="kind">账户类型。</param>
    /// <param name="profile">玩家档案。</param>
    /// <param name="refreshToken">Microsoft 刷新令牌；离线账户必须为 <see langword="null"/>。</param>
    /// <param name="minecraftAccessToken">Minecraft 访问令牌；可为 <see langword="null"/>。</param>
    /// <param name="minecraftAccessTokenExpiresAt">Minecraft 访问令牌过期时间；与访问令牌同时存在或同时缺失。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> 不是已定义的账户类型时抛出。</exception>
    /// <exception cref="ArgumentException">令牌字段不满足账户类型不变量时抛出。</exception>
    public AccountSession(
        AccountKind kind,
        PlayerProfile profile,
        string? refreshToken = null,
        string? minecraftAccessToken = null,
        DateTimeOffset? minecraftAccessTokenExpiresAt = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的账户类型。");
        }

        if (kind == AccountKind.Offline)
        {
            if (refreshToken is not null
                || minecraftAccessToken is not null
                || minecraftAccessTokenExpiresAt is not null)
            {
                throw new ArgumentException("离线账户不能携带访问令牌。", nameof(refreshToken));
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new ArgumentException("Microsoft 账户必须包含刷新令牌。", nameof(refreshToken));
            }

            if ((minecraftAccessToken is null) != (minecraftAccessTokenExpiresAt is null))
            {
                throw new ArgumentException(
                    "Minecraft 访问令牌与过期时间必须同时提供或同时省略。",
                    nameof(minecraftAccessToken));
            }

            if (minecraftAccessToken is not null && string.IsNullOrWhiteSpace(minecraftAccessToken))
            {
                throw new ArgumentException("Minecraft 访问令牌不能为空白。", nameof(minecraftAccessToken));
            }
        }

        Kind = kind;
        Profile = profile;
        RefreshToken = refreshToken;
        MinecraftAccessToken = minecraftAccessToken;
        MinecraftAccessTokenExpiresAt = minecraftAccessTokenExpiresAt;
    }

    /// <summary>账户类型。</summary>
    public AccountKind Kind { get; }

    /// <summary>玩家档案。</summary>
    public PlayerProfile Profile { get; }

    /// <summary>Microsoft 刷新令牌；离线账户为 <see langword="null"/>。</summary>
    public string? RefreshToken { get; }

    /// <summary>Minecraft 访问令牌；可能为 <see langword="null"/>。</summary>
    public string? MinecraftAccessToken { get; }

    /// <summary>Minecraft 访问令牌过期时间。</summary>
    public DateTimeOffset? MinecraftAccessTokenExpiresAt { get; }

    /// <summary>创建不含令牌的离线账户会话。</summary>
    /// <param name="profile">离线玩家档案。</param>
    /// <returns>离线账户会话。</returns>
    public static AccountSession CreateOffline(PlayerProfile profile) =>
        new(AccountKind.Offline, profile);
}
