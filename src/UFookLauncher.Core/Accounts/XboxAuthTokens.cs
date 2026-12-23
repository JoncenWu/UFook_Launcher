namespace UFookLauncher.Core.Accounts;

/// <summary>Xbox Live 用户认证结果。</summary>
/// <param name="Token">Xbox Live 令牌。</param>
/// <param name="UserHash">用户哈希（<c>uhs</c>）。</param>
public sealed record XboxLiveToken(string Token, string UserHash);

/// <summary>XSTS 授权结果。</summary>
/// <param name="Token">XSTS 令牌。</param>
/// <param name="UserHash">用户哈希（<c>uhs</c>）。</param>
public sealed record XboxXstsToken(string Token, string UserHash);

/// <summary>Minecraft 访问令牌及其过期时间。</summary>
/// <param name="AccessToken">Minecraft 访问令牌。</param>
/// <param name="ExpiresAt">令牌过期时间（UTC）。</param>
public sealed record MinecraftAccessToken(string AccessToken, DateTimeOffset ExpiresAt);
