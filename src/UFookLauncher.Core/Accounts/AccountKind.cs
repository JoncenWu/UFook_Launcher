namespace UFookLauncher.Core.Accounts;

/// <summary>账户类型。</summary>
public enum AccountKind
{
    /// <summary>离线账户：仅使用本地用户名与派生的离线 UUID。</summary>
    Offline,

    /// <summary>Microsoft 账户：通过 OAuth 设备码流程登录。</summary>
    Microsoft,
}
