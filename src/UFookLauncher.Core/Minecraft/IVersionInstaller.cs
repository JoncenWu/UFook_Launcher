namespace UFookLauncher.Core.Minecraft;

/// <summary>版本文件安装（下载与完整性校验）的抽象。</summary>
public interface IVersionInstaller
{
    /// <summary>确保指定版本的必需文件完整存在于游戏目录中。</summary>
    /// <param name="version">要安装的版本条目。</param>
    /// <param name="gameDirectory">游戏根目录。</param>
    /// <param name="progress">进度回调；可为 <see langword="null"/>。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次安装的统计结果。</returns>
    Task<VersionInstallResult> InstallAsync(
        VersionEntry version,
        string gameDirectory,
        IProgress<VersionInstallProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>安装进度快照。</summary>
/// <param name="CompletedItems">已完成（下载并校验或复用）的文件数。</param>
/// <param name="TotalItems">计划中的文件总数。</param>
/// <param name="RelativePath">最近完成的文件相对路径。</param>
/// <param name="CompletedBytes">已完成文件的字节数合计。</param>
/// <param name="TotalBytes">计划文件的字节数合计。</param>
public sealed record VersionInstallProgress(
    int CompletedItems,
    int TotalItems,
    string RelativePath,
    long CompletedBytes,
    long TotalBytes);

/// <summary>安装结果统计。</summary>
/// <param name="VersionId">版本号。</param>
/// <param name="DownloadedFiles">本次实际从网络下载的文件数。</param>
/// <param name="ReusedFiles">本地已存在且校验通过而复用的文件数。</param>
/// <param name="DownloadedBytes">本次实际从网络下载的字节数。</param>
public sealed record VersionInstallResult(
    string VersionId,
    int DownloadedFiles,
    int ReusedFiles,
    long DownloadedBytes)
{
    /// <summary>计划中的文件总数。</summary>
    public int TotalFiles => DownloadedFiles + ReusedFiles;
}
