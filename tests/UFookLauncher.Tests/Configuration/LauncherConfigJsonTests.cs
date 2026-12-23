using System.Text.Json;
using UFookLauncher.Core.Configuration;
using Xunit;

namespace UFookLauncher.Tests.Configuration;

public class LauncherConfigJsonTests
{
    private static readonly string SampleDirectory = CreateAbsolutePath("ufook-game");

    [Fact]
    public void Serialize_WritesVersionAndGameDirectory()
    {
        var config = new LauncherConfig(SampleDirectory);

        var json = LauncherConfigJson.Serialize(config);

        Assert.Contains("\"version\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"gameDirectory\"", json, StringComparison.Ordinal);
        Assert.Contains(JsonSerializer.Serialize(SampleDirectory), json, StringComparison.Ordinal);
    }

    [Fact]
    public void SerializeAndParse_RoundTripsGameDirectory()
    {
        var config = new LauncherConfig(SampleDirectory);

        var parsed = LauncherConfigJson.Parse(LauncherConfigJson.Serialize(config));

        Assert.Equal(config, parsed);
        Assert.Equal(config.GameDirectory, parsed.GameDirectory);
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
    public void Parse_IgnoresUnknownFields()
    {
        var json = $$"""
            {
              "version": 1,
              "gameDirectory": {{JsonSerializer.Serialize(SampleDirectory)}},
              "theme": "dark",
              "nested": { "enabled": true }
            }
            """;

        var parsed = LauncherConfigJson.Parse(json);

        Assert.Equal(SampleDirectory, parsed.GameDirectory);
    }

    [Theory]
    [MemberData(nameof(InvalidConfigJson))]
    public void Parse_InvalidContent_ThrowsFormatException(string json, string expectedMessage)
    {
        var exception = Assert.Throws<FormatException>(() => LauncherConfigJson.Parse(json));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_RelativeGameDirectory_ReportsFieldName()
    {
        var json = """{ "version": 1, "gameDirectory": "relative/game" }""";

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
        yield return ["""{ "version": 2, "gameDirectory": "/tmp/game" }""", "不支持的启动器配置版本：2"];
        yield return ["""{ "version": "1", "gameDirectory": "/tmp/game" }""", "不是有效的 JSON"];
        yield return ["""{ "version": 1 }""", "gameDirectory 缺失或为空"];
        yield return ["""{ "version": 1, "gameDirectory": "   " }""", "gameDirectory 缺失或为空"];
        yield return ["""{ "version": 1, "gameDirectory": 123 }""", "不是有效的 JSON"];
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
