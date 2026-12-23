namespace UFookLauncher.Core.Accounts;

/// <summary>当前账户会话的持久化抽象（实现位于应用层）。</summary>
public interface IAccountStore
{
    /// <summary>加载已保存的账户会话；文件不存在或内容损坏时返回 <see langword="null"/>。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>已保存的会话，或 <see langword="null"/>。</returns>
    Task<AccountSession?> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>保存（覆盖）当前账户会话。</summary>
    /// <param name="session">要保存的账户会话。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task SaveAsync(AccountSession session, CancellationToken cancellationToken = default);

    /// <summary>清除已保存的账户会话。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
