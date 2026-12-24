using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class VersionListFilterTests
{
    private static readonly VersionEntry[] Entries =
    [
        CreateEntry("26w01a", "snapshot"),
        CreateEntry("1.21.4", "release"),
        CreateEntry("b1.7.3", "old_beta"),
        CreateEntry("a1.2.6", "old_alpha"),
        CreateEntry("1.20.6", "release"),
        CreateEntry("custom-build", "custom_type"),
    ];

    [Theory]
    [InlineData(VersionTypeSelection.Release, new[] { "1.21.4", "1.20.6" })]
    [InlineData(VersionTypeSelection.Snapshot, new[] { "26w01a" })]
    [InlineData(VersionTypeSelection.OldBeta, new[] { "b1.7.3" })]
    [InlineData(VersionTypeSelection.OldAlpha, new[] { "a1.2.6" })]
    [InlineData(VersionTypeSelection.All, new[] { "26w01a", "1.21.4", "b1.7.3", "a1.2.6", "1.20.6", "custom-build" })]
    public void Filter_ByType_ReturnsMatchingEntriesInOriginalOrder(
        VersionTypeSelection selection,
        string[] expectedIds)
    {
        var result = VersionListFilter.Filter(Entries, searchText: null, selection);

        Assert.Equal(expectedIds, result.Select(static entry => entry.Id));
    }

    [Fact]
    public void Filter_MatchesType_IsCaseInsensitive()
    {
        var entry = CreateEntry("1.21.4", "Release");

        Assert.True(VersionListFilter.MatchesType(entry, VersionTypeSelection.Release));
        Assert.False(VersionListFilter.MatchesType(entry, VersionTypeSelection.Snapshot));
    }

    [Fact]
    public void Filter_UnknownType_OnlyAppearsInAllSelection()
    {
        Assert.Empty(VersionListFilter.Filter([CreateEntry("custom", "custom_type")], null, VersionTypeSelection.Release));
        Assert.Single(VersionListFilter.Filter([CreateEntry("custom", "custom_type")], null, VersionTypeSelection.All));
    }

    [Fact]
    public void Filter_SearchText_MatchesIdContainingKeywordIgnoringCase()
    {
        var result = VersionListFilter.Filter(Entries, "21", VersionTypeSelection.All);

        Assert.Equal(["1.21.4"], result.Select(static entry => entry.Id));

        var caseInsensitive = VersionListFilter.Filter(Entries, "26W", VersionTypeSelection.All);

        Assert.Equal(["26w01a"], caseInsensitive.Select(static entry => entry.Id));
    }

    [Fact]
    public void Filter_SearchTextTrimsWhitespace_BeforeMatching()
    {
        var result = VersionListFilter.Filter(Entries, "  1.20  ", VersionTypeSelection.All);

        Assert.Equal(["1.20.6"], result.Select(static entry => entry.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Filter_BlankSearchText_DoesNotFilterById(string? searchText)
    {
        var result = VersionListFilter.Filter(Entries, searchText, VersionTypeSelection.Release);

        Assert.Equal(["1.21.4", "1.20.6"], result.Select(static entry => entry.Id));
    }

    [Fact]
    public void Filter_NoMatch_ReturnsEmptyList()
    {
        Assert.Empty(VersionListFilter.Filter(Entries, "does-not-exist", VersionTypeSelection.All));
    }

    [Fact]
    public void Filter_EmptyInput_ReturnsEmptyList()
    {
        Assert.Empty(VersionListFilter.Filter([], null, VersionTypeSelection.All));
    }

    [Fact]
    public void Filter_NullEntries_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => VersionListFilter.Filter(null!, null, VersionTypeSelection.Release));
    }

    [Theory]
    [InlineData("release", "正式版")]
    [InlineData("snapshot", "快照")]
    [InlineData("old_beta", "旧版 Beta")]
    [InlineData("old_alpha", "旧版 Alpha")]
    [InlineData("RELEASE", "正式版")]
    [InlineData("custom_type", "custom_type")]
    [InlineData("", "未知类型")]
    [InlineData("   ", "未知类型")]
    [InlineData(null, "未知类型")]
    public void GetTypeLabel_MapsKnownTypesAndFallsBackToRawText(string? type, string expected)
    {
        Assert.Equal(expected, VersionListFilter.GetTypeLabel(type));
    }

    private static VersionEntry CreateEntry(string id, string type)
    {
        var timestamp = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
        return new VersionEntry(
            id,
            type,
            new Uri($"https://example.test/versions/{id}.json"),
            timestamp,
            timestamp,
            new string('a', 40));
    }
}
