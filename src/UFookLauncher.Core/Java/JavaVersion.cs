using System.Globalization;
using System.Text.RegularExpressions;

namespace UFookLauncher.Core.Java;

/// <summary>
/// Java 版本号：包含主版本、次版本、安全版本、补丁版本与规范化显示文本。
/// </summary>
public sealed record JavaVersion : IComparable<JavaVersion>
{
    private static readonly Regex VersionPattern = new(
        @"^(?<num>\d+(?:\.\d+)*)(?:_(?<update>\d+))?",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>创建 Java 版本号。</summary>
    /// <param name="major">主版本号（如 8、17、21），必须大于 0。</param>
    /// <param name="minor">次版本号。</param>
    /// <param name="security">安全版本号或旧版更新号。</param>
    /// <param name="patch">补丁版本号。</param>
    /// <param name="displayVersion">显示文本，不能为空白。</param>
    public JavaVersion(int major, int minor, int security, int patch, string displayVersion)
    {
        if (major <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(major), major, "Java 主版本号必须大于 0。");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(minor);
        ArgumentOutOfRangeException.ThrowIfNegative(security);
        ArgumentOutOfRangeException.ThrowIfNegative(patch);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayVersion);

        Major = major;
        Minor = minor;
        Security = security;
        Patch = patch;
        DisplayVersion = displayVersion;
    }

    /// <summary>主版本号（旧版 <c>1.8.x</c> 规范化为 <c>8</c>）。</summary>
    public int Major { get; }

    /// <summary>次版本号。</summary>
    public int Minor { get; }

    /// <summary>安全版本号；旧版格式下对应 <c>_</c> 后的更新号。</summary>
    public int Security { get; }

    /// <summary>第四段补丁版本号。</summary>
    public int Patch { get; }

    /// <summary>规范化显示文本（保留 <c>1.8.0_392</c> 等原始数字部分，忽略 <c>+build</c> 等后缀）。</summary>
    public string DisplayVersion { get; }

    /// <summary>解析 Java 版本文本。</summary>
    /// <param name="text">版本文本，如 <c>17.0.9</c>、<c>1.8.0_392</c>、<c>21.0.13+9</c>。</param>
    /// <param name="version">解析得到的版本；失败时为 <see langword="null"/>。</param>
    /// <returns>解析成功时为 <see langword="true"/>。</returns>
    public static bool TryParse(string? text, out JavaVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        Match match;
        try
        {
            match = VersionPattern.Match(text.Trim());
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }

        if (!match.Success)
        {
            return false;
        }

        var parts = match.Groups["num"].Value.Split('.');
        if (parts.Length > 4)
        {
            return false;
        }

        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        var hasUpdate = match.Groups["update"].Success;
        var update = 0;
        if (hasUpdate
            && !int.TryParse(
                match.Groups["update"].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out update))
        {
            return false;
        }

        int major;
        int minor;
        int security;
        int patch;
        if (numbers.Length >= 2 && numbers[0] == 1)
        {
            major = numbers[1];
            minor = numbers.Length > 2 ? numbers[2] : 0;
            security = hasUpdate ? update : 0;
            patch = numbers.Length > 3 ? numbers[3] : 0;
        }
        else
        {
            major = numbers[0];
            minor = numbers.Length > 1 ? numbers[1] : 0;
            security = numbers.Length > 2 ? numbers[2] : hasUpdate ? update : 0;
            patch = numbers.Length > 3 ? numbers[3] : 0;
        }

        if (major <= 0)
        {
            return false;
        }

        var displayVersion = hasUpdate
            ? $"{match.Groups["num"].Value}_{match.Groups["update"].Value}"
            : match.Groups["num"].Value;
        version = new JavaVersion(major, minor, security, patch, displayVersion);
        return true;
    }

    /// <summary>解析 Java 版本文本。</summary>
    /// <param name="text">版本文本。</param>
    /// <returns>解析得到的 Java 版本。</returns>
    /// <exception cref="FormatException">文本为空或不是有效的 Java 版本时抛出。</exception>
    public static JavaVersion Parse(string text)
    {
        if (!TryParse(text, out var version))
        {
            throw new FormatException($"无效的 Java 版本：'{text}'。");
        }

        return version!;
    }

    /// <inheritdoc />
    public int CompareTo(JavaVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var result = Major.CompareTo(other.Major);
        if (result != 0)
        {
            return result;
        }

        result = Minor.CompareTo(other.Minor);
        if (result != 0)
        {
            return result;
        }

        result = Security.CompareTo(other.Security);
        return result != 0 ? result : Patch.CompareTo(other.Patch);
    }
}
