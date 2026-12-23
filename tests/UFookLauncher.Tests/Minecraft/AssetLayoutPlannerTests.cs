using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class AssetLayoutPlannerTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef01234567";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba98";

    private static AssetIndex CreateIndex(bool isVirtual, bool mapToResources) => new(
        new Dictionary<string, AssetObject>
        {
            ["icons/icon_16x16.png"] = new(HashA, 10),
            ["minecraft/lang/en_US.json"] = new(HashB, 20),
        },
        isVirtual,
        mapToResources);

    [Fact]
    public void Build_WithoutLegacyFlags_ReturnsEmptyList()
    {
        Assert.Empty(AssetLayoutPlanner.Build(CreateIndex(false, false), "19"));
    }

    [Fact]
    public void Build_EmptyObjects_ReturnsEmptyList()
    {
        var index = new AssetIndex(new Dictionary<string, AssetObject>(), Virtual: true, MapToResources: true);

        Assert.Empty(AssetLayoutPlanner.Build(index, "legacy"));
    }

    [Fact]
    public void Build_Virtual_GeneratesVirtualDirectoryCopies()
    {
        var copies = AssetLayoutPlanner.Build(CreateIndex(isVirtual: true, mapToResources: false), "legacy");

        Assert.Equal(
            [
                new LegacyAssetCopy(HashA, "assets/virtual/legacy/icons/icon_16x16.png"),
                new LegacyAssetCopy(HashB, "assets/virtual/legacy/minecraft/lang/en_US.json"),
            ],
            copies);
    }

    [Fact]
    public void Build_MapToResources_GeneratesResourcesDirectoryCopies()
    {
        var copies = AssetLayoutPlanner.Build(CreateIndex(isVirtual: false, mapToResources: true), "pre-1.6");

        Assert.Equal(
            [
                new LegacyAssetCopy(HashA, "resources/icons/icon_16x16.png"),
                new LegacyAssetCopy(HashB, "resources/minecraft/lang/en_US.json"),
            ],
            copies);
    }

    [Fact]
    public void Build_BothFlags_GeneratesBothTargetsPerObject()
    {
        var copies = AssetLayoutPlanner.Build(CreateIndex(isVirtual: true, mapToResources: true), "legacy");

        Assert.Equal(
            [
                new LegacyAssetCopy(HashA, "assets/virtual/legacy/icons/icon_16x16.png"),
                new LegacyAssetCopy(HashA, "resources/icons/icon_16x16.png"),
                new LegacyAssetCopy(HashB, "assets/virtual/legacy/minecraft/lang/en_US.json"),
                new LegacyAssetCopy(HashB, "resources/minecraft/lang/en_US.json"),
            ],
            copies);
    }

    [Fact]
    public void Build_UppercaseHash_IsNormalized()
    {
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon.png"] = new(HashA.ToUpperInvariant(), 10) },
            Virtual: true);

        var copy = Assert.Single(AssetLayoutPlanner.Build(index, "legacy"));

        Assert.Equal(HashA, copy.SourceHash);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../legacy")]
    [InlineData("a/b")]
    [InlineData("legacy:1")]
    public void Build_UnsafeAssetIndexId_ThrowsFormatException(string assetIndexId)
    {
        Assert.Throws<FormatException>(
            () => AssetLayoutPlanner.Build(CreateIndex(isVirtual: true, mapToResources: false), assetIndexId));
    }

    [Fact]
    public void Build_UnsafeObjectName_ThrowsFormatException()
    {
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["../evil.png"] = new(HashA, 10) },
            Virtual: true);

        var ex = Assert.Throws<FormatException>(() => AssetLayoutPlanner.Build(index, "legacy"));

        Assert.Contains("不是安全的相对路径", ex.Message, StringComparison.Ordinal);
    }
}
