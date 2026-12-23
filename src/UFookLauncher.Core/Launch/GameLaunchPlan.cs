namespace UFookLauncher.Core.Launch;

/// <summary>需要在启动前解压到原生库目录的归档（旧版 natives 分类器 JAR）。</summary>
/// <param name="ArchivePath">归档文件的完整路径。</param>
/// <param name="ExcludedPrefixes">解压时需要排除的路径前缀，如 <c>META-INF/</c>。</param>
public sealed record NativeArchive(string ArchivePath, IReadOnlyList<string> ExcludedPrefixes);

/// <summary>组装完成的游戏启动计划。</summary>
/// <param name="JavaExecutablePath">Java 可执行文件路径。</param>
/// <param name="WorkingDirectory">游戏进程工作目录（游戏根目录）。</param>
/// <param name="NativesDirectory">原生库解压目录（<c>versions/{id}/natives</c>）。</param>
/// <param name="AssetIndexPath">资源索引 JSON 的完整路径。</param>
/// <param name="LogConfigPath">日志配置文件完整路径；版本未提供日志配置时为 <see langword="null"/>。</param>
/// <param name="ClasspathEntries">类路径条目（完整路径，库构件在前、客户端 JAR 在后）。</param>
/// <param name="Arguments">传给 Java 的完整参数列表（JVM 参数、主类与游戏参数）。</param>
/// <param name="NativeArchives">需要解压的原生库归档列表。</param>
public sealed record GameLaunchPlan(
    string JavaExecutablePath,
    string WorkingDirectory,
    string NativesDirectory,
    string AssetIndexPath,
    string? LogConfigPath,
    IReadOnlyList<string> ClasspathEntries,
    IReadOnlyList<string> Arguments,
    IReadOnlyList<NativeArchive> NativeArchives);

/// <summary>游戏进程启动结果。</summary>
/// <param name="ExitCode">游戏进程退出码。</param>
public sealed record GameLaunchResult(int ExitCode);
