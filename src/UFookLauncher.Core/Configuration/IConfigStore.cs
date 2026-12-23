namespace UFookLauncher.Core.Configuration;

/// <summary>启动器配置的持久化抽象（实现位于应用层）。</summary>
public interface IConfigStore
{
    /// <summary>加载已保存的配置；文件不存在或内容损坏时返回 <see langword="null"/>。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>已保存的配置，或 <see langword="null"/>。</returns>
    Task<LauncherConfig?> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>保存（覆盖）启动器配置。</summary>
    /// <param name="config">要保存的配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task SaveAsync(LauncherConfig config, CancellationToken cancellationToken = default);
}
