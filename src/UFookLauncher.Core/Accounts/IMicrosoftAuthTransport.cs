namespace UFookLauncher.Core.Accounts;

/// <summary>
/// Microsoft 认证流程各步骤的传输抽象（HTTP 实现位于应用层）。
/// 实现负责请求构造、响应校验，并将 OAuth / XSTS 错误映射为 <see cref="MicrosoftAuthException"/>。
/// </summary>
public interface IMicrosoftAuthTransport
{
    /// <summary>请求设备码挑战。</summary>
    /// <param name="options">认证配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>设备码挑战。</returns>
    Task<DeviceCodeChallenge> RequestDeviceCodeAsync(
        MicrosoftAuthOptions options,
        CancellationToken cancellationToken = default);

    /// <summary>对设备码轮询一次令牌端点。</summary>
    /// <param name="options">认证配置。</param>
    /// <param name="deviceCode">设备码。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>轮询结果；待授权或过快时返回对应状态而非抛出。</returns>
    Task<MicrosoftTokenPollResult> PollTokenAsync(
        MicrosoftAuthOptions options,
        string deviceCode,
        CancellationToken cancellationToken = default);

    /// <summary>使用刷新令牌获取新的 Microsoft 令牌。</summary>
    /// <param name="options">认证配置。</param>
    /// <param name="refreshToken">刷新令牌。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>成功结果（可能不含新刷新令牌）。</returns>
    Task<MicrosoftTokenPollResult> RefreshTokenAsync(
        MicrosoftAuthOptions options,
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>使用 Microsoft 访问令牌完成 Xbox Live 用户认证。</summary>
    /// <param name="microsoftAccessToken">Microsoft 访问令牌。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>Xbox Live 令牌与用户哈希。</returns>
    Task<XboxLiveToken> AuthenticateXboxLiveAsync(
        string microsoftAccessToken,
        CancellationToken cancellationToken = default);

    /// <summary>使用 Xbox Live 令牌完成 XSTS 授权。</summary>
    /// <param name="xboxLiveToken">Xbox Live 令牌。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>XSTS 令牌与用户哈希。</returns>
    Task<XboxXstsToken> AuthorizeXboxXstsAsync(
        string xboxLiveToken,
        CancellationToken cancellationToken = default);

    /// <summary>使用 XSTS 令牌登录 Minecraft 服务。</summary>
    /// <param name="xstsToken">XSTS 令牌。</param>
    /// <param name="userHash">XSTS 用户哈希。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>Minecraft 访问令牌及过期时间。</returns>
    Task<MinecraftAccessToken> LoginMinecraftAsync(
        string xstsToken,
        string userHash,
        CancellationToken cancellationToken = default);

    /// <summary>使用 Minecraft 访问令牌获取玩家档案。</summary>
    /// <param name="minecraftAccessToken">Minecraft 访问令牌。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>玩家档案。</returns>
    Task<PlayerProfile> GetMinecraftProfileAsync(
        string minecraftAccessToken,
        CancellationToken cancellationToken = default);
}
