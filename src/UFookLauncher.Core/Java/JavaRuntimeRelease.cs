namespace UFookLauncher.Core.Java;

/// <summary>Java 运行时归档类型。</summary>
public enum JavaArchiveKind
{
    /// <summary>ZIP 归档（Windows）。</summary>
    Zip,

    /// <summary>gzip 压缩的 tar 归档（Linux / macOS）。</summary>
    TarGz,
}

/// <summary>可下载的 Java 运行时发行版信息。</summary>
public sealed record JavaRuntimeRelease
{
    /// <summary>创建 Java 运行时发行版信息并校验字段。</summary>
    /// <param name="majorVersion">Java 主版本号，必须大于 0。</param>
    /// <param name="releaseName">发行版名称，如 <c>jdk-21.0.13.1+2</c>。</param>
    /// <param name="archiveUrl">归档下载地址（HTTP 或 HTTPS 绝对地址）。</param>
    /// <param name="archiveSha256">归档的 SHA-256 十六进制摘要（64 位）。</param>
    /// <param name="archiveSize">归档字节数，必须大于 0。</param>
    /// <param name="archiveFileName">归档文件名（不含路径分隔符）。</param>
    /// <param name="archiveKind">归档类型。</param>
    /// <exception cref="ArgumentException">任一字段为空或无效时抛出。</exception>
    public JavaRuntimeRelease(
        int majorVersion,
        string releaseName,
        Uri archiveUrl,
        string archiveSha256,
        long archiveSize,
        string archiveFileName,
        JavaArchiveKind archiveKind)
    {
        if (majorVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(majorVersion), majorVersion, "Java 主版本号必须大于 0。");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(releaseName);
        ArgumentNullException.ThrowIfNull(archiveUrl);
        if (!archiveUrl.IsAbsoluteUri
            || (archiveUrl.Scheme != Uri.UriSchemeHttp && archiveUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"Java 运行时归档地址必须为 HTTP 或 HTTPS 绝对地址：'{archiveUrl}'。", nameof(archiveUrl));
        }

        if (archiveSha256 is not { Length: 64 })
        {
            throw new ArgumentException("Java 运行时归档的 SHA-256 必须为 64 位十六进制字符串。", nameof(archiveSha256));
        }

        foreach (var c in archiveSha256)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                throw new ArgumentException("Java 运行时归档的 SHA-256 必须为 64 位十六进制字符串。", nameof(archiveSha256));
            }
        }

        if (archiveSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(archiveSize), archiveSize, "Java 运行时归档大小必须大于 0。");
        }

        if (string.IsNullOrWhiteSpace(archiveFileName)
            || archiveFileName.Contains('/')
            || archiveFileName.Contains('\\')
            || archiveFileName.Contains(':')
            || archiveFileName is "." or "..")
        {
            throw new ArgumentException($"Java 运行时归档文件名无效：'{archiveFileName}'。", nameof(archiveFileName));
        }

        if (!Enum.IsDefined(archiveKind))
        {
            throw new ArgumentOutOfRangeException(nameof(archiveKind), archiveKind, "未知的归档类型。");
        }

        MajorVersion = majorVersion;
        ReleaseName = releaseName;
        ArchiveUrl = archiveUrl;
        ArchiveSha256 = archiveSha256.ToLowerInvariant();
        ArchiveSize = archiveSize;
        ArchiveFileName = archiveFileName;
        ArchiveKind = archiveKind;
    }

    /// <summary>Java 主版本号。</summary>
    public int MajorVersion { get; }

    /// <summary>发行版名称。</summary>
    public string ReleaseName { get; }

    /// <summary>归档下载地址。</summary>
    public Uri ArchiveUrl { get; }

    /// <summary>归档的 SHA-256 摘要（小写十六进制）。</summary>
    public string ArchiveSha256 { get; }

    /// <summary>归档字节数。</summary>
    public long ArchiveSize { get; }

    /// <summary>归档文件名。</summary>
    public string ArchiveFileName { get; }

    /// <summary>归档类型。</summary>
    public JavaArchiveKind ArchiveKind { get; }
}
