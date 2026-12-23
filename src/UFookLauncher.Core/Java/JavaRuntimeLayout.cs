using System.Globalization;
using UFookLauncher.Core.Paths;

namespace UFookLauncher.Core.Java;

/// <summary>启动器管理的 Java 运行时目录布局。</summary>
public static class JavaRuntimeLayout
{
    /// <summary>游戏目录下存放托管运行时的子目录名。</summary>
    public const string RuntimeFolderName = "runtime";

    /// <summary>托管运行时的相对目录：<c>runtime/java-{major}</c>。</summary>
    /// <param name="majorVersion">Java 主版本号，必须大于 0。</param>
    /// <returns>使用 <c>/</c> 分隔的相对目录。</returns>
    public static string ManagedRuntimeRelativeDirectory(int majorVersion)
    {
        if (majorVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(majorVersion),
                majorVersion,
                "Java 主版本号必须大于 0。");
        }

        return $"{RuntimeFolderName}/java-{majorVersion.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>获取指定平台上的 Java 可执行文件名。</summary>
    /// <param name="os">目标操作系统。</param>
    /// <returns>Windows 下为 <c>java.exe</c>，其余平台为 <c>java</c>。</returns>
    public static string GetJavaExecutableFileName(OperatingSystemKind os) => os switch
    {
        OperatingSystemKind.Windows => "java.exe",
        OperatingSystemKind.MacOS or OperatingSystemKind.Linux => "java",
        _ => throw new ArgumentOutOfRangeException(nameof(os), os, "不支持的操作系统类型。"),
    };

    /// <summary>获取托管运行时目录内 Java 可执行文件的候选相对路径（使用 <c>/</c> 分隔）。</summary>
    /// <param name="os">目标操作系统。</param>
    /// <returns>按优先级排列的相对路径：<c>bin/java(.exe)</c> 与 <c>Contents/Home/bin/java</c>。</returns>
    public static IReadOnlyList<string> GetManagedExecutableRelativePaths(OperatingSystemKind os)
    {
        var executableName = GetJavaExecutableFileName(os);
        return [$"bin/{executableName}", $"Contents/Home/bin/{executableName}"];
    }
}
