using System.Runtime.InteropServices;

namespace UFookLauncher.Core.Paths;

/// <summary>用于路径推导的目标操作系统分类。</summary>
public enum OperatingSystemKind
{
    Windows,
    MacOS,
    Linux,
}

/// <summary>
/// 解析 Minecraft 游戏目录（默认为各平台官方启动器使用的数据目录）。
/// 核心逻辑为纯函数，当前用户路径的探测与平台相关的输入分离，便于单元测试。
/// </summary>
public static class GameDirectoryResolver
{
    /// <summary>Windows 下官方启动器使用的游戏目录名。</summary>
    public const string WindowsFolderName = ".minecraft";

    /// <summary>
    /// 根据目标平台与传入的目录推导游戏目录。
    /// </summary>
    /// <param name="os">目标操作系统。</param>
    /// <param name="homeDirectory">当前用户主目录。</param>
    /// <param name="appDataDirectory">
    /// Windows 下的漫游应用数据目录（通常为 <c>%APPDATA%</c>）。
    /// 在 <see cref="OperatingSystemKind.Windows"/> 下为必填项，其他平台忽略。
    /// </param>
    public static string Resolve(OperatingSystemKind os, string homeDirectory, string? appDataDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(homeDirectory);

        return os switch
        {
            OperatingSystemKind.Windows => Path.Combine(
                RequireAppData(appDataDirectory),
                WindowsFolderName),
            OperatingSystemKind.MacOS => Path.Combine(
                homeDirectory,
                "Library",
                "Application Support",
                "minecraft"),
            OperatingSystemKind.Linux => Path.Combine(homeDirectory, ".minecraft"),
            _ => throw new ArgumentOutOfRangeException(nameof(os), os, "不支持的操作系统类型。"),
        };
    }

    /// <summary>按当前运行环境推导默认游戏目录。</summary>
    public static string ResolveForCurrentUser()
    {
        var homeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(homeDirectory))
        {
            throw new InvalidOperationException("无法确定当前用户的主目录。");
        }

        var os = DetectCurrentOperatingSystem();
        var appData = os == OperatingSystemKind.Windows
            ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            : null;

        return Resolve(os, homeDirectory, appData);
    }

    private static OperatingSystemKind DetectCurrentOperatingSystem()
    {
        if (OperatingSystem.IsWindows())
        {
            return OperatingSystemKind.Windows;
        }

        if (OperatingSystem.IsMacOS())
        {
            return OperatingSystemKind.MacOS;
        }

        if (OperatingSystem.IsLinux())
        {
            return OperatingSystemKind.Linux;
        }

        throw new PlatformNotSupportedException(
            $"当前平台不受支持（{RuntimeInformation.OSDescription}）。");
    }

    private static string RequireAppData(string? appDataDirectory)
    {
        if (string.IsNullOrWhiteSpace(appDataDirectory))
        {
            throw new ArgumentException("在 Windows 平台上必须提供应用数据目录（%APPDATA%）。", nameof(appDataDirectory));
        }

        return appDataDirectory;
    }
}
