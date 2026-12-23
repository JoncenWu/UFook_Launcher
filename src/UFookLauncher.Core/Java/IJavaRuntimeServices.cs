using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Core.Java;

/// <summary>为指定主版本与平台查询最新 Java 运行时发行版（实现位于应用层）。</summary>
public interface IJavaRuntimeSource
{
    /// <summary>查询最新发行版。</summary>
    /// <param name="majorVersion">Java 主版本号，必须大于 0。</param>
    /// <param name="platform">目标平台。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>主版本匹配的最新发行版；没有可用发行版时返回 <see langword="null"/>。</returns>
    Task<JavaRuntimeRelease?> FindLatestAsync(
        int majorVersion,
        PlatformInfo platform,
        CancellationToken cancellationToken = default);
}

/// <summary>探测指定 Java 可执行文件的版本（实现位于应用层）。</summary>
public interface IJavaRuntimeProbe
{
    /// <summary>运行 <c>java -version</c> 并解析版本。</summary>
    /// <param name="executablePath">Java 可执行文件路径。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>版本；进程失败、超时或输出无法解析时返回 <see langword="null"/>。</returns>
    Task<JavaVersion?> ProbeAsync(string executablePath, CancellationToken cancellationToken = default);
}

/// <summary>探测本机 Java 运行时（实现位于应用层）。</summary>
public interface IJavaRuntimeDetector
{
    /// <summary>收集并探测可用的 Java 运行时。</summary>
    /// <param name="gameDirectory">游戏目录；提供时同时扫描其托管 <c>runtime/</c> 目录。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>探测成功的运行时列表。</returns>
    Task<IReadOnlyList<JavaRuntimeInfo>> DetectAsync(
        string? gameDirectory = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Java 运行时安装阶段。</summary>
public enum JavaRuntimeInstallStage
{
    /// <summary>检查已有托管运行时。</summary>
    Checking,

    /// <summary>查询可下载发行版。</summary>
    Resolving,

    /// <summary>下载归档。</summary>
    Downloading,

    /// <summary>校验归档 SHA-256。</summary>
    Verifying,

    /// <summary>解压归档。</summary>
    Extracting,

    /// <summary>探测已解压运行时。</summary>
    Probing,

    /// <summary>安装完成。</summary>
    Completed,
}

/// <summary>Java 运行时安装进度快照。</summary>
/// <param name="Percent">进度百分比（0–100）。</param>
/// <param name="Stage">当前阶段。</param>
public sealed record JavaRuntimeInstallProgress(int Percent, JavaRuntimeInstallStage Stage);

/// <summary>Java 运行时下载与安装的抽象（实现位于应用层）。</summary>
public interface IJavaRuntimeInstaller
{
    /// <summary>确保指定主版本的托管 Java 运行时可用；已存在且有效时直接复用。</summary>
    /// <param name="majorVersion">所需 Java 主版本号，必须大于 0。</param>
    /// <param name="gameDirectory">游戏目录，托管运行时写入其下 <c>runtime/java-{major}</c>。</param>
    /// <param name="progress">进度回调；可为 <see langword="null"/>。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>可用的托管运行时信息。</returns>
    Task<JavaRuntimeInfo> EnsureInstalledAsync(
        int majorVersion,
        string gameDirectory,
        IProgress<JavaRuntimeInstallProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
