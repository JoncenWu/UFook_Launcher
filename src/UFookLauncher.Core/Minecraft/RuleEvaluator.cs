using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace UFookLauncher.Core.Minecraft;

/// <summary>运行平台信息，用于求值库条目的适用规则。</summary>
/// <param name="OsName">操作系统名称：<c>windows</c>、<c>osx</c> 或 <c>linux</c>。</param>
/// <param name="Arch">处理器架构的规范名：<c>x86</c>、<c>x64</c>、<c>arm64</c> 或 <c>arm32</c>。</param>
/// <param name="OsVersion">操作系统版本字符串；未知时为 <see langword="null"/>。</param>
public sealed record PlatformInfo(string OsName, string Arch, string? OsVersion = null)
{
    /// <summary>当前运行环境对应的平台信息。</summary>
    public static PlatformInfo Current { get; } = CreateCurrent();

    private static PlatformInfo CreateCurrent()
    {
        var osName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "osx"
            : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "linux"
            : "unknown";

        var arch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X86 => "x86",
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.Arm => "arm32",
            _ => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
        };

        return new PlatformInfo(osName, arch, Environment.OSVersion.Version.ToString());
    }
}

/// <summary>按 Mojang 规则语义求值库条目的平台适用性。</summary>
public static class RuleEvaluator
{
    /// <summary>判断一组规则是否允许当前平台使用该库。</summary>
    /// <param name="rules">库条目的规则列表；为空表示默认允许。</param>
    /// <param name="platform">目标平台信息。</param>
    /// <param name="features">实际启用的 feature 集合；未列出的 feature 视为 <see langword="false"/>。</param>
    /// <returns>允许使用时为 <see langword="true"/>，否则为 <see langword="false"/>。</returns>
    /// <remarks>
    /// 规则按顺序逐条匹配，最后一条匹配的规则决定结果；没有任何规则匹配时默认拒绝。
    /// </remarks>
    public static bool IsAllowed(
        IReadOnlyList<LibraryRule> rules,
        PlatformInfo platform,
        IReadOnlyDictionary<string, bool>? features = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(platform);

        if (rules.Count == 0)
        {
            return true;
        }

        var allowed = false;
        foreach (var rule in rules)
        {
            if (Matches(rule, platform, features))
            {
                allowed = rule.Action == RuleAction.Allow;
            }
        }

        return allowed;
    }

    private static bool Matches(
        LibraryRule rule,
        PlatformInfo platform,
        IReadOnlyDictionary<string, bool>? features)
    {
        if (rule.Os is { } os && !MatchesOs(os, platform))
        {
            return false;
        }

        if (rule.Features is { Count: > 0 } expectedFeatures)
        {
            foreach (var (name, expected) in expectedFeatures)
            {
                var actual = features is not null && features.TryGetValue(name, out var enabled) && enabled;
                if (actual != expected)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool MatchesOs(OsCondition os, PlatformInfo platform)
    {
        if (os.Name is not null
            && !string.Equals(os.Name, platform.OsName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (os.Arch is not null
            && !string.Equals(NormalizeArch(os.Arch), NormalizeArch(platform.Arch), StringComparison.Ordinal))
        {
            return false;
        }

        if (os.Version is not null)
        {
            if (string.IsNullOrEmpty(platform.OsVersion))
            {
                return false;
            }

            try
            {
                if (!Regex.IsMatch(
                        platform.OsVersion,
                        os.Version,
                        RegexOptions.CultureInvariant,
                        TimeSpan.FromSeconds(1)))
                {
                    return false;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeArch(string arch) => arch.Trim().ToLowerInvariant() switch
    {
        "x64" or "amd64" or "x86_64" => "x64",
        "x86" or "i386" or "i686" => "x86",
        "arm64" or "aarch64" => "arm64",
        "arm" or "arm32" => "arm32",
        var other => other,
    };
}
