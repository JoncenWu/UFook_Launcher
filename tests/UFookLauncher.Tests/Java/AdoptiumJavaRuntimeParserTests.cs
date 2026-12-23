using UFookLauncher.Core.Java;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class AdoptiumJavaRuntimeParserTests
{
    private const string Sha256 = "e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1";

    [Fact]
    public void ParseAssets_ZipAsset_ReturnsRelease()
    {
        var json = CreateAssetJson(
            "jdk-21.0.13.1+2",
            21,
            "OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip",
            "https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip");

        var releases = AdoptiumJavaRuntimeParser.ParseAssets(json);

        var release = Assert.Single(releases);
        Assert.Equal(21, release.MajorVersion);
        Assert.Equal("jdk-21.0.13.1+2", release.ReleaseName);
        Assert.Equal(
            new Uri("https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip"),
            release.ArchiveUrl);
        Assert.Equal(Sha256, release.ArchiveSha256);
        Assert.Equal(12_345, release.ArchiveSize);
        Assert.Equal("OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip", release.ArchiveFileName);
        Assert.Equal(JavaArchiveKind.Zip, release.ArchiveKind);
    }

    [Fact]
    public void ParseAssets_TarGzAsset_NormalizesChecksumAndDetectsKind()
    {
        var json = CreateAssetJson(
            "jdk-21.0.13.1+2",
            21,
            "OpenJDK21U-jre_x64_linux_hotspot_21.0.13.1_2.tar.gz",
            "https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_linux_hotspot_21.0.13.1_2.tar.gz",
            checksum: Sha256.ToUpperInvariant());

        var release = Assert.Single(AdoptiumJavaRuntimeParser.ParseAssets(json));

        Assert.Equal(JavaArchiveKind.TarGz, release.ArchiveKind);
        Assert.Equal(Sha256, release.ArchiveSha256);
    }

    [Fact]
    public void ParseAssets_EmptyArray_ReturnsEmptyList()
    {
        Assert.Empty(AdoptiumJavaRuntimeParser.ParseAssets("[]"));
    }

    [Fact]
    public void ParseAssets_MultipleAssets_PreservesOrder()
    {
        var json = $$"""
            [
              {{CreateAssetObject("jdk-21.0.2+13", 21, "a.zip", "https://example.test/a.zip")}},
              {{CreateAssetObject("jdk-21.0.13.1+2", 21, "b.tar.gz", "https://example.test/b.tar.gz")}}
            ]
            """;

        var releases = AdoptiumJavaRuntimeParser.ParseAssets(json);

        Assert.Equal(["jdk-21.0.2+13", "jdk-21.0.13.1+2"], releases.Select(static release => release.ReleaseName));
    }

    [Theory]
    [MemberData(nameof(InvalidAssets))]
    public void ParseAssets_InvalidContent_ThrowsFormatException(string json, string expectedMessage)
    {
        var exception = Assert.Throws<FormatException>(() => AdoptiumJavaRuntimeParser.ParseAssets(json));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
    }

    public static IEnumerable<object[]> InvalidAssets()
    {
        yield return [string.Empty, "内容为空"];
        yield return ["   ", "内容为空"];
        yield return ["{ not valid json", "不是有效的 JSON"];
        yield return ["{}", "根节点必须为数组"];
        yield return ["null", "根节点必须为数组"];
        yield return ["[null]", "第 0 项为空"];
        yield return [ReplaceField(0, "\"major\": 21", "\"major\": 0"), "version.major"];
        yield return [ReplaceField(0, "\"major\": 21,", string.Empty), "version.major"];
        yield return [ReplaceField(0, "\"release_name\": \"jdk-21.0.13.1+2\",", string.Empty), "release_name"];
        yield return [ReplaceField(0, "\"package\": {", "\"package\": null, \"ignored\": {"), "binary.package"];
        yield return [ReplaceField(0, "\"name\": \"a.zip\"", "\"name\": \"../a.zip\""), "package.name"];
        yield return [ReplaceField(0, "\"name\": \"a.zip\"", "\"name\": \"a.tar\""), "归档类型不受支持"];
        yield return [ReplaceField(0, "\"link\": \"https://example.test/a.zip\"", "\"link\": \"ftp://example.test/a.zip\""), "package.link"];
        yield return [ReplaceField(0, "\"link\": \"https://example.test/a.zip\"", "\"link\": \"a.zip\""), "package.link"];
        yield return [ReplaceField(0, $"\"checksum\": \"{Sha256}\"", "\"checksum\": \"abcd\""), "package.checksum"];
        yield return [ReplaceField(0, $"\"checksum\": \"{Sha256}\"", $"\"checksum\": \"{new string('z', 64)}\""), "package.checksum"];
        yield return [ReplaceField(0, "\"size\": 12345", "\"size\": 0"), "package.size"];
        yield return [ReplaceField(0, "\"size\": 12345", "\"size\": \"big\""), "字段类型不匹配"];
    }

    private static string ReplaceField(int index, string oldValue, string newValue)
    {
        _ = index;
        var single = CreateAssetObject("jdk-21.0.13.1+2", 21, "a.zip", "https://example.test/a.zip");
        Assert.Contains(oldValue, single, StringComparison.Ordinal);
        var replaced = single.Replace(oldValue, newValue, StringComparison.Ordinal);
        return $"[{replaced}]";
    }

    private static string CreateAssetJson(
        string releaseName,
        int major,
        string fileName,
        string link,
        string checksum = Sha256) =>
        $"[{CreateAssetObject(releaseName, major, fileName, link, checksum)}]";

    private static string CreateAssetObject(
        string releaseName,
        int major,
        string fileName,
        string link,
        string checksum = Sha256) => $$"""
        {
          "release_name": "{{releaseName}}",
          "version": { "major": {{major}}, "minor": 0 },
          "binary": {
            "package": {
              "name": "{{fileName}}",
              "link": "{{link}}",
              "checksum": "{{checksum}}",
              "size": 12345
            }
          },
          "unknown": true
        }
        """;
}
