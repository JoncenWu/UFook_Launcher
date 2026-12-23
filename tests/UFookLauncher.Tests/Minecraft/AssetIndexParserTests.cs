using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class AssetIndexParserTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef01234567";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba98";

    private const string ValidIndex = """
        {
          "objects": {
            "minecraft/sounds/a.ogg": { "hash": "0123456789abcdef0123456789abcdef01234567", "size": 1234 },
            "icons/icon_16x16.png": { "hash": "fedcba9876543210fedcba9876543210fedcba98", "size": 0 }
          }
        }
        """;

    [Fact]
    public void Parse_ValidIndex_ReturnsObjectsInOrderAndDefaultFlags()
    {
        var index = AssetIndexParser.Parse(ValidIndex);

        Assert.False(index.Virtual);
        Assert.False(index.MapToResources);
        Assert.Equal(2, index.Objects.Count);
        Assert.Equal(
            ["minecraft/sounds/a.ogg", "icons/icon_16x16.png"],
            index.Objects.Keys);

        var sound = index.Objects["minecraft/sounds/a.ogg"];
        Assert.Equal(HashA, sound.Hash);
        Assert.Equal(1234, sound.Size);

        var icon = index.Objects["icons/icon_16x16.png"];
        Assert.Equal(HashB, icon.Hash);
        Assert.Equal(0, icon.Size);
    }

    [Fact]
    public void Parse_VirtualAndMapToResourcesFlags_AreParsed()
    {
        const string json = """
            {
              "objects": {
                "icons/icon_16x16.png": { "hash": "fedcba9876543210fedcba9876543210fedcba98", "size": 10 }
              },
              "virtual": true,
              "map_to_resources": true
            }
            """;

        var index = AssetIndexParser.Parse(json);

        Assert.True(index.Virtual);
        Assert.True(index.MapToResources);
        Assert.Single(index.Objects);
    }

    [Fact]
    public void Parse_UppercaseHash_IsNormalizedToLowercase()
    {
        const string json = """
            {
              "objects": {
                "icons/icon_16x16.png": { "hash": "FEDCBA9876543210FEDCBA9876543210FEDCBA98", "size": 10 }
              }
            }
            """;

        var index = AssetIndexParser.Parse(json);

        Assert.Equal(HashB, index.Objects["icons/icon_16x16.png"].Hash);
    }

    [Fact]
    public void Parse_EmptyObjects_ReturnsEmptyIndex()
    {
        var index = AssetIndexParser.Parse("""{"objects":{}}""");

        Assert.Empty(index.Objects);
        Assert.False(index.Virtual);
        Assert.False(index.MapToResources);
    }

    [Fact]
    public void Parse_UnknownFields_AreIgnored()
    {
        const string json = """
            {
              "objects": {
                "icons/icon_16x16.png": {
                  "hash": "fedcba9876543210fedcba9876543210fedcba98",
                  "size": 10,
                  "extra": "ignored"
                }
              },
              "unknown": { "nested": true }
            }
            """;

        var index = AssetIndexParser.Parse(json);

        Assert.Single(index.Objects);
        Assert.Equal(10, index.Objects["icons/icon_16x16.png"].Size);
    }

    [Theory]
    [InlineData("", "资源索引内容为空")]
    [InlineData("   ", "资源索引内容为空")]
    [InlineData("null", "资源索引内容为空")]
    [InlineData("{ not json", "资源索引不是有效的 JSON")]
    [InlineData("[]", "资源索引不是有效的 JSON")]
    [InlineData("{}", "资源索引缺少 objects 字段")]
    [InlineData("""{"objects": null}""", "资源索引缺少 objects 字段")]
    [InlineData("""{"objects": []}""", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {"a.png": null}}""", "objects['a.png'] 不能为 null")]
    [InlineData("""{"objects": {"a.png": []}}""", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {"../evil.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "objects['../evil.png'] 不是安全的相对路径")]
    [InlineData("""{"objects": {"/abs.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"a\\b.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"a:b.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"a//b.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"a/./b.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"a/..": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "不是安全的相对路径")]
    [InlineData("""{"objects": {"": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1}}}""", "objects[''] 缺失或为空")]
    [InlineData("""{"objects": {"a.png": {"size": 1}}}""", "objects['a.png'].hash 缺失或为空")]
    [InlineData("""{"objects": {"a.png": {"hash": "", "size": 1}}}""", "objects['a.png'].hash 缺失或为空")]
    [InlineData("""{"objects": {"a.png": {"hash": "abc", "size": 1}}}""", "objects['a.png'].hash 不是有效的 SHA-1 十六进制摘要")]
    [InlineData("""{"objects": {"a.png": {"hash": "zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", "size": 1}}}""", "objects['a.png'].hash 不是有效的 SHA-1 十六进制摘要")]
    [InlineData("""{"objects": {"a.png": {"hash": "0123456789abcdef0123456789abcdef01234567"}}}""", "objects['a.png'].size 缺失")]
    [InlineData("""{"objects": {"a.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": -1}}}""", "objects['a.png'].size 不能为负数")]
    [InlineData("""{"objects": {"a.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": "1"}}}""", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {"a.png": {"hash": "0123456789abcdef0123456789abcdef01234567", "size": 1.5}}}""", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {}, "virtual": "yes"}""", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {}, "map_to_resources": 1}""", "资源索引不是有效的 JSON")]
    public void Parse_InvalidInput_ThrowsFormatException(string json, string expectedMessage)
    {
        var ex = Assert.Throws<FormatException>(() => AssetIndexParser.Parse(json));

        Assert.Contains(expectedMessage, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_InvalidHash_ReportsNestedFieldPath()
    {
        const string json = """
            {
              "objects": {
                "minecraft/sounds/a.ogg": { "hash": "not-a-hash", "size": 1 }
              }
            }
            """;

        var ex = Assert.Throws<FormatException>(() => AssetIndexParser.Parse(json));

        Assert.Contains("objects['minecraft/sounds/a.ogg'].hash", ex.Message, StringComparison.Ordinal);
    }
}
