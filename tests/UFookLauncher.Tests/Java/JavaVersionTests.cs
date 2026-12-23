using UFookLauncher.Core.Java;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class JavaVersionTests
{
    [Theory]
    [InlineData("17.0.9", 17, 0, 9, 0, "17.0.9")]
    [InlineData("21", 21, 0, 0, 0, "21")]
    [InlineData("21.0.13.1", 21, 0, 13, 1, "21.0.13.1")]
    [InlineData("1.8.0_392", 8, 0, 392, 0, "1.8.0_392")]
    [InlineData("1.8.0_392-b08", 8, 0, 392, 0, "1.8.0_392")]
    [InlineData("1.8", 8, 0, 0, 0, "1.8")]
    [InlineData("17.0.9+9", 17, 0, 9, 0, "17.0.9")]
    [InlineData("17-ea", 17, 0, 0, 0, "17")]
    [InlineData("  11.0.21  ", 11, 0, 21, 0, "11.0.21")]
    [InlineData("21_1", 21, 0, 1, 0, "21_1")]
    public void TryParse_ValidVersion_ReturnsNormalizedComponents(
        string text,
        int major,
        int minor,
        int security,
        int patch,
        string displayVersion)
    {
        var succeeded = JavaVersion.TryParse(text, out var version);

        Assert.True(succeeded);
        Assert.NotNull(version);
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(security, version.Security);
        Assert.Equal(patch, version.Patch);
        Assert.Equal(displayVersion, version.DisplayVersion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("java version")]
    [InlineData("0")]
    [InlineData("1.0.0")]
    [InlineData("1.2.3.4.5")]
    [InlineData("-17")]
    public void TryParse_InvalidVersion_ReturnsFalse(string? text)
    {
        var succeeded = JavaVersion.TryParse(text, out var version);

        Assert.False(succeeded);
        Assert.Null(version);
    }

    [Fact]
    public void Parse_InvalidVersion_ThrowsFormatException()
    {
        var exception = Assert.Throws<FormatException>(() => JavaVersion.Parse("invalid"));

        Assert.Contains("invalid", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompareTo_OrdersByComponents()
    {
        var versions = new List<JavaVersion>
        {
            JavaVersion.Parse("8.0.392"),
            JavaVersion.Parse("17.0.9"),
            JavaVersion.Parse("21"),
            JavaVersion.Parse("21.0.2"),
            JavaVersion.Parse("21.0.13.1"),
            JavaVersion.Parse("1.8.0_392"),
        };

        versions.Sort();

        Assert.Equal(
            ["8.0.392", "1.8.0_392", "17.0.9", "21", "21.0.2", "21.0.13.1"],
            versions.Select(static version => version.DisplayVersion));
    }

    [Fact]
    public void Constructor_InvalidComponents_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JavaVersion(0, 0, 0, 0, "0"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JavaVersion(17, -1, 0, 0, "17"));
        Assert.Throws<ArgumentException>(() => new JavaVersion(17, 0, 0, 0, " "));
    }
}
