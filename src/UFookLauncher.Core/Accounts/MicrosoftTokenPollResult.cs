namespace UFookLauncher.Core.Accounts;

/// <summary>令牌端点单次轮询 / 刷新结果状态。</summary>
public enum MicrosoftTokenPollStatus
{
    /// <summary>已获得令牌。</summary>
    Success,

    /// <summary>用户尚未完成授权，应等待后重试。</summary>
    Pending,

    /// <summary>轮询过快，应增加间隔后重试。</summary>
    SlowDown,
}

/// <summary>令牌端点单次轮询 / 刷新结果。</summary>
/// <param name="Status">结果状态。</param>
/// <param name="AccessToken">Microsoft 访问令牌；仅 <see cref="MicrosoftTokenPollStatus.Success"/> 时存在。</param>
/// <param name="RefreshToken">Microsoft 刷新令牌；仅成功时存在（刷新响应可能不返回新值）。</param>
public sealed record MicrosoftTokenPollResult(
    MicrosoftTokenPollStatus Status,
    string? AccessToken = null,
    string? RefreshToken = null)
{
    /// <summary>用户尚未完成授权。</summary>
    public static MicrosoftTokenPollResult Pending { get; } = new(MicrosoftTokenPollStatus.Pending);

    /// <summary>轮询过快，需增加间隔。</summary>
    public static MicrosoftTokenPollResult SlowDown { get; } = new(MicrosoftTokenPollStatus.SlowDown);
}
