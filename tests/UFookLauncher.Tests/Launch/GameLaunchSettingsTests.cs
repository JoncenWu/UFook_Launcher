using UFookLauncher.Core.Launch;
using Xunit;

namespace UFookLauncher.Tests.Launch;

public class GameLaunchSettingsTests
{
    [Fact]
    public void Default_HasNoMemoryLimitsOrCustomArguments()
    {
        var settings = GameLaunchSettings.Default;

        Assert.Null(settings.MinimumMemoryMegabytes);
        Assert.Null(settings.MaximumMemoryMegabytes);
        Assert.Equal(string.Empty, settings.ExtraJvmArguments);
        Assert.Equal(string.Empty, settings.ExtraGameArguments);
        Assert.True(settings.IsDefault);
    }

    [Fact]
    public void Constructor_ValidSettings_TrimsArguments()
    {
        var settings = new GameLaunchSettings(512, 4096, "  -XX:+UseG1GC  ", " --width 1280 ");

        Assert.Equal(512, settings.MinimumMemoryMegabytes);
        Assert.Equal(4096, settings.MaximumMemoryMegabytes);
        Assert.Equal("-XX:+UseG1GC", settings.ExtraJvmArguments);
        Assert.Equal("--width 1280", settings.ExtraGameArguments);
        Assert.False(settings.IsDefault);
    }

    [Fact]
    public void Constructor_WhitespaceArguments_NormalizeToEmpty()
    {
        var settings = new GameLaunchSettings(extraJvmArguments: " \t ", extraGameArguments: string.Empty);

        Assert.Equal(string.Empty, settings.ExtraJvmArguments);
        Assert.Equal(string.Empty, settings.ExtraGameArguments);
        Assert.True(settings.IsDefault);
    }

    [Theory]
    [InlineData(64, 64)]
    [InlineData(GameLaunchSettings.MinimumMemoryMegabytesLimit, GameLaunchSettings.MaximumMemoryMegabytesLimit)]
    public void Constructor_MemoryAtBounds_IsAccepted(int minimum, int maximum)
    {
        var settings = new GameLaunchSettings(minimum, maximum);

        Assert.Equal(minimum, settings.MinimumMemoryMegabytes);
        Assert.Equal(maximum, settings.MaximumMemoryMegabytes);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(63)]
    [InlineData(1_048_577)]
    public void Constructor_MinimumMemoryOutOfRange_ThrowsArgumentException(int minimum)
    {
        var exception = Assert.Throws<ArgumentException>(() => new GameLaunchSettings(minimum, null));

        Assert.Contains("最小内存", exception.Message, StringComparison.Ordinal);
        Assert.Contains("64–1048576", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(63)]
    [InlineData(1_048_577)]
    public void Constructor_MaximumMemoryOutOfRange_ThrowsArgumentException(int maximum)
    {
        var exception = Assert.Throws<ArgumentException>(() => new GameLaunchSettings(null, maximum));

        Assert.Contains("最大内存", exception.Message, StringComparison.Ordinal);
        Assert.Contains("64–1048576", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_MinimumGreaterThanMaximum_ThrowsArgumentException()
    {
        var exception = Assert.Throws<ArgumentException>(() => new GameLaunchSettings(2048, 1024));

        Assert.Contains("最小内存不能大于最大内存", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-Xmx1G\n-Dfoo=bar")]
    [InlineData("-Xmx1G\r-Dfoo=bar")]
    [InlineData("-Xmx1G\0-Dfoo=bar")]
    public void Constructor_ArgumentsWithControlCharacters_ThrowArgumentException(string arguments)
    {
        var jvmException = Assert.Throws<ArgumentException>(
            () => new GameLaunchSettings(extraJvmArguments: arguments));
        var gameException = Assert.Throws<ArgumentException>(
            () => new GameLaunchSettings(extraGameArguments: arguments));

        Assert.Contains("自定义 JVM 参数", jvmException.Message, StringComparison.Ordinal);
        Assert.Contains("不能包含换行符或空字符", jvmException.Message, StringComparison.Ordinal);
        Assert.Contains("自定义游戏参数", gameException.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-Dname=\"unterminated")]
    [InlineData("--title 'unterminated")]
    public void Constructor_ArgumentsWithUnterminatedQuote_ThrowArgumentException(string arguments)
    {
        var jvmException = Assert.Throws<ArgumentException>(
            () => new GameLaunchSettings(extraJvmArguments: arguments));
        var gameException = Assert.Throws<ArgumentException>(
            () => new GameLaunchSettings(extraGameArguments: arguments));

        Assert.Contains("自定义 JVM 参数中的引号未闭合", jvmException.Message, StringComparison.Ordinal);
        Assert.Contains("自定义游戏参数中的引号未闭合", gameException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RecordEquality_ComparesMemoryAndArguments()
    {
        var first = new GameLaunchSettings(512, 4096, "-XX:+UseG1GC", "--demo");
        var same = new GameLaunchSettings(512, 4096, " -XX:+UseG1GC ", " --demo ");
        var different = new GameLaunchSettings(512, 4096, "-XX:+UseG1GC", "--demo --extra");

        Assert.Equal(first, same);
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void TryParse_EmptyTexts_ReturnsDefaultSettings()
    {
        var success = GameLaunchSettings.TryParse("  ", null, " ", string.Empty, out var settings, out var error);

        Assert.True(success);
        Assert.Equal(GameLaunchSettings.Default, settings);
        Assert.Null(error);
    }

    [Fact]
    public void TryParse_ValidInputs_ReturnsParsedSettings()
    {
        var success = GameLaunchSettings.TryParse(
            " 512 ",
            "4096",
            " -XX:+UseG1GC -Ddir=\"C:\\Program Files\\Java\" ",
            " --width 1280 --title \"Hello World\" ",
            out var settings,
            out var error);

        Assert.True(success);
        Assert.Null(error);
        Assert.NotNull(settings);
        Assert.Equal(512, settings.MinimumMemoryMegabytes);
        Assert.Equal(4096, settings.MaximumMemoryMegabytes);
        Assert.Equal("-XX:+UseG1GC -Ddir=\"C:\\Program Files\\Java\"", settings.ExtraJvmArguments);
        Assert.Equal("--width 1280 --title \"Hello World\"", settings.ExtraGameArguments);
    }

    [Fact]
    public void TryParse_PartialMemory_AllowsMissingBounds()
    {
        Assert.True(GameLaunchSettings.TryParse(null, "2048", null, null, out var maximumOnly, out _));
        Assert.Null(maximumOnly!.MinimumMemoryMegabytes);
        Assert.Equal(2048, maximumOnly.MaximumMemoryMegabytes);

        Assert.True(GameLaunchSettings.TryParse("256", string.Empty, null, null, out var minimumOnly, out _));
        Assert.Equal(256, minimumOnly!.MinimumMemoryMegabytes);
        Assert.Null(minimumOnly.MaximumMemoryMegabytes);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("63")]
    [InlineData("1.5")]
    [InlineData("+512")]
    [InlineData("12 3")]
    [InlineData("1048577")]
    public void TryParse_InvalidMinimumMemory_ReturnsFalse(string text)
    {
        var success = GameLaunchSettings.TryParse(text, null, null, null, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.Contains("最小内存必须为 64–1048576 之间的整数（MB）", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("1048577")]
    public void TryParse_InvalidMaximumMemory_ReturnsFalse(string text)
    {
        var success = GameLaunchSettings.TryParse(null, text, null, null, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.Contains("最大内存必须为 64–1048576 之间的整数（MB）", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_MinimumGreaterThanMaximum_ReturnsFalse()
    {
        var success = GameLaunchSettings.TryParse("2048", "1024", null, null, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.Contains("最小内存不能大于最大内存", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_UnterminatedQuoteInArguments_ReturnsFalse()
    {
        var jvmSuccess = GameLaunchSettings.TryParse(
            null, null, "-Ddir=\"C:\\Program Files", null, out var jvmSettings, out var jvmError);
        var gameSuccess = GameLaunchSettings.TryParse(
            null, null, null, "--title 'Hello", out var gameSettings, out var gameError);

        Assert.False(jvmSuccess);
        Assert.Null(jvmSettings);
        Assert.Contains("自定义 JVM 参数中的引号未闭合", jvmError, StringComparison.Ordinal);
        Assert.False(gameSuccess);
        Assert.Null(gameSettings);
        Assert.Contains("自定义游戏参数中的引号未闭合", gameError, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_NewlineInArguments_ReturnsFalse()
    {
        var success = GameLaunchSettings.TryParse(
            null, null, "-Xmx1G\n-Dfoo=bar", null, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.Contains("自定义 JVM 参数不能包含换行符或空字符", error, StringComparison.Ordinal);
    }
}
