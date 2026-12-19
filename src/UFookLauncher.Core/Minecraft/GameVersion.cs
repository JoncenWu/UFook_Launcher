using System.Globalization;

namespace UFookLauncher.Core.Minecraft;

/// <summary>
/// 表示一个 Minecraft 正式版版本号（如 <c>1.21.4</c>）。
/// 仅支持数字形式的正式版；快照、预发布版与旧版 Alpha/Beta 命名不在解析范围内。
/// </summary>
public readonly record struct GameVersion(int Major, int Minor, int Patch) : IComparable<GameVersion>
{
    /// <summary>尝试解析版本号字符串。允许两段（<c>1.20</c>）或三段（<c>1.21.4</c>）形式。</summary>
    /// <param name="text">待解析的文本，前后空白会被忽略。</param>
    /// <param name="version">解析成功时输出版本；失败时为 <see langword="default"/>。</param>
    public static bool TryParse(string? text, out GameVersion version)
    {
        version = default;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Trim().Split('.');
        if (parts.Length is < 2 or > 3)
        {
            return false;
        }

        if (!TryParsePart(parts[0], out var major) ||
            !TryParsePart(parts[1], out var minor))
        {
            return false;
        }

        var patch = 0;
        if (parts.Length == 3 && !TryParsePart(parts[2], out patch))
        {
            return false;
        }

        version = new GameVersion(major, minor, patch);
        return true;
    }

    /// <summary>解析版本号字符串，格式不合法时抛出 <see cref="FormatException"/>。</summary>
    public static GameVersion Parse(string text)
    {
        if (!TryParse(text, out var version))
        {
            throw new FormatException($"'{text}' 不是有效的 Minecraft 正式版版本号。");
        }

        return version;
    }

    public int CompareTo(GameVersion other)
    {
        var major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        var minor = Minor.CompareTo(other.Minor);
        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    public static bool operator <(GameVersion left, GameVersion right) => left.CompareTo(right) < 0;

    public static bool operator <=(GameVersion left, GameVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >(GameVersion left, GameVersion right) => left.CompareTo(right) > 0;

    public static bool operator >=(GameVersion left, GameVersion right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}";

    private static bool TryParsePart(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
}
