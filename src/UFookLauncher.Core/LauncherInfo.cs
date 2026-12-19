namespace UFookLauncher.Core;

/// <summary>
/// 启动器的产品级元数据。版本号取自程序集版本（由 <c>Directory.Build.props</c> 中的
/// <c>VersionPrefix</c> 统一提供）。
/// </summary>
public static class LauncherInfo
{
    /// <summary>产品显示名称。</summary>
    public const string Name = "UFook Launcher";

    /// <summary>当前启动器版本，格式为 <c>Major.Minor.Patch</c>。</summary>
    public static string Version =>
        typeof(LauncherInfo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
}
