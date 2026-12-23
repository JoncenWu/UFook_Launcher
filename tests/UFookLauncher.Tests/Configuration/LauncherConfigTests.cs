using UFookLauncher.Core.Configuration;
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
    }

    [Fact]
    public void RecordEquality_ComparesNormalizedPath()
    {
        var expected = CreateAbsolutePath("ufook-game");

        var first = new LauncherConfig(expected);
        var second = new LauncherConfig($"{expected}{Path.DirectorySeparatorChar}");

        Assert.Equal(first, second);
    }

    private static string CreateAbsolutePath(string leaf)
    {
        var path = Path.Combine(Path.GetTempPath(), leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
