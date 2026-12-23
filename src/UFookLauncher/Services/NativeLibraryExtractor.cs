using System.IO.Compression;
using UFookLauncher.Core.Launch;

namespace UFookLauncher.Services;

/// <summary>将旧版原生库归档安全解压到原生库目录。</summary>
public sealed class NativeLibraryExtractor
{
    /// <summary>重建原生库目录并解压全部归档。</summary>
    /// <param name="nativesDirectory">原生库目标目录（会被清空后重新创建）。</param>
    /// <param name="archives">待解压的原生库归档列表。</param>
    /// <exception cref="ArgumentException"><paramref name="nativesDirectory"/> 为空时抛出。</exception>
    /// <exception cref="FileNotFoundException">任一归档不存在时抛出。</exception>
    /// <exception cref="InvalidDataException">归档包含绝对路径、盘符或 <c>..</c> 等不安全条目时抛出。</exception>
    public void Extract(string nativesDirectory, IReadOnlyList<NativeArchive> archives)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nativesDirectory);
        ArgumentNullException.ThrowIfNull(archives);

        var destinationRoot = Path.GetFullPath(nativesDirectory);
        if (Directory.Exists(destinationRoot))
        {
            Directory.Delete(destinationRoot, recursive: true);
        }

        Directory.CreateDirectory(destinationRoot);
        var destinationPrefix = destinationRoot.EndsWith(Path.DirectorySeparatorChar)
            ? destinationRoot
            : destinationRoot + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        foreach (var archive in archives)
        {
            if (!File.Exists(archive.ArchivePath))
            {
                throw new FileNotFoundException(
                    $"缺少原生库归档：{archive.ArchivePath}。请先下载并校验版本。",
                    archive.ArchivePath);
            }

            var excludedPrefixes = archive.ExcludedPrefixes
                .Select(static prefix => prefix.Replace('\\', '/'))
                .ToList();
            using var zip = ZipFile.OpenRead(archive.ArchivePath);
            foreach (var entry in zip.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                var entryPath = entry.FullName.Replace('\\', '/');
                if (excludedPrefixes.Any(prefix =>
                        entryPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                ValidateEntryPath(entryPath, archive.ArchivePath);
                var destinationPath = Path.GetFullPath(
                    Path.Combine(destinationRoot, entryPath.Replace('/', Path.DirectorySeparatorChar)));
                if (!destinationPath.StartsWith(destinationPrefix, comparison))
                {
                    throw new InvalidDataException(
                        $"原生库归档 {archive.ArchivePath} 包含越界条目：'{entry.FullName}'。");
                }

                var parent = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                entry.ExtractToFile(destinationPath, overwrite: true);
            }
        }
    }

    private static void ValidateEntryPath(string entryPath, string archivePath)
    {
        if (entryPath.Length == 0 || entryPath.StartsWith('/') || entryPath.Contains(':'))
        {
            throw new InvalidDataException(
                $"原生库归档 {archivePath} 包含不安全的条目：'{entryPath}'。");
        }

        foreach (var segment in entryPath.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..")
            {
                throw new InvalidDataException(
                    $"原生库归档 {archivePath} 包含不安全的条目：'{entryPath}'。");
            }
        }
    }
}
