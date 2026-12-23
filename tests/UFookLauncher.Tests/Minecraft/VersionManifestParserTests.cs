using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class VersionManifestParserTests
{
    private const string ValidManifest = """
        {
          "latest": { "release": "1.21.4", "snapshot": "25w02a" },
          "versions": [
            {
              "id": "1.21.4",
              "type": "release",
              "url": "https://piston-meta.mojang.com/v1/packages/abc/1.21.4.json",
              "time": "2024-12-03T10:12:43+00:00",
              "releaseTime": "2024-12-03T09:00:00+00:00",
              "sha1": "0123456789abcdef0123456789abcdef01234567"
            },
            {
              "id": "25w02a",
              "type": "snapshot",
              "url": "https://piston-meta.mojang.com/v1/packages/def/25w02a.json",
              "time": "2025-01-08T14:00:00+00:00",
              "releaseTime": "2025-01-08T13:30:00+00:00",
              "sha1": "fedcba9876543210fedcba9876543210fedcba98"
            }
          ]
        }
        """;

    [Fact]
    public void Parse_ValidManifest_ReturnsLatestAndVersionsInOrder()
    {
        var manifest = VersionManifestParser.Parse(ValidManifest);

        Assert.Equal(new VersionManifestLatest("1.21.4", "25w02a"), manifest.Latest);
        Assert.Equal(2, manifest.Versions.Count);

        var release = manifest.Versions[0];
        Assert.Equal("1.21.4", release.Id);
        Assert.Equal("release", release.Type);
        Assert.Equal(
            new Uri("https://piston-meta.mojang.com/v1/packages/abc/1.21.4.json"),
            release.Url);
        Assert.Equal(new DateTimeOffset(2024, 12, 3, 9, 0, 0, TimeSpan.Zero), release.ReleaseTime);
        Assert.Equal(new DateTimeOffset(2024, 12, 3, 10, 12, 43, TimeSpan.Zero), release.Time);
        Assert.Equal("0123456789abcdef0123456789abcdef01234567", release.Sha1);

        var snapshot = manifest.Versions[1];
        Assert.Equal("25w02a", snapshot.Id);
        Assert.Equal("snapshot", snapshot.Type);
        Assert.Equal(new DateTimeOffset(2025, 1, 8, 13, 30, 0, TimeSpan.Zero), snapshot.ReleaseTime);
    }

    [Fact]
    public void Parse_EmptyVersionList_ReturnsEmptyList()
    {
        const string json = """
            { "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [] }
            """;

        var manifest = VersionManifestParser.Parse(json);

        Assert.Empty(manifest.Versions);
    }

    [Fact]
    public void Parse_UnknownFieldsAndTypes_AreIgnoredOrPreserved()
    {
        const string json = """
            {
              "latest": { "release": "1.21.4", "snapshot": "25w02a", "extra": true },
              "versions": [
                {
                  "id": "99w01a",
                  "type": "experimental",
                  "url": "https://example.com/99w01a.json",
                  "time": "2026-01-01T00:00:00+00:00",
                  "releaseTime": "2026-01-01T00:00:00+00:00",
                  "sha1": "abc",
                  "complianceLevel": 1,
                  "custom": { "nested": [1, 2, 3] }
                }
              ],
              "unknownTopLevel": "ignored"
            }
            """;

        var manifest = VersionManifestParser.Parse(json);

        var entry = Assert.Single(manifest.Versions);
        Assert.Equal("99w01a", entry.Id);
        Assert.Equal("experimental", entry.Type);
        Assert.Equal("https://example.com/99w01a.json", entry.Url.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("""{ "versions": [] }""")]
    [InlineData("""{ "latest": null, "versions": [] }""")]
    [InlineData("""{ "latest": "1.21.4", "versions": [] }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" } }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": null }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": {} }""")]
    [InlineData("""{ "latest": { "release": "1.21.4" }, "versions": [] }""")]
    [InlineData("""{ "latest": { "release": "", "snapshot": "25w02a" }, "versions": [] }""")]
    public void Parse_InvalidManifest_ThrowsFormatException(string json)
    {
        Assert.Throws<FormatException>(() => VersionManifestParser.Parse(json));
    }

    [Theory]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [null] }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [{ "id": "1.21.4", "type": "release", "url": "https://example.com/v.json", "releaseTime": "2024-12-03T09:00:00+00:00", "time": "2024-12-03T10:12:43+00:00", "sha1": "abc" }, { "id": "", "type": "release", "url": "https://example.com/v.json", "releaseTime": "2024-12-03T09:00:00+00:00", "time": "2024-12-03T10:12:43+00:00", "sha1": "abc" }] }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [{ "id": "1.21.4", "type": "release", "url": "1.21.4.json", "releaseTime": "2024-12-03T09:00:00+00:00", "time": "2024-12-03T10:12:43+00:00", "sha1": "abc" }] }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [{ "id": "1.21.4", "type": "release", "url": "https://example.com/v.json", "releaseTime": "not-a-date", "time": "2024-12-03T10:12:43+00:00", "sha1": "abc" }] }""")]
    [InlineData("""{ "latest": { "release": "1.21.4", "snapshot": "25w02a" }, "versions": [{ "id": "1.21.4", "type": "release", "url": "https://example.com/v.json", "releaseTime": "2024-12-03T09:00:00+00:00", "time": "2024-12-03T10:12:43+00:00" }] }""")]
    public void Parse_InvalidVersionEntry_ThrowsFormatException(string json)
    {
        Assert.Throws<FormatException>(() => VersionManifestParser.Parse(json));
    }

    [Fact]
    public void Parse_InvalidEntryField_MessageIncludesFieldPath()
    {
        const string json = """
            {
              "latest": { "release": "1.21.4", "snapshot": "25w02a" },
              "versions": [
                {
                  "id": "1.21.4",
                  "type": "release",
                  "url": "1.21.4.json",
                  "releaseTime": "2024-12-03T09:00:00+00:00",
                  "time": "2024-12-03T10:12:43+00:00",
                  "sha1": "abc"
                }
              ]
            }
            """;

        var ex = Assert.Throws<FormatException>(() => VersionManifestParser.Parse(json));

        Assert.Contains("versions[0].url", ex.Message, StringComparison.Ordinal);
    }
}
