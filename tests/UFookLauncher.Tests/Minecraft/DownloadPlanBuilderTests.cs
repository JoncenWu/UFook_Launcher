using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Minecraft;

public class DownloadPlanBuilderTests
{
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string HashC = "cccccccccccccccccccccccccccccccccccccccc";
    private const string HashD = "dddddddddddddddddddddddddddddddddddddddd";

    private static readonly VersionEntry Entry = new(
        "1.0.0",
        "release",
        new Uri("https://example.test/versions/1.0.0.json"),
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        HashA);

    private static readonly PlatformInfo WindowsX64 = new("windows", "x64", "10.0");

    [Fact]
    public void Build_WindowsX64_IncludesBaseFilesAndApplicableLibraries()
    {
        var libraries = new[]
        {
            Library(
                "com.example:common:1.0",
                [],
                Info("com/example/common/1.0/common-1.0.jar", "https://example.test/libs/common.jar", HashB, 11)),
            Library(
                "com.example:mac-only:1.0",
                [new LibraryRule(RuleAction.Allow, new OsCondition("osx", null, null), null)],
                Info("com/example/mac-only/1.0/mac-only-1.0.jar", "https://example.test/libs/mac.jar", HashB, 12)),
            Library(
                "com.example:win-only:1.0",
                [new LibraryRule(RuleAction.Allow, new OsCondition("windows", null, null), null)],
                Info("com/example/win-only/1.0/win-only-1.0.jar", "https://example.test/libs/win.jar", HashB, 13)),
            Library(
                "org.lwjgl:platform:2.9.4",
                [new LibraryRule(RuleAction.Allow, new OsCondition("windows", null, null), null)],
                Info("org/lwjgl/platform/2.9.4/platform-2.9.4.jar", "https://example.test/libs/platform.jar", HashB, 14),
                new Dictionary<string, DownloadInfo>
                {
                    ["natives-windows-64"] = Info(
                        "org/lwjgl/platform/2.9.4/platform-2.9.4-natives-windows-64.jar",
                        "https://example.test/libs/platform-natives-windows-64.jar",
                        HashB,
                        15),
                },
                new Dictionary<string, string> { ["windows"] = "natives-windows-${arch}" }),
        };
        var metadata = CreateMetadata(libraries);

        var plan = DownloadPlanBuilder.Build(Entry, metadata, WindowsX64);

        Assert.Equal("1.0.0", plan.VersionId);
        Assert.Equal(
            [
                (DownloadKind.VersionJson, "versions/1.0.0/1.0.0.json"),
                (DownloadKind.Client, "versions/1.0.0/1.0.0.jar"),
                (DownloadKind.AssetIndex, "assets/indexes/19.json"),
                (DownloadKind.Library, "libraries/com/example/common/1.0/common-1.0.jar"),
                (DownloadKind.Library, "libraries/com/example/win-only/1.0/win-only-1.0.jar"),
                (DownloadKind.Library, "libraries/org/lwjgl/platform/2.9.4/platform-2.9.4.jar"),
                (DownloadKind.Native, "libraries/org/lwjgl/platform/2.9.4/platform-2.9.4-natives-windows-64.jar"),
            ],
            plan.Items.Select(static item => (item.Kind, item.RelativePath)));

        var versionJson = plan.Items[0];
        Assert.Equal(Entry.Url, versionJson.Url);
        Assert.Equal(HashA, versionJson.Sha1);
        Assert.Null(versionJson.Size);

        var client = plan.Items[1];
        Assert.Equal(HashD, client.Sha1);
        Assert.Equal(50, client.Size);

        var assetIndex = plan.Items[2];
        Assert.Equal(new Uri("https://example.test/indexes/19.json"), assetIndex.Url);
        Assert.Equal(HashC, assetIndex.Sha1);
        Assert.Equal(30, assetIndex.Size);

        Assert.DoesNotContain(plan.Items, static item => item.RelativePath.Contains("mac-only", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_LegacyNatives_ReplacesArchPlaceholderForX86()
    {
        var legacyLibrary = Library(
            "org.lwjgl:platform:2.9.4",
            [new LibraryRule(RuleAction.Allow, new OsCondition("windows", null, null), null)],
            artifact: null,
            new Dictionary<string, DownloadInfo>
            {
                ["natives-windows-32"] = Info(
                    "org/lwjgl/platform/2.9.4/platform-natives-windows-32.jar",
                    "https://example.test/libs/platform-natives-windows-32.jar"),
                ["natives-windows-64"] = Info(
                    "org/lwjgl/platform/2.9.4/platform-natives-windows-64.jar",
                    "https://example.test/libs/platform-natives-windows-64.jar"),
            },
            new Dictionary<string, string> { ["windows"] = "natives-windows-${arch}" });
        var metadata = CreateMetadata([legacyLibrary]);

        var plan = DownloadPlanBuilder.Build(Entry, metadata, new PlatformInfo("windows", "x86"));

        var native = Assert.Single(plan.Items, static item => item.Kind == DownloadKind.Native);
        Assert.Equal("libraries/org/lwjgl/platform/2.9.4/platform-natives-windows-32.jar", native.RelativePath);
    }

    [Fact]
    public void Build_DuplicateLibraryPaths_AreDeduplicated()
    {
        var duplicate = Info("com/example/dup/1.0/dup-1.0.jar", "https://example.test/libs/dup.jar");
        var metadata = CreateMetadata(
        [
            Library("com.example:dup:1.0", [], duplicate),
            Library("com.example:dup-copy:1.0", [], duplicate with { Url = new Uri("https://example.test/libs/dup-copy.jar") }),
        ]);

        var plan = DownloadPlanBuilder.Build(Entry, metadata, WindowsX64);

        Assert.Equal(4, plan.Items.Count);
        Assert.Single(plan.Items, static item => item.RelativePath == "libraries/com/example/dup/1.0/dup-1.0.jar");
    }

    [Fact]
    public void Build_MetadataIdMismatch_ThrowsFormatException()
    {
        var metadata = CreateMetadata([]) with { Id = "2.0.0" };

        var ex = Assert.Throws<FormatException>(() => DownloadPlanBuilder.Build(Entry, metadata, WindowsX64));

        Assert.Contains("不一致", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_UnsafeVersionId_ThrowsFormatException()
    {
        var entry = Entry with { Id = "../evil" };
        var metadata = CreateMetadata([]) with { Id = "../evil" };

        Assert.Throws<FormatException>(() => DownloadPlanBuilder.Build(entry, metadata, WindowsX64));
    }

    [Fact]
    public void Build_UnsafeAssetIndexId_ThrowsFormatException()
    {
        var metadata = CreateMetadata([]) with
        {
            AssetIndex = new AssetIndexInfo(
                "../evil",
                new Uri("https://example.test/indexes/evil.json"),
                HashC,
                30,
                null),
        };

        Assert.Throws<FormatException>(() => DownloadPlanBuilder.Build(Entry, metadata, WindowsX64));
    }

    [Fact]
    public void Build_LibraryArtifactWithoutPath_ThrowsFormatException()
    {
        var library = Library(
            "com.example:no-path:1.0",
            [],
            new DownloadInfo(new Uri("https://example.test/libs/no-path.jar"), HashB, 10, null));
        var metadata = CreateMetadata([library]);

        Assert.Throws<FormatException>(() => DownloadPlanBuilder.Build(Entry, metadata, WindowsX64));
    }

    [Fact]
    public void Build_WithLoggingConfig_IncludesLogConfigItem()
    {
        var metadata = CreateMetadata([]) with
        {
            Logging = new VersionLogging(new LoggingClientConfig(
                "-Dlog4j.configurationFile=${path}",
                new LoggingConfigFile(
                    "client-1.21.2.xml",
                    new Uri("https://example.test/log4j.xml"),
                    HashD,
                    1234))),
        };

        var plan = DownloadPlanBuilder.Build(Entry, metadata, WindowsX64);

        var logItem = Assert.Single(plan.Items, static item => item.Kind == DownloadKind.LogConfig);
        Assert.Equal("assets/log_configs/client-1.21.2.xml", logItem.RelativePath);
        Assert.Equal(new Uri("https://example.test/log4j.xml"), logItem.Url);
        Assert.Equal(HashD, logItem.Sha1);
        Assert.Equal(1234, logItem.Size);
    }

    private static VersionMetadata CreateMetadata(IReadOnlyList<Library> libraries) => new(
        "1.0.0",
        "release",
        "net.minecraft.client.main.Main",
        "19",
        new AssetIndexInfo("19", new Uri("https://example.test/indexes/19.json"), HashC, 30, 40),
        new DownloadInfo(new Uri("https://example.test/client.jar"), HashD, 50, null),
        new JavaVersionInfo("java-runtime-delta", 21),
        libraries);

    private static DownloadInfo Info(
        string path,
        string url,
        string sha1 = HashB,
        long size = 10) =>
        new(new Uri(url), sha1, size, path);

    private static Library Library(
        string name,
        IReadOnlyList<LibraryRule> rules,
        DownloadInfo? artifact,
        IReadOnlyDictionary<string, DownloadInfo>? classifiers = null,
        IReadOnlyDictionary<string, string>? natives = null) =>
        new(
            name,
            rules,
            new LibraryDownloads(
                artifact,
                classifiers ?? new Dictionary<string, DownloadInfo>()),
            natives ?? new Dictionary<string, string>(),
            []);
}
