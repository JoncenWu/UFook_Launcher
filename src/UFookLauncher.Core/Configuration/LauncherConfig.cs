using UFookLauncher.Core.Launch;
using UFookLauncher.Core.Paths;

namespace UFookLauncher.Core.Configuration;

/// <summary>启动器配置：保存游戏目录与启动设置（JVM 内存、自定义参数），后续可扩展其他设置项。</summary>
public sealed record LauncherConfig
{
    /// <summary>创建启动器配置并校验、规范化游戏目录。</summary>
    /// <param name="gameDirectory">游戏目录绝对路径。</param>
    /// <param name="launchSettings">启动设置；为 <see langword="null"/> 时使用默认设置（不覆盖内存、无自定义参数）。</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="gameDirectory"/> 为空、包含非法字符或不是绝对路径时抛出。
    /// </exception>
    public LauncherConfig(string gameDirectory, GameLaunchSettings? launchSettings = null)
    {
        if (!GameDirectoryPath.TryNormalize(gameDirectory, out var normalized, out var error))
        {
            throw new ArgumentException(error, nameof(gameDirectory));
        }

        GameDirectory = normalized;
        LaunchSettings = launchSettings ?? GameLaunchSettings.Default;
    }

    /// <summary>规范化后的游戏目录绝对路径。</summary>
    public string GameDirectory { get; }

    /// <summary>启动设置（JVM 最小 / 最大堆内存与自定义 JVM / 游戏参数）。</summary>
    public GameLaunchSettings LaunchSettings { get; }

    /// <summary>按当前运行环境创建默认配置（使用各平台默认游戏目录与默认启动设置）。</summary>
    /// <returns>默认启动器配置。</returns>
    public static LauncherConfig CreateDefault() =>
        new(GameDirectoryResolver.ResolveForCurrentUser());
}
