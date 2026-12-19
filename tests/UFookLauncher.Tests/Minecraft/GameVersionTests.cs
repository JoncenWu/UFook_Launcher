using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class GameVersionTests
{
    [Theory]
    [InlineData("1.21.4", 1, 21, 4)]
    [InlineData("1.20", 1, 20, 0)]
    [InlineData(" 1.8.9 ", 1, 8, 9)]
    [InlineData("1.21.10", 1, 21, 10)]
    public void TryParse_ValidVersions_ReturnsExpectedParts(string input, int major, int minor, int patch)
    {
        var parsed = GameVersion.TryParse(input, out var version);

        Assert.True(parsed);
        Assert.Equal(new GameVersion(major, minor, patch), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("1.2.3.4")]
    [InlineData("1.-2.3")]
    [InlineData("1.2.x")]
    public void TryParse_InvalidVersions_ReturnsFalse(string input)
    {
        var parsed = GameVersion.TryParse(input, out var version);

        Assert.False(parsed);
        Assert.Equal(default, version);
    }

    [Fact]
    public void Parse_InvalidVersion_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => GameVersion.Parse("latest"));
    }

    [Fact]
    public void CompareTo_OrdersByMajorThenMinorThenPatch()
    {
        var oldest = GameVersion.Parse("1.8.9");
        var middle = GameVersion.Parse("1.20.1");
        var newest = GameVersion.Parse("1.21.4");

        var oldestCopy = GameVersion.Parse("1.8.9");
        var newestCopy = GameVersion.Parse("1.21.4");

        Assert.True(oldest < middle);
        Assert.True(middle < newest);
        Assert.True(newest > oldest);
        Assert.True(newest >= newestCopy);
        Assert.True(oldest <= oldestCopy);
        Assert.Equal(-1, oldest.CompareTo(middle));
        Assert.Equal(0, middle.CompareTo(GameVersion.Parse("1.20.1")));
    }

    [Fact]
    public void ToString_ReturnsThreePartVersion()
    {
        Assert.Equal("1.20.0", GameVersion.Parse("1.20").ToString());
        Assert.Equal("1.21.4", GameVersion.Parse("1.21.4").ToString());
    }
}
