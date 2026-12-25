using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Launch;
using UFookLauncher.Core.Paths;
using Xunit;

namespace UFookLauncher.Tests.Configuration;

public class LauncherConfigTests
{
    [Fact]
    public void Constructor_NormalizesGameDirectory()
    {
        var expected = CreateAbsolutePath("ufook-game");

        var config = new LauncherConfig($" {expected}{Path.DirectorySeparatorChar} ");

        Assert.Equal(expected, config.GameDirectory);
    }

    [Fact]
    public void Constructor_WithoutLaunchSettings_UsesDefaultSettings()
    {
        var config = new LauncherConfig(CreateAbsolutePath("ufook-game"));

        Assert.Equal(GameLaunchSettings.Default, config.LaunchSettings);
        Assert.True(config.LaunchSettings.IsDefault);
    }

    [Fact]
    public void Constructor_PreservesLaunchSettings()
    {
        var settings = new GameLaunchSettings(512, 4096, "-XX:+UseG1GC", "--width 1280");

        var config = new LauncherConfig(CreateAbsolutePath("ufook-game"), settings);

        Assert.Same(settings, config.LaunchSettings);
    }

    [Fact]
    public void Constructor_RelativePath_ThrowsArgumentException()
    {
        var exception = Assert.Throws<ArgumentException>(() => new LauncherConfig("relative/game"));

        Assert.Contains("绝对路径", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateDefault_UsesResolvedCurrentUserDirectory()
    {
        var expected = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(GameDirectoryResolver.ResolveForCurrentUser()));

        var config = LauncherConfig.CreateDefault();

        Assert.Equal(expected, config.GameDirectory);
        Assert.True(config.LaunchSettings.IsDefault);
    }

    [Fact]
    public void RecordEquality_ComparesNormalizedPath()
    {
        var expected = CreateAbsolutePath("ufook-game");

        var first = new LauncherConfig(expected);
        var second = new LauncherConfig($"{expected}{Path.DirectorySeparatorChar}");

        Assert.Equal(first, second);
    }

    [Fact]
    public void RecordEquality_IncludesLaunchSettings()
    {
        var directory = CreateAbsolutePath("ufook-game");

        var first = new LauncherConfig(directory, new GameLaunchSettings(512, 4096));
        var same = new LauncherConfig(directory, new GameLaunchSettings(512, 4096));
        var different = new LauncherConfig(directory, new GameLaunchSettings(512, 2048));

        Assert.Equal(first, same);
        Assert.NotEqual(first, different);
    }

    private static string CreateAbsolutePath(string leaf)
    {
        var path = Path.Combine(Path.GetTempPath(), leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
