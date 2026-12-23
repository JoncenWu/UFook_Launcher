using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>
/// 按资源索引的旧版标志生成资源副本：<c>virtual</c> 复制到 <c>assets/virtual/{id}/{资源名}</c>，
/// <c>map_to_resources</c> 复制到游戏目录的 <c>resources/{资源名}</c>。
/// 目标已存在且 SHA-1 与源对象一致时跳过，否则通过 <c>.part</c> 临时文件原子替换。
/// </summary>
public sealed class LegacyAssetMapper
{
    /// <summary>把资源对象映射为旧版所需的目录副本。</summary>
    /// <param name="gameDirectory">游戏根目录。</param>
    /// <param name="assetIndexId">资源索引标识。</param>
    /// <param name="assetIndex">已解析的资源索引。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>映射任务。</returns>
    /// <exception cref="ArgumentException">游戏目录为空时抛出。</exception>
    /// <exception cref="FileNotFoundException">缺少源资源对象文件时抛出。</exception>
    public async Task MapAsync(
        string gameDirectory,
        string assetIndexId,
        AssetIndex assetIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameDirectory);
        ArgumentNullException.ThrowIfNull(assetIndex);

        var copies = AssetLayoutPlanner.Build(assetIndex, assetIndexId);
        if (copies.Count == 0)
        {
            return;
        }

        var root = Path.GetFullPath(gameDirectory);
        foreach (var copy in copies)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var sourceRelativePath = VersionPaths.AssetObject(copy.SourceHash);
            var sourcePath = ToFullPath(root, sourceRelativePath, sourceRelativePath);
            var targetPath = ToFullPath(root, copy.TargetRelativePath, copy.TargetRelativePath);
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException($"缺少资源对象文件：{sourcePath}。", sourcePath);
            }

            if (await MatchesHashAsync(targetPath, copy.SourceHash, cancellationToken))
            {
                continue;
            }

            await CopyAtomicallyAsync(sourcePath, targetPath, cancellationToken);
        }
    }

    private static async Task<bool> MatchesHashAsync(
        string path,
        string expectedSha1,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81_920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var actualSha1 = await Sha1Hash.ComputeAsync(stream, cancellationToken);
        return Sha1Hash.Matches(expectedSha1, actualSha1);
    }

    private static async Task CopyAtomicallyAsync(
        string sourcePath,
        string targetPath,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = targetPath + ".part";
        try
        {
            await using (var source = new FileStream(
                             sourcePath,
                             FileMode.Open,
                             FileAccess.Read,
                             FileShare.Read,
                             bufferSize: 81_920,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var destination = new FileStream(
                             tempPath,
                             FileMode.Create,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81_920,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await source.CopyToAsync(destination, cancellationToken);
                await destination.FlushAsync(cancellationToken);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    private static string ToFullPath(string root, string relativePath, string displayPath)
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
            throw new FormatException($"文件路径超出游戏目录范围：'{displayPath}'。");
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
