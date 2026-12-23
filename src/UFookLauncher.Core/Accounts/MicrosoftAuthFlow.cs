namespace UFookLauncher.Core.Accounts;

/// <summary>
/// Microsoft 设备码登录与令牌刷新编排：轮询令牌、推进 Xbox Live → XSTS → Minecraft 登录 → 档案，
/// 产出可持久化的账户会话。网络访问由 <see cref="IMicrosoftAuthTransport"/> 承担。
/// </summary>
public sealed class MicrosoftAuthFlow
{
    private static readonly TimeSpan DefaultPollingInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SlowDownIncrement = TimeSpan.FromSeconds(5);

    private readonly IMicrosoftAuthTransport _transport;
    private readonly MicrosoftAuthOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    /// <summary>创建认证流程编排器。</summary>
    /// <param name="transport">各步骤的传输实现。</param>
    /// <param name="options">认证配置。</param>
    /// <param name="delay">等待函数，默认使用 <see cref="Task.Delay(TimeSpan, CancellationToken)"/>；用于测试注入。</param>
    public MicrosoftAuthFlow(
        IMicrosoftAuthTransport transport,
        MicrosoftAuthOptions options,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(options);
        _transport = transport;
        _options = options;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>仅请求设备码挑战，不开始轮询。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>设备码挑战。</returns>
    public Task<DeviceCodeChallenge> RequestDeviceCodeAsync(CancellationToken cancellationToken = default) =>
        _transport.RequestDeviceCodeAsync(_options, cancellationToken);

    /// <summary>执行完整的设备码登录：请求设备码、通知调用方展示提示、轮询令牌并完成后续认证。</summary>
    /// <param name="onChallenge">拿到设备码后、开始轮询前的回调；可为 <see langword="null"/>。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>Microsoft 账户会话。</returns>
    public async Task<AccountSession> SignInAsync(
        Action<DeviceCodeChallenge>? onChallenge = null,
        CancellationToken cancellationToken = default)
    {
        var challenge = await _transport.RequestDeviceCodeAsync(_options, cancellationToken);
        onChallenge?.Invoke(challenge);
        return await CompleteSignInAsync(challenge, cancellationToken);
    }

    /// <summary>对已获取的设备码挑战执行轮询并完成后续认证。</summary>
    /// <param name="challenge">设备码挑战。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>Microsoft 账户会话。</returns>
    public async Task<AccountSession> CompleteSignInAsync(
        DeviceCodeChallenge challenge,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        var interval = challenge.Interval > TimeSpan.Zero ? challenge.Interval : DefaultPollingInterval;

        while (true)
        {
            var poll = await _transport.PollTokenAsync(_options, challenge.DeviceCode, cancellationToken);
            switch (poll.Status)
            {
                case MicrosoftTokenPollStatus.Pending:
                    break;

                case MicrosoftTokenPollStatus.SlowDown:
                    interval += SlowDownIncrement;
                    break;

                case MicrosoftTokenPollStatus.Success:
                    if (string.IsNullOrWhiteSpace(poll.AccessToken)
                        || string.IsNullOrWhiteSpace(poll.RefreshToken))
                    {
                        throw new MicrosoftAuthException(
                            MicrosoftAuthErrorCodes.InvalidResponse,
                            "Microsoft 令牌响应缺少访问令牌或刷新令牌。");
                    }

                    return await CompleteWithMicrosoftTokensAsync(
                        poll.AccessToken,
                        poll.RefreshToken,
                        cancellationToken);

                default:
                    throw new MicrosoftAuthException(
                        MicrosoftAuthErrorCodes.InvalidResponse,
                        $"未知的令牌轮询状态：{poll.Status}。");
            }

            await _delay(interval, cancellationToken);
        }
    }

    /// <summary>使用会话中的刷新令牌重新获取 Microsoft 令牌，并重走后续认证步骤。</summary>
    /// <param name="session">已保存的 Microsoft 账户会话。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新后的账户会话（刷新令牌未轮换时沿用旧值）。</returns>
    /// <exception cref="ArgumentException">会话不是 Microsoft 账户或缺少刷新令牌时抛出。</exception>
    public async Task<AccountSession> RefreshAsync(
        AccountSession session,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Kind != AccountKind.Microsoft)
        {
            throw new ArgumentException("仅 Microsoft 账户支持刷新令牌。", nameof(session));
        }

        if (string.IsNullOrWhiteSpace(session.RefreshToken))
        {
            throw new ArgumentException("Microsoft 账户会话缺少刷新令牌。", nameof(session));
        }

        var poll = await _transport.RefreshTokenAsync(_options, session.RefreshToken, cancellationToken);
        if (poll.Status != MicrosoftTokenPollStatus.Success || string.IsNullOrWhiteSpace(poll.AccessToken))
        {
            throw new MicrosoftAuthException(
                MicrosoftAuthErrorCodes.InvalidResponse,
                "Microsoft 刷新令牌响应无效。");
        }

        var refreshToken = string.IsNullOrWhiteSpace(poll.RefreshToken)
            ? session.RefreshToken
            : poll.RefreshToken;

        return await CompleteWithMicrosoftTokensAsync(poll.AccessToken, refreshToken, cancellationToken);
    }

    private async Task<AccountSession> CompleteWithMicrosoftTokensAsync(
        string microsoftAccessToken,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var xboxLive = await _transport.AuthenticateXboxLiveAsync(microsoftAccessToken, cancellationToken);
        var xsts = await _transport.AuthorizeXboxXstsAsync(xboxLive.Token, cancellationToken);
        var minecraft = await _transport.LoginMinecraftAsync(xsts.Token, xsts.UserHash, cancellationToken);
        var profile = await _transport.GetMinecraftProfileAsync(minecraft.AccessToken, cancellationToken);

        return new AccountSession(
            AccountKind.Microsoft,
            profile,
            refreshToken,
            minecraft.AccessToken,
            minecraft.ExpiresAt);
    }
}
