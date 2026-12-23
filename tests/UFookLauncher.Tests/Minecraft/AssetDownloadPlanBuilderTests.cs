using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class AssetDownloadPlanBuilderTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef01234567";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba98";

    [Fact]
    public void Build_DeduplicatesByHashAndPreservesFirstOccurrenceOrder()
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>
        {
            ["minecraft/sounds/b.ogg"] = new(HashB, 20),
            ["minecraft/lang/en_US.json"] = new(HashA, 10),
            ["minecraft/sounds/b-copy.ogg"] = new(HashB, 20),
        });

        var items = AssetDownloadPlanBuilder.Build(index);

        Assert.Equal(2, items.Count);

        var first = items[0];
        Assert.Equal(DownloadKind.AssetObject, first.Kind);
        Assert.Equal("assets/objects/fe/fedcba9876543210fedcba9876543210fedcba98", first.RelativePath);
        Assert.Equal(
            new Uri("https://resources.download.minecraft.net/fe/fedcba9876543210fedcba9876543210fedcba98"),
            first.Url);
        Assert.Equal(HashB, first.Sha1);
        Assert.Equal(20, first.Size);

        var second = items[1];
        Assert.Equal(DownloadKind.AssetObject, second.Kind);
        Assert.Equal("assets/objects/01/0123456789abcdef0123456789abcdef01234567", second.RelativePath);
        Assert.Equal(
            new Uri("https://resources.download.minecraft.net/01/0123456789abcdef0123456789abcdef01234567"),
            second.Url);
        Assert.Equal(HashA, second.Sha1);
        Assert.Equal(10, second.Size);
    }

    [Fact]
    public void Build_EmptyIndex_ReturnsEmptyList()
    {
        Assert.Empty(AssetDownloadPlanBuilder.Build(new AssetIndex(new Dictionary<string, AssetObject>())));
    }

    [Fact]
    public void Build_UppercaseHash_IsNormalizedInPathUrlAndSha1()
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>
        {
            ["icons/icon.png"] = new(HashB.ToUpperInvariant(), 5),
        });

        var item = Assert.Single(AssetDownloadPlanBuilder.Build(index));

        Assert.Equal(HashB, item.Sha1);
        Assert.Equal("assets/objects/fe/fedcba9876543210fedcba9876543210fedcba98", item.RelativePath);
        Assert.Equal(
            new Uri("https://resources.download.minecraft.net/fe/fedcba9876543210fedcba9876543210fedcba98"),
            item.Url);
    }

    [Fact]
    public void Build_ZeroSizeObject_IsAllowed()
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>
        {
            ["empty.txt"] = new(HashA, 0),
        });

        var item = Assert.Single(AssetDownloadPlanBuilder.Build(index));

        Assert.Equal(0, item.Size);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void Build_InvalidHash_ThrowsFormatExceptionWithFieldPath(string hash)
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>
        {
            ["icons/icon.png"] = new(hash, 5),
        });

        var ex = Assert.Throws<FormatException>(() => AssetDownloadPlanBuilder.Build(index));

        Assert.Contains("objects['icons/icon.png'].hash", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_NegativeSize_ThrowsFormatException()
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>
        {
            ["icons/icon.png"] = new(HashA, -1),
        });

        var ex = Assert.Throws<FormatException>(() => AssetDownloadPlanBuilder.Build(index));

        Assert.Contains("objects['icons/icon.png'].size", ex.Message, StringComparison.Ordinal);
        Assert.Contains("不能为负数", ex.Message, StringComparison.Ordinal);
    }
}
