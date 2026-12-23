namespace UFookLauncher.Core.Java;

/// <summary>指定平台没有可下载的 Java 运行时发行版时抛出的异常。</summary>
public sealed class JavaRuntimeUnavailableException : Exception
{
    /// <summary>创建异常。</summary>
    /// <param name="majorVersion">请求的 Java 主版本号。</param>
    /// <param name="osName">平台操作系统名称。</param>
    /// <param name="architecture">平台架构名称。</param>
    public JavaRuntimeUnavailableException(int majorVersion, string osName, string architecture)
        : base($"未找到适用于当前平台（{osName}/{architecture}）的 Java {majorVersion} 运行时发行版。")
    {
        MajorVersion = majorVersion;
        OsName = osName;
        Architecture = architecture;
    }

    /// <summary>请求的 Java 主版本号。</summary>
    public int MajorVersion { get; }

    /// <summary>平台操作系统名称。</summary>
    public string OsName { get; }

    /// <summary>平台架构名称。</summary>
    public string Architecture { get; }
}

/// <summary>Java 运行时归档的 SHA-256 与清单不一致时抛出的异常。</summary>
public sealed class JavaRuntimeChecksumException : Exception
{
    /// <summary>创建异常。</summary>
    /// <param name="releaseName">发行版名称。</param>
    /// <param name="expectedSha256">期望的 SHA-256 摘要。</param>
    /// <param name="actualSha256">实际计算得到的 SHA-256 摘要。</param>
    public JavaRuntimeChecksumException(string releaseName, string expectedSha256, string actualSha256)
        : base($"Java 运行时 {releaseName} 的 SHA-256 校验失败（期望 {expectedSha256}，实际 {actualSha256}）。")
    {
        ReleaseName = releaseName;
        ExpectedSha256 = expectedSha256;
        ActualSha256 = actualSha256;
    }

    /// <summary>发行版名称。</summary>
    public string ReleaseName { get; }

    /// <summary>期望的 SHA-256 摘要。</summary>
    public string ExpectedSha256 { get; }

    /// <summary>实际计算得到的 SHA-256 摘要。</summary>
    public string ActualSha256 { get; }
}
