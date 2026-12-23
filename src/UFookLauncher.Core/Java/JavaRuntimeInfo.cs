namespace UFookLauncher.Core.Java;

/// <summary>Java 运行时的来源。</summary>
public enum JavaRuntimeSource
{
    /// <summary>从系统环境、<c>JAVA_HOME</c>、<c>PATH</c> 或常见安装目录探测到的运行时。</summary>
    System,

    /// <summary>由启动器下载并管理在游戏目录 <c>runtime/</c> 下的运行时。</summary>
    Managed,
}

/// <summary>可用的 Java 运行时描述。</summary>
public sealed record JavaRuntimeInfo
{
    /// <summary>创建 Java 运行时描述。</summary>
    /// <param name="executablePath">Java 可执行文件的绝对路径。</param>
    /// <param name="version">探测得到的 Java 版本。</param>
    /// <param name="source">运行时来源。</param>
    public JavaRuntimeInfo(string executablePath, JavaVersion version, JavaRuntimeSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(version);
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "未知的 Java 运行时来源。");
        }

        ExecutablePath = executablePath;
        Version = version;
        Source = source;
    }

    /// <summary>Java 可执行文件路径。</summary>
    public string ExecutablePath { get; }

    /// <summary>Java 版本。</summary>
    public JavaVersion Version { get; }

    /// <summary>运行时来源。</summary>
    public JavaRuntimeSource Source { get; }

    /// <summary>主版本号。</summary>
    public int MajorVersion => Version.Major;
}

/// <summary>探测候选：待检测的 Java 可执行文件路径与其预期来源。</summary>
/// <param name="ExecutablePath">Java 可执行文件路径。</param>
/// <param name="Source">候选来源。</param>
public sealed record JavaRuntimeCandidate
{
    /// <summary>创建候选。</summary>
    /// <param name="executablePath">Java 可执行文件路径。</param>
    /// <param name="source">候选来源。</param>
    public JavaRuntimeCandidate(string executablePath, JavaRuntimeSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "未知的 Java 运行时来源。");
        }

        ExecutablePath = executablePath;
        Source = source;
    }

    /// <summary>Java 可执行文件路径。</summary>
    public string ExecutablePath { get; }

    /// <summary>候选来源。</summary>
    public JavaRuntimeSource Source { get; }
}
