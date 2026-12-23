using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>
/// 下载并校验 Minecraft 版本所需文件的安装服务。
/// 版本详情、客户端、资源索引、日志配置、库文件、旧版原生库归档与资源索引引用的资源对象会写入游戏目录，
/// 已存在且 SHA-1 匹配的文件会被复用，损坏或缺失的文件会被重新下载；
/// 旧版资源索引（<c>virtual</c> / <c>map_to_resources</c>）会额外生成对应的资源副本。
/// </summary>
public sealed class VersionInstallService : IVersionInstaller
{
    /// <summary>默认的并发下载数。</summary>
    public const int DefaultMaxConcurrency = 4;

    private const int BufferSize = 81_920;

    private readonly HttpClient _httpClient;
    private readonly PlatformInfo _platform;
    private readonly int _maxConcurrency;
    private readonly LegacyAssetMapper _legacyAssetMapper;

    /// <summary>创建安装服务。</summary>
    /// <param name="httpClient">用于下载文件的 HTTP 客户端，由调用方创建并管理生命周期。</param>
    /// <param name="platform">目标平台；为 <see langword="null"/> 时使用当前运行环境。</param>
    /// <param name="maxConcurrency">并发下载上限，必须大于 0。</param>
    /// <param name="legacyAssetMapper">旧版资源映射器；为 <see langword="null"/> 时使用默认实现。</param>
    public VersionInstallService(
        HttpClient httpClient,
        PlatformInfo? platform = null,
        int maxConcurrency = DefaultMaxConcurrency,
        LegacyAssetMapper? legacyAssetMapper = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (maxConcurrency < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxConcurrency),
                maxConcurrency,
                "最大并发数必须大于 0。");
        }

        _httpClient = httpClient;
        _platform = platform ?? PlatformInfo.Current;
        _maxConcurrency = maxConcurrency;
        _legacyAssetMapper = legacyAssetMapper ?? new LegacyAssetMapper();
    }

    /// <inheritdoc />
    public async Task<VersionInstallResult> InstallAsync(
        VersionEntry version,
        string gameDirectory,
        IProgress<VersionInstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (string.IsNullOrWhiteSpace(gameDirectory))
        {
            throw new ArgumentException("游戏目录不能为空。", nameof(gameDirectory));
        }

        var root = Path.GetFullPath(gameDirectory);
        Directory.CreateDirectory(root);

        var versionJsonRelativePath = VersionPaths.VersionJson(version.Id);
        var versionJsonFullPath = ToFullPath(root, versionJsonRelativePath);

        var (versionJsonBytes, versionJsonDownloaded) = await LoadOrDownloadSmallFileAsync(
            version.Url,
            version.Sha1,
            versionJsonRelativePath,
            versionJsonFullPath,
            cancellationToken);

        var metadata = VersionMetadataParser.Parse(DecodeUtf8(versionJsonBytes));
        var plan = DownloadPlanBuilder.Build(version, metadata, _platform);

        var assetIndexItem = plan.Items.FirstOrDefault(static item => item.Kind == DownloadKind.AssetIndex)
            ?? throw new FormatException("下载计划缺少资源索引项。");
        var assetIndexFullPath = ToFullPath(root, assetIndexItem.RelativePath);
        var (assetIndexBytes, assetIndexDownloaded) = await LoadOrDownloadSmallFileAsync(
            assetIndexItem.Url,
            assetIndexItem.Sha1,
            assetIndexItem.RelativePath,
            assetIndexFullPath,
            cancellationToken);
        var assetIndex = AssetIndexParser.Parse(DecodeUtf8(assetIndexBytes));

        var assetItems = AssetDownloadPlanBuilder.Build(assetIndex);
        var baseWorkItems = plan.Items
            .Where(static item => item.Kind is not (DownloadKind.VersionJson or DownloadKind.AssetIndex))
            .ToList();
        var workItems = baseWorkItems.Concat(assetItems).ToList();
        var totalItems = plan.Items.Count + assetItems.Count;
        var totalBytes = versionJsonBytes.LongLength
            + assetIndexBytes.LongLength
            + baseWorkItems.Sum(static item => item.Size ?? 0)
            + assetItems.Sum(static item => item.Size ?? 0);

        var downloadedFiles = (versionJsonDownloaded ? 1 : 0) + (assetIndexDownloaded ? 1 : 0);
        var reusedFiles = 2 - downloadedFiles;
        long downloadedBytes = (versionJsonDownloaded ? versionJsonBytes.LongLength : 0)
            + (assetIndexDownloaded ? assetIndexBytes.LongLength : 0);
        var completedItems = 2;
        long completedBytes = versionJsonBytes.LongLength + assetIndexBytes.LongLength;
        var progressLock = new object();

        progress?.Report(new VersionInstallProgress(
            1,
            totalItems,
            versionJsonRelativePath,
            versionJsonBytes.LongLength,
            totalBytes));

        void ReportCompleted(DownloadItem item, long itemBytes)
        {
            var completed = Interlocked.Increment(ref completedItems);
            var processed = Interlocked.Add(ref completedBytes, itemBytes);
            lock (progressLock)
            {
                progress?.Report(new VersionInstallProgress(
                    completed,
                    totalItems,
                    item.RelativePath,
                    processed,
                    totalBytes));
            }
        }

        lock (progressLock)
        {
            progress?.Report(new VersionInstallProgress(
                completedItems,
                totalItems,
                assetIndexItem.RelativePath,
                completedBytes,
                totalBytes));
        }

        await Parallel.ForEachAsync(
            workItems,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = _maxConcurrency,
                CancellationToken = cancellationToken,
            },
            async (item, token) =>
            {
                var fullPath = ToFullPath(root, item.RelativePath);
                if (await IsExistingFileValidAsync(fullPath, item.Sha1, token))
                {
                    Interlocked.Increment(ref reusedFiles);
                    ReportCompleted(item, item.Size ?? new FileInfo(fullPath).Length);
                    return;
                }

                var downloadedItemBytes = await DownloadAndVerifyAsync(item, fullPath, token);
                Interlocked.Increment(ref downloadedFiles);
                Interlocked.Add(ref downloadedBytes, downloadedItemBytes);
                ReportCompleted(item, item.Size ?? downloadedItemBytes);
            });

        if (assetIndex.Virtual || assetIndex.MapToResources)
        {
            await _legacyAssetMapper.MapAsync(root, metadata.AssetIndex.Id, assetIndex, cancellationToken);
        }

        return new VersionInstallResult(version.Id, downloadedFiles, reusedFiles, downloadedBytes);
    }

    private async Task<(byte[] Bytes, bool Downloaded)> LoadOrDownloadSmallFileAsync(
        Uri url,
        string expectedSha1,
        string relativePath,
        string fullPath,
        CancellationToken cancellationToken)
    {
        if (File.Exists(fullPath))
        {
            var existingBytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
            if (Sha1Hash.Matches(expectedSha1, Sha1Hash.Compute(existingBytes)))
            {
                return (existingBytes, false);
            }
        }

        byte[] downloadedBytes;
        using (var response = await _httpClient.GetAsync(
                   url,
                   HttpCompletionOption.ResponseHeadersRead,
                   cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            downloadedBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        var actualSha1 = Sha1Hash.Compute(downloadedBytes);
        if (!Sha1Hash.Matches(expectedSha1, actualSha1))
        {
            throw new HashMismatchException(relativePath, expectedSha1, actualSha1);
        }

        await WriteBytesAtomicallyAsync(fullPath, downloadedBytes, cancellationToken);
        return (downloadedBytes, true);
    }

    private async Task<long> DownloadAndVerifyAsync(
        DownloadItem item,
        string fullPath,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = fullPath + ".part";
        long totalBytes = 0;

        try
        {
            using var response = await _httpClient.GetAsync(
                item.Url,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var destination = new FileStream(
                tempPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);

            var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try
            {
                while (true)
                {
                    var read = await source.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    hash.AppendData(buffer, 0, read);
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    totalBytes += read;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            var actualSha1 = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (!Sha1Hash.Matches(item.Sha1, actualSha1))
            {
                throw new HashMismatchException(item.RelativePath, item.Sha1, actualSha1);
            }
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }

        try
        {
            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }

        return totalBytes;
    }

    private static async Task<bool> IsExistingFileValidAsync(
        string fullPath,
        string expectedSha1,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(fullPath))
        {
            return false;
        }

        await using var stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var actualSha1 = await Sha1Hash.ComputeAsync(stream, cancellationToken);
        return Sha1Hash.Matches(expectedSha1, actualSha1);
    }

    private static async Task WriteBytesAtomicallyAsync(
        string fullPath,
        byte[] bytes,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = fullPath + ".part";
        try
        {
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    private static string DecodeUtf8(byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
        {
            span = span[3..];
        }

        return Encoding.UTF8.GetString(span);
    }

    private static string ToFullPath(string root, string relativePath)
    {
        var combined = Path.GetFullPath(
            Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!combined.StartsWith(rootPrefix, comparison))
        {
            throw new FormatException($"文件路径超出游戏目录范围：'{relativePath}'。");
        }

        return combined;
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
}
