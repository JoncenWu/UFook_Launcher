namespace UFookLauncher.Core.Minecraft;

/// <summary>Minecraft 版本详情（对应版本清单条目所指向的版本 JSON）。</summary>
/// <param name="Id">版本号。</param>
/// <param name="Type">版本类型原文，如 <c>release</c>、<c>snapshot</c>。</param>
/// <param name="MainClass">游戏主类名。</param>
/// <param name="Assets">资源版本标识（如 <c>19</c> 或 <c>legacy</c>）。</param>
/// <param name="AssetIndex">资源索引信息。</param>
/// <param name="Client">客户端 JAR 下载信息。</param>
/// <param name="JavaVersion">所需的 Java 运行时信息；旧版本可能不提供。</param>
/// <param name="Libraries">库条目列表，保持版本 JSON 中的原始顺序。</param>
/// <param name="Arguments">现代版本 JSON 的启动参数（JVM 与游戏参数）；旧版本可能缺失。</param>
/// <param name="MinecraftArguments">旧版版本 JSON 的启动参数模板字符串；现代版本可能缺失。</param>
/// <param name="Logging">日志配置；未提供时为 <see langword="null"/>。</param>
public sealed record VersionMetadata(
    string Id,
    string Type,
    string MainClass,
    string Assets,
    AssetIndexInfo AssetIndex,
    DownloadInfo Client,
    JavaVersionInfo? JavaVersion,
    IReadOnlyList<Library> Libraries,
    VersionArguments? Arguments = null,
    string? MinecraftArguments = null,
    VersionLogging? Logging = null);

/// <summary>现代版本 JSON 的启动参数集合。</summary>
/// <param name="Jvm">JVM 参数条目列表，保持 JSON 原始顺序。</param>
/// <param name="Game">游戏参数条目列表，保持 JSON 原始顺序。</param>
public sealed record VersionArguments(
    IReadOnlyList<VersionArgument> Jvm,
    IReadOnlyList<VersionArgument> Game);

/// <summary>单条启动参数项：规则与一个或多个参数值。</summary>
/// <param name="Rules">适用规则；为空表示无条件使用。</param>
/// <param name="Values">参数值列表（字符串条目视为单值列表）。</param>
public sealed record VersionArgument(
    IReadOnlyList<LibraryRule> Rules,
    IReadOnlyList<string> Values);

/// <summary>版本 JSON 的日志配置。</summary>
/// <param name="Client">客户端日志配置。</param>
public sealed record VersionLogging(LoggingClientConfig Client);

/// <summary>客户端日志配置：附加的 JVM 参数模板与配置文件信息。</summary>
/// <param name="Argument">JVM 参数模板，如 <c>-Dlog4j.configurationFile=${path}</c>。</param>
/// <param name="File">日志配置文件信息。</param>
public sealed record LoggingClientConfig(string Argument, LoggingConfigFile File);

/// <summary>日志配置文件信息。</summary>
/// <param name="Id">文件名（同时作为 <c>assets/log_configs/{id}</c> 的文件名）。</param>
/// <param name="Url">下载地址。</param>
/// <param name="Sha1">文件内容的 SHA-1 十六进制摘要（40 位）。</param>
/// <param name="Size">文件字节数。</param>
public sealed record LoggingConfigFile(string Id, Uri Url, string Sha1, long Size);

/// <summary>一个可下载文件的信息。</summary>
/// <param name="Url">下载地址（HTTP 或 HTTPS 绝对地址）。</param>
/// <param name="Sha1">文件内容的 SHA-1 十六进制摘要（40 位）。</param>
/// <param name="Size">文件字节数。</param>
/// <param name="Path">
/// 相对于 <c>libraries</c> 目录的路径（使用 <c>/</c> 分隔）；仅库条目提供，
/// 客户端等固定位置的文件为 <see langword="null"/>。
/// </param>
public sealed record DownloadInfo(Uri Url, string Sha1, long Size, string? Path);

/// <summary>资源索引文件信息。</summary>
/// <param name="Id">资源索引标识，同时作为 <c>assets/indexes/{id}.json</c> 的文件名。</param>
/// <param name="Url">下载地址。</param>
/// <param name="Sha1">文件内容的 SHA-1 十六进制摘要。</param>
/// <param name="Size">文件字节数。</param>
/// <param name="TotalSize">该资源索引下全部资源对象的总字节数；旧版本可能不提供。</param>
public sealed record AssetIndexInfo(string Id, Uri Url, string Sha1, long Size, long? TotalSize);

/// <summary>版本要求的 Java 运行时。</summary>
/// <param name="Component">运行时组件名，如 <c>java-runtime-delta</c>。</param>
/// <param name="MajorVersion">Java 主版本号，如 <c>21</c>。</param>
public sealed record JavaVersionInfo(string Component, int MajorVersion);

/// <summary>版本 JSON 中的一个库条目。</summary>
/// <param name="Name">Maven 坐标，如 <c>com.example:demo:1.0</c>。</param>
/// <param name="Rules">适用平台规则；为空表示所有平台适用。</param>
/// <param name="Downloads">库文件下载信息。</param>
/// <param name="Natives">旧版本格式中操作系统到 natives 分类器键的映射。</param>
/// <param name="ExtractExclude">解压时需要排除的路径前缀；现代版本通常为空。</param>
public sealed record Library(
    string Name,
    IReadOnlyList<LibraryRule> Rules,
    LibraryDownloads Downloads,
    IReadOnlyDictionary<string, string> Natives,
    IReadOnlyList<string> ExtractExclude);

/// <summary>库条目的下载信息。</summary>
/// <param name="Artifact">主构件；旧版本的原生库可能只提供分类器。</param>
/// <param name="Classifiers">分类器到下载信息的映射（如 <c>natives-windows</c>）。</param>
public sealed record LibraryDownloads(
    DownloadInfo? Artifact,
    IReadOnlyDictionary<string, DownloadInfo> Classifiers);

/// <summary>库条目或下载项的平台适用规则。</summary>
/// <param name="Action">匹配后的允许或拒绝动作。</param>
/// <param name="Os">操作系统条件；为空表示不限制操作系统。</param>
/// <param name="Features">feature 条件；为空表示不限制。</param>
public sealed record LibraryRule(
    RuleAction Action,
    OsCondition? Os,
    IReadOnlyDictionary<string, bool>? Features);

/// <summary>规则匹配后执行的动作。</summary>
public enum RuleAction
{
    /// <summary>允许使用该库。</summary>
    Allow,

    /// <summary>拒绝使用该库。</summary>
    Deny,
}

/// <summary>规则中的操作系统条件；各字段为空表示不限制该维度。</summary>
/// <param name="Name">操作系统名称：<c>windows</c>、<c>osx</c> 或 <c>linux</c>。</param>
/// <param name="Version">操作系统版本的正则表达式。</param>
/// <param name="Arch">处理器架构，如 <c>x86</c>、<c>x64</c>、<c>arm64</c>。</param>
public sealed record OsCondition(string? Name, string? Version, string? Arch);
