using System.Globalization;

namespace UFookLauncher.Core.Launch;

/// <summary>游戏启动设置：JVM 最小 / 最大堆内存与自定义 JVM / 游戏参数。</summary>
public sealed record GameLaunchSettings
{
    /// <summary>允许配置的最小堆内存下限（MB）。</summary>
    public const int MinimumMemoryMegabytesLimit = 64;

    /// <summary>允许配置的最大堆内存上限（MB）。</summary>
    public const int MaximumMemoryMegabytesLimit = 1_048_576;

    /// <summary>默认启动设置：不覆盖内存，不附加自定义参数。</summary>
    public static GameLaunchSettings Default { get; } = new();

    /// <summary>创建启动设置并校验内存范围、最小 / 最大内存关系与自定义参数格式。</summary>
    /// <param name="minimumMemoryMegabytes">JVM 最小堆内存（`-Xms`，MB）；为 <see langword="null"/> 时不指定。</param>
    /// <param name="maximumMemoryMegabytes">JVM 最大堆内存（`-Xmx`，MB）；为 <see langword="null"/> 时不指定。</param>
    /// <param name="extraJvmArguments">追加在版本 JVM 参数之后的自定义参数文本；空白视为未设置。</param>
    /// <param name="extraGameArguments">追加在版本游戏参数之后的自定义参数文本；空白视为未设置。</param>
    /// <exception cref="ArgumentException">
    /// 内存值超出 <see cref="MinimumMemoryMegabytesLimit"/>–<see cref="MaximumMemoryMegabytesLimit"/>、
    /// 最小内存大于最大内存、自定义参数包含换行符 / 空字符或引号未闭合时抛出。
    /// </exception>
    public GameLaunchSettings(
        int? minimumMemoryMegabytes = null,
        int? maximumMemoryMegabytes = null,
        string? extraJvmArguments = null,
        string? extraGameArguments = null)
    {
        ValidateMemory(minimumMemoryMegabytes, "最小内存");
        ValidateMemory(maximumMemoryMegabytes, "最大内存");
        if (minimumMemoryMegabytes > maximumMemoryMegabytes)
        {
            throw new ArgumentException("最小内存不能大于最大内存。");
        }

        MinimumMemoryMegabytes = minimumMemoryMegabytes;
        MaximumMemoryMegabytes = maximumMemoryMegabytes;
        ExtraJvmArguments = NormalizeArguments(extraJvmArguments, "自定义 JVM 参数");
        ExtraGameArguments = NormalizeArguments(extraGameArguments, "自定义游戏参数");
    }

    /// <summary>JVM 最小堆内存（MB）；未配置时为 <see langword="null"/>。</summary>
    public int? MinimumMemoryMegabytes { get; }

    /// <summary>JVM 最大堆内存（MB）；未配置时为 <see langword="null"/>。</summary>
    public int? MaximumMemoryMegabytes { get; }

    /// <summary>去除首尾空白后的自定义 JVM 参数文本；未配置时为空字符串。</summary>
    public string ExtraJvmArguments { get; }

    /// <summary>去除首尾空白后的自定义游戏参数文本；未配置时为空字符串。</summary>
    public string ExtraGameArguments { get; }

    /// <summary>是否未配置任何内存或自定义参数。</summary>
    public bool IsDefault =>
        MinimumMemoryMegabytes is null
        && MaximumMemoryMegabytes is null
        && ExtraJvmArguments.Length == 0
        && ExtraGameArguments.Length == 0;

    /// <summary>从输入文本解析启动设置。</summary>
    /// <param name="minimumMemoryMegabytesText">最小内存输入文本；空白表示不指定。</param>
    /// <param name="maximumMemoryMegabytesText">最大内存输入文本；空白表示不指定。</param>
    /// <param name="extraJvmArguments">自定义 JVM 参数文本。</param>
    /// <param name="extraGameArguments">自定义游戏参数文本。</param>
    /// <param name="settings">解析成功时的启动设置；失败时为 <see langword="null"/>。</param>
    /// <param name="error">解析失败时的中文原因说明；成功时为 <see langword="null"/>。</param>
    /// <returns>解析成功返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool TryParse(
        string? minimumMemoryMegabytesText,
        string? maximumMemoryMegabytesText,
        string? extraJvmArguments,
        string? extraGameArguments,
        out GameLaunchSettings? settings,
        out string? error)
    {
        settings = null;
        if (!TryParseMemory(minimumMemoryMegabytesText, "最小内存", out var minimum, out error)
            || !TryParseMemory(maximumMemoryMegabytesText, "最大内存", out var maximum, out error))
        {
            return false;
        }

        try
        {
            settings = new GameLaunchSettings(minimum, maximum, extraJvmArguments, extraGameArguments);
            error = null;
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool TryParseMemory(string? text, string label, out int? megabytes, out string? error)
    {
        megabytes = null;
        error = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        if (!int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value is < MinimumMemoryMegabytesLimit or > MaximumMemoryMegabytesLimit)
        {
            error = $"{label}必须为 {MinimumMemoryMegabytesLimit}–{MaximumMemoryMegabytesLimit} 之间的整数（MB）。";
            return false;
        }

        megabytes = value;
        return true;
    }

    private static void ValidateMemory(int? megabytes, string label)
    {
        if (megabytes is < MinimumMemoryMegabytesLimit or > MaximumMemoryMegabytesLimit)
        {
            throw new ArgumentException(
                $"{label}必须为 {MinimumMemoryMegabytesLimit}–{MaximumMemoryMegabytesLimit} 之间的整数（MB）。");
        }
    }

    private static string NormalizeArguments(string? arguments, string label)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return string.Empty;
        }

        if (arguments.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0)
        {
            throw new ArgumentException($"{label}不能包含换行符或空字符。");
        }

        var normalized = arguments.Trim();
        try
        {
            _ = ArgumentLineSplitter.Split(normalized);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException($"{label}中的引号未闭合。", ex);
        }

        return normalized;
    }
}
