namespace UFookLauncher.Core.Launch;

/// <summary>启动游戏进程并转发日志的抽象（实现位于应用层）。</summary>
public interface IGameLauncher
{
    /// <summary>按启动计划运行游戏进程并等待退出。</summary>
    /// <param name="plan">启动计划。</param>
    /// <param name="logProgress">日志行回调（stdout 与 stderr）；可为 <see langword="null"/>。</param>
    /// <param name="cancellationToken">取消令牌；取消时终止游戏进程树并抛出 <see cref="OperationCanceledException"/>。</param>
    /// <returns>进程退出结果。</returns>
    Task<GameLaunchResult> LaunchAsync(
        GameLaunchPlan plan,
        IProgress<string>? logProgress = null,
        CancellationToken cancellationToken = default);
}
