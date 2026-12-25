using System.Text.Json;
using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Launch;
using Xunit;

namespace UFookLauncher.Tests.Configuration;

public class LauncherConfigJsonTests
{
    private static readonly string SampleDirectory = CreateAbsolutePath("ufook-game");

    [Fact]
    public void Serialize_WritesCurrentVersionAndGameDirectory()
    {
        var config = new LauncherConfig(SampleDirectory);

        var json = LauncherConfigJson.Serialize(config);

        Assert.Equal(2, LauncherConfigJson.CurrentVersion);
        Assert.Contains("\"version\": 2", json, StringComparison.Ordinal);
        Assert.Contains("\"gameDirectory\"", json, StringComparison.Ordinal);
        Assert.Contains(JsonSerializer.Serialize(SampleDirectory), json, StringComparison.Ordinal);
    }

    [Fact]
    public void Serialize_OmitsUnsetLaunchSettingsFields()
    {
        var config = new LauncherConfig(SampleDirectory);

        var json = LauncherConfigJson.Serialize(config);

        Assert.DoesNotContain("minimumMemoryMegabytes", json, StringComparison.Ordinal);
        Assert.DoesNotContain("maximumMemoryMegabytes", json, StringComparison.Ordinal);
        Assert.DoesNotContain("extraJvmArguments", json, StringComparison.Ordinal);
        Assert.DoesNotContain("extraGameArguments", json, StringComparison.Ordinal);
    }

    [Fact]
    public void SerializeAndParse_RoundTripsGameDirectory()
    {
        var config = new LauncherConfig(SampleDirectory);

        var parsed = LauncherConfigJson.Parse(LauncherConfigJson.Serialize(config));

        Assert.Equal(config, parsed);
        Assert.Equal(config.GameDirectory, parsed.GameDirectory);
        Assert.Equal(GameLaunchSettings.Default, parsed.LaunchSettings);
    }

    [Fact]
    public void SerializeAndParse_RoundTripsLaunchSettings()
    {
        var settings = new GameLaunchSettings(
            512,
            4096,
            "-XX:+UseG1GC -Ddir=\"C:\\Program Files\\Java\"",
            "--width 1280 --title \"Hello World\"");
        var config = new LauncherConfig(SampleDirectory, settings);

        var json = LauncherConfigJson.Serialize(config);
        var parsed = LauncherConfigJson.Parse(json);

        Assert.Equal(config, parsed);
        Assert.Equal(settings, parsed.LaunchSettings);
        Assert.Equal(512, parsed.LaunchSettings.MinimumMemoryMegabytes);
        Assert.Equal(4096, parsed.LaunchSettings.MaximumMemoryMegabytes);
        Assert.Equal("-XX:+UseG1GC -Ddir=\"C:\\Program Files\\Java\"", parsed.LaunchSettings.ExtraJvmArguments);
        Assert.Equal("--width 1280 --title \"Hello World\"", parsed.LaunchSettings.ExtraGameArguments);
    }

    [Fact]
    public void Parse_NormalizesTrailingSeparator()
    {
        var input = SampleDirectory + Path.DirectorySeparatorChar;
        var json = CreateJson(input);

        var parsed = LauncherConfigJson.Parse(json);

        Assert.Equal(SampleDirectory, parsed.GameDirectory);
    }

    [Fact]
    public void Parse_Version1_DefaultsLaunchSettingsEvenIfFieldsPresent()
    {
        var json = $$"""
            {
              "version": 1,
              "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}},
              "minimumMemoryMegabytes": 2048,
              "extraJvmArguments": "-XX:+UseG1GC"
            }
            """;

        var parsed = LauncherConfigJson.Parse(json);

        Assert.Equal(SampleDirectory, parsed.GameDirectory);
        Assert.Equal(GameLaunchSettings.Default, parsed.LaunchSettings);
    }

    [Fact]
    public void Parse_Version2_PartialLaunchSettings_DefaultsMissingFields()
    {
        var json = $$"""
            {
              "version": 2,
              "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}},
              "maximumMemoryMegabytes": 2048,
              "extraGameArguments": "  --demo  "
            }
            """;

        var parsed = LauncherConfigJson.Parse(json);

        Assert.Null(parsed.LaunchSettings.MinimumMemoryMegabytes);
        Assert.Equal(2048, parsed.LaunchSettings.MaximumMemoryMegabytes);
        Assert.Equal(string.Empty, parsed.LaunchSettings.ExtraJvmArguments);
        Assert.Equal("--demo", parsed.LaunchSettings.ExtraGameArguments);
    }

    [Fact]
    public void Parse_IgnoresUnknownFields()
    {
        var json = $$"""
            {
              "version": 2,
              "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}},
              "theme": "dark",
              "nested": { "enabled": true }
            }
            """;

        var parsed = LauncherConfigJson.Parse(json);

        Assert.Equal(SampleDirectory, parsed.GameDirectory);
        Assert.Equal(GameLaunchSettings.Default, parsed.LaunchSettings);
    }

    [Theory]
    [MemberData(nameof(InvalidConfigJson))]
    public void Parse_InvalidContent_ThrowsFormatException(string json, string expectedMessage)
    {
        var exception = Assert.Throws<FormatException>(() => LauncherConfigJson.Parse(json));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Parse_RelativeGameDirectory_ReportsFieldName(int version)
    {
        var json = $$"""{ "version": {{version}}, "gameDirectory": "relative/game" }""";

        var exception = Assert.Throws<FormatException>(() => LauncherConfigJson.Parse(json));

        Assert.Contains("gameDirectory", exception.Message, StringComparison.Ordinal);
        Assert.Contains("绝对路径", exception.Message, StringComparison.Ordinal);
    }

    public static IEnumerable<object[]> InvalidConfigJson()
    {
        yield return [string.Empty, "内容为空"];
        yield return ["   ", "内容为空"];
        yield return ["null", "内容为空"];
        yield return ["{ not valid json", "不是有效的 JSON"];
        yield return ["[]", "不是有效的 JSON"];
        yield return ["""{ "gameDirectory": "/tmp/game" }""", "缺少 version 字段"];
        yield return ["""{ "version": 3, "gameDirectory": "/tmp/game" }""", "不支持的启动器配置版本：3（支持 1 和 2）"];
        yield return ["""{ "version": 0, "gameDirectory": "/tmp/game" }""", "不支持的启动器配置版本：0"];
        yield return ["""{ "version": "1", "gameDirectory": "/tmp/game" }""", "不是有效的 JSON"];
        yield return ["""{ "version": 1 }""", "gameDirectory 缺失或为空"];
        yield return ["""{ "version": 1, "gameDirectory": "   " }""", "gameDirectory 缺失或为空"];
        yield return ["""{ "version": 1, "gameDirectory": 123 }""", "不是有效的 JSON"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "minimumMemoryMegabytes": 63 }""",
            "启动设置无效：最小内存必须为 64–1048576 之间的整数（MB）"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "maximumMemoryMegabytes": 1048577 }""",
            "启动设置无效：最大内存必须为 64–1048576 之间的整数（MB）"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "minimumMemoryMegabytes": 2048, "maximumMemoryMegabytes": 1024 }""",
            "启动设置无效：最小内存不能大于最大内存"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "minimumMemoryMegabytes": "4096" }""",
            "不是有效的 JSON"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "extraJvmArguments": 123 }""",
            "不是有效的 JSON"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "extraJvmArguments": "-Dname=\"unterminated" }""",
            "启动设置无效：自定义 JVM 参数中的引号未闭合"];
        yield return [
            $$"""{ "version": 2, "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}}, "extraGameArguments": "line1\nline2" }""",
            "启动设置无效：自定义游戏参数不能包含换行符或空字符"];
    }

    private static string CreateJson(string gameDirectory) =>
        $$"""
          {
            "version": {{LauncherConfigJson.CurrentVersion}},
            "gameDirectory": {{JsonSerializer.Serialize(gameDirectory)}}
          }
          """;

    private static string CreateAbsolutePath(string leaf)
    {
        var path = Path.Combine(Path.GetTempPath(), leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
