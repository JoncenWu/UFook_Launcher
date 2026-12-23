using UFookLauncher.Core.Java;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class JavaVersionOutputParserTests
{
    [Fact]
    public void TryParse_MicrosoftOpenJdkOutput_ParsesQuotedVersion()
    {
        const string output = """
            openjdk version "25.0.4" 2026-07-21 LTS
            OpenJDK Runtime Environment Microsoft-14670760 (build 25.0.4+7-LTS)
            OpenJDK 64-Bit Server VM Microsoft-14670760 (build 25.0.4+7-LTS, mixed mode, sharing)
            """;

        var succeeded = JavaVersionOutputParser.TryParse(output, out var version);

        Assert.True(succeeded);
        Assert.NotNull(version);
        Assert.Equal(25, version.Major);
        Assert.Equal("25.0.4", version.DisplayVersion);
    }

    [Fact]
    public void TryParse_Java8Output_ParsesLegacyVersion()
    {
        const string output = """
            java version "1.8.0_392"
            Java(TM) SE Runtime Environment (build 1.8.0_392-b08)
            Java HotSpot(TM) 64-Bit Server VM (build 25.392-b08, mixed mode)
            """;

        var succeeded = JavaVersionOutputParser.TryParse(output, out var version);

        Assert.True(succeeded);
        Assert.NotNull(version);
        Assert.Equal(8, version.Major);
        Assert.Equal(392, version.Security);
    }

    [Fact]
    public void TryParse_QuotedVersionWithBuildSuffix_ParsesPrefix()
    {
        const string output = "openjdk version \"21.0.13+10-LTS\" 2026-10-20";

        var succeeded = JavaVersionOutputParser.TryParse(output, out var version);

        Assert.True(succeeded);
        Assert.NotNull(version);
        Assert.Equal(21, version.Major);
        Assert.Equal(13, version.Security);
    }

    [Fact]
    public void TryParse_WithoutQuotes_FallsBackToBareVersion()
    {
        const string output = "openjdk 21.0.2 2024-01-16\nOpenJDK Runtime Environment";

        var succeeded = JavaVersionOutputParser.TryParse(output, out var version);

        Assert.True(succeeded);
        Assert.NotNull(version);
        Assert.Equal("21.0.2", version.DisplayVersion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("java: command not found")]
    [InlineData("version \"unknown\"")]
    public void TryParse_InvalidOutput_ReturnsFalse(string? output)
    {
        var succeeded = JavaVersionOutputParser.TryParse(output, out var version);

        Assert.False(succeeded);
        Assert.Null(version);
    }
}
