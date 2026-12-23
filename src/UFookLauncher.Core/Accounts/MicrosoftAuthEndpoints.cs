namespace UFookLauncher.Core.Accounts;

/// <summary>Microsoft / Xbox / Minecraft 认证流程使用的端点与固定参数。</summary>
public static class MicrosoftAuthEndpoints
{
    /// <summary>消费者租户设备码端点。</summary>
    public static Uri DeviceCode { get; } =
        new("https://login.microsoftonline.com/consumers/oauth2/v2.0/devicecode");

    /// <summary>消费者租户令牌端点（轮询与刷新共用）。</summary>
    public static Uri Token { get; } = new("https://login.microsoftonline.com/consumers/oauth2/v2.0/token");

    /// <summary>Xbox Live 用户认证端点。</summary>
    public static Uri XboxLiveAuthenticate { get; } = new("https://user.auth.xboxlive.com/user/authenticate");

    /// <summary>Xbox XSTS 授权端点。</summary>
    public static Uri XboxXstsAuthorize { get; } = new("https://xsts.auth.xboxlive.com/xsts/authorize");

    /// <summary>Minecraft 登录端点（Xbox 身份换取 Minecraft 访问令牌）。</summary>
    public static Uri MinecraftLogin { get; } =
        new("https://api.minecraftservices.com/authentication/login_with_xbox");

    /// <summary>Minecraft 档案端点。</summary>
    public static Uri MinecraftProfile { get; } = new("https://api.minecraftservices.com/minecraft/profile");

    /// <summary>设备码授权类型。</summary>
    public const string DeviceCodeGrantType = "urn:ietf:params:oauth:grant-type:device_code";

    /// <summary>Xbox Live 认证依赖方。</summary>
    public const string XboxLiveRelyingParty = "http://auth.xboxlive.com";

    /// <summary>Xbox Live 认证站点名称。</summary>
    public const string XboxLiveSiteName = "user.auth.xboxlive.com";

    /// <summary>XSTS 沙盒标识。</summary>
    public const string XstsSandboxId = "RETAIL";

    /// <summary>Minecraft 服务依赖方。</summary>
    public const string MinecraftRelyingParty = "rp://api.minecraftservices.com/";
}
