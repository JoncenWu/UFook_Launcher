using System.Buffers;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Core.Paths;

namespace UFookLauncher.Services;

/// <summary>
/// Java 运行时下载与安装服务：复用已有托管运行时，或从配置来源查询、下载并校验 SHA-256 的归档，
/// 解压到 <c>runtime/java-{major}</c> 并探测确认主版本。
/// </summary>
public sealed class JavaRuntimeInstallService : IJavaRuntimeInstaller
{
    private const int BufferSize = 81_920;

    private readonly HttpClient _httpClient;
    private readonly IJavaRuntimeSource _source;
    private readonly IJavaRuntimeProbe _probe;
    private readonly PlatformInfo _platform;

    /// <summary>创建安装服务。</summary>
    /// <param name="httpClient">用于下载运行时归档的 HTTP 客户端，由调用方创建并管理生命周期。</param>
    /// <param name="source">运行时发行版查询来源。</param>
    /// <param name="probe">Java 版本探测实现。</param>
    /// <param name="platform">目标平台；为 <see langword="null"/> 时使用当前运行环境。</param>
    public JavaRuntimeInstallService(
        HttpClient httpClient,
        IJavaRuntimeSource source,
        IJavaRuntimeProbe probe,
        PlatformInfo? platform = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(probe);
        _httpClient = httpClient;
        _source = source;
        _probe = probe;
        _platform = platform ?? PlatformInfo.Current;
    }

    /// <inheritdoc />
    public async Task<JavaRuntimeInfo> EnsureInstalledAsync(
        int majorVersion,
        string gameDirectory,
        IProgress<JavaRuntimeInstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (majorVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(majorVersion), majorVersion, "Java 主版本号必须大于 0。");
        }

        if (string.IsNullOrWhiteSpace(gameDirectory))
        {
            throw new ArgumentException("游戏目录不能为空。", nameof(gameDirectory));
        }

        var operatingSystem = GetOperatingSystemKind(_platform);
        var executableName = JavaRuntimeLayout.GetJavaExecutableFileName(operatingSystem);
        var executableRelativePaths = JavaRuntimeLayout.GetManagedExecutableRelativePaths(operatingSystem);
        var root = Path.GetFullPath(gameDirectory);
        var runtimeRoot = Path.Combine(root, JavaRuntimeLayout.RuntimeFolderName);
        var managedDirectory = Path.Combine(
            root,
            JavaRuntimeLayout.ManagedRuntimeRelativeDirectory(majorVersion)
                .Replace('/', Path.DirectorySeparatorChar));

        Report(progress, 0, JavaRuntimeInstallStage.Checking);
        var existingExecutable = FindExistingExecutable(managedDirectory, executableRelativePaths);
        if (existingExecutable is not null)
        {
            var existingVersion = await _probe.ProbeAsync(existingExecutable, cancellationToken)
                .ConfigureAwait(false);
            if (existingVersion is not null && existingVersion.Major == majorVersion)
            {
                Report(progress, 100, JavaRuntimeInstallStage.Completed);
                return new JavaRuntimeInfo(existingExecutable, existingVersion, JavaRuntimeSource.Managed);
            }
        }

        Report(progress, 5, JavaRuntimeInstallStage.Resolving);
        var release = await _source.FindLatestAsync(majorVersion, _platform, cancellationToken)
            .ConfigureAwait(false);
        if (release is null)
        {
            throw new JavaRuntimeUnavailableException(majorVersion, _platform.OsName, _platform.Arch);
        }

        Directory.CreateDirectory(runtimeRoot);
        var token = Guid.NewGuid().ToString("N");
        var archivePath = Path.Combine(runtimeRoot, $".java-{majorVersion}-{token}.part");
        var stagingDirectory = Path.Combine(runtimeRoot, $".java-{majorVersion}-{token}.staging");

        try
        {
            await DownloadArchiveAsync(release, archivePath, progress, cancellationToken).ConfigureAwait(false);

            Directory.CreateDirectory(stagingDirectory);
            Report(progress, 90, JavaRuntimeInstallStage.Extracting);
            await ExtractAsync(release, archivePath, stagingDirectory, cancellationToken).ConfigureAwait(false);

            var contentRoot = ResolveContentRoot(stagingDirectory);
            var stagingExecutable = FindStagingExecutable(contentRoot, executableRelativePaths, executableName)
                ?? throw new InvalidDataException("Java 运行时归档中未找到 Java 可执行文件。");
            var relativeExecutablePath = Path.GetRelativePath(contentRoot, stagingExecutable);

            if (Directory.Exists(managedDirectory))
            {
                Directory.Delete(managedDirectory, recursive: true);
            }

            Directory.Move(contentRoot, managedDirectory);
            var finalExecutable = Path.Combine(managedDirectory, relativeExecutablePath);
            EnsureExecutablePermissions(finalExecutable, operatingSystem);

            Report(progress, 95, JavaRuntimeInstallStage.Probing);
            var probedVersion = await _probe.ProbeAsync(finalExecutable, cancellationToken)
                .ConfigureAwait(false);
            if (probedVersion is null || probedVersion.Major != majorVersion)
            {
                TryDeleteDirectory(managedDirectory);
                throw new InvalidDataException(
                    $"已安装的 Java 运行时无法运行或主版本与要求的 Java {majorVersion} 不一致。");
            }

            Report(progress, 100, JavaRuntimeInstallStage.Completed);
            return new JavaRuntimeInfo(finalExecutable, probedVersion, JavaRuntimeSource.Managed);
        }
        finally
        {
            TryDeleteFile(archivePath);
            TryDeleteDirectory(stagingDirectory);
        }
    }

    private async Task DownloadArchiveAsync(
        JavaRuntimeRelease release,
        string archivePath,
        IProgress<JavaRuntimeInstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        Report(progress, 10, JavaRuntimeInstallStage.Downloading);

        using var response = await _httpClient.GetAsync(
                release.ArchiveUrl,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var destination = new FileStream(
            archivePath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        long totalBytes = 0;
        var lastPercent = -1;
        try
        {
            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                hash.AppendData(buffer, 0, read);
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                    .ConfigureAwait(false);
                totalBytes += read;

                var percent = release.ArchiveSize > 0
                    ? (int)Math.Clamp(10 + totalBytes * 70.0 / release.ArchiveSize, 10, 80)
                    : 10;
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    Report(progress, percent, JavaRuntimeInstallStage.Downloading);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        Report(progress, 85, JavaRuntimeInstallStage.Verifying);
        var actualSha256 = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (!string.Equals(actualSha256, release.ArchiveSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new JavaRuntimeChecksumException(release.ReleaseName, release.ArchiveSha256, actualSha256);
        }
    }

    private static Task ExtractAsync(
        JavaRuntimeRelease release,
        string archivePath,
        string destinationDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                switch (release.ArchiveKind)
                {
                    case JavaArchiveKind.Zip:
                        ZipFile.ExtractToDirectory(archivePath, destinationDirectory, overwriteFiles: true);
                        break;
                    case JavaArchiveKind.TarGz:
                        using (var file = new FileStream(
                                   archivePath,
                                   FileMode.Open,
                                   FileAccess.Read,
                                   FileShare.Read,
                                   BufferSize,
                                   FileOptions.SequentialScan))
                        using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                        {
                            TarFile.ExtractToDirectory(gzip, destinationDirectory, overwriteFiles: true);
                        }

                        break;
                    default:
                        throw new FormatException($"不支持的 Java 运行时归档类型：{release.ArchiveKind}。");
                }
            },
            cancellationToken);
    }

    private static string ResolveContentRoot(string stagingDirectory)
    {
        var entries = Directory.GetFileSystemEntries(stagingDirectory);
        return entries.Length == 1 && Directory.Exists(entries[0]) ? entries[0] : stagingDirectory;
    }

    private static string? FindExistingExecutable(
        string managedDirectory,
        IReadOnlyList<string> executableRelativePaths)
    {
        if (!Directory.Exists(managedDirectory))
        {
            return null;
        }

        foreach (var relativePath in executableRelativePaths)
        {
            var candidate = Path.Combine(
                managedDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? FindStagingExecutable(
        string contentRoot,
        IReadOnlyList<string> executableRelativePaths,
        string executableName)
    {
        foreach (var relativePath in executableRelativePaths)
        {
            var candidate = Path.Combine(contentRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
            };
            foreach (var path in Directory.EnumerateFiles(contentRoot, executableName, options))
            {
                return path;
            }
        }
        catch (IOException)
        {
            // 解压结果不可遍历时视为未找到。
        }
        catch (UnauthorizedAccessException)
        {
            // 解压结果不可遍历时视为未找到。
        }

        return null;
    }

    private static void EnsureExecutablePermissions(string executablePath, OperatingSystemKind operatingSystem)
    {
        if (operatingSystem == OperatingSystemKind.Windows || OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var mode = File.GetUnixFileMode(executablePath);
            var updated = mode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            if (updated != mode)
            {
                File.SetUnixFileMode(executablePath, updated);
            }
        }
        catch (IOException)
        {
            // 权限调整失败不影响后续探测再给出结论。
        }
        catch (UnauthorizedAccessException)
        {
            // 权限调整失败不影响后续探测再给出结论。
        }
    }

    private static OperatingSystemKind GetOperatingSystemKind(PlatformInfo platform)
    {
        var osName = platform.OsName.Trim().ToLowerInvariant();
        return osName switch
        {
            "windows" => OperatingSystemKind.Windows,
            "osx" => OperatingSystemKind.MacOS,
            "linux" => OperatingSystemKind.Linux,
            _ => throw new NotSupportedException(
                $"当前操作系统 '{platform.OsName}' 不支持安装 Java 运行时。"),
        };
    }

    private static void Report(
        IProgress<JavaRuntimeInstallProgress>? progress,
        int percent,
        JavaRuntimeInstallStage stage)
    {
        progress?.Report(new JavaRuntimeInstallProgress(percent, stage));
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // 清理失败不覆盖原始异常。
        }
        catch (UnauthorizedAccessException)
        {
            // 清理失败不覆盖原始异常。
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // 清理失败不覆盖原始异常。
        }
        catch (UnauthorizedAccessException)
        {
            // 清理失败不覆盖原始异常。
        }
    }
}
