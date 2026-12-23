using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Core.Java;

/// <summary>按版本要求选择 Java 运行时（纯函数）。</summary>
public static class JavaRuntimeSelector
{
    /// <summary>版本详情未提供 <c>javaVersion</c> 时的默认主版本（旧版本默认 Java 8）。</summary>
    public const int DefaultMajorVersion = 8;

    /// <summary>从版本详情中获取所需的 Java 主版本。</summary>
    /// <param name="metadata">版本详情。</param>
    /// <returns>所需主版本；未提供 <c>javaVersion</c> 时为 8。</returns>
    public static int GetRequiredMajorVersion(VersionMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return metadata.JavaVersion?.MajorVersion ?? DefaultMajorVersion;
    }

    /// <summary>
    /// 从候选运行时中选择与主版本要求匹配的运行时：仅匹配完全相同的主版本，
    /// 同主版本优先较高版本，版本相同时优先启动器托管运行时。
    /// </summary>
    /// <param name="requiredMajorVersion">所需 Java 主版本号。</param>
    /// <param name="runtimes">已探测到的运行时列表。</param>
    /// <returns>匹配的运行时；没有匹配时返回 <see langword="null"/>。</returns>
    public static JavaRuntimeInfo? Select(int requiredMajorVersion, IReadOnlyList<JavaRuntimeInfo> runtimes)
    {
        if (requiredMajorVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requiredMajorVersion),
                requiredMajorVersion,
                "Java 主版本号必须大于 0。");
        }

        ArgumentNullException.ThrowIfNull(runtimes);

        JavaRuntimeInfo? best = null;
        foreach (var runtime in runtimes)
        {
            if (runtime.MajorVersion != requiredMajorVersion)
            {
                continue;
            }

            if (best is null)
            {
                best = runtime;
                continue;
            }

            var comparison = runtime.Version.CompareTo(best.Version);
            if (comparison > 0
                || (comparison == 0
                    && runtime.Source == JavaRuntimeSource.Managed
                    && best.Source != JavaRuntimeSource.Managed))
            {
                best = runtime;
            }
        }

        return best;
    }
}
