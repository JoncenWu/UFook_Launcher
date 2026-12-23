using System.Globalization;
using System.Net;
using System.Text;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class VersionInstallServiceTests
{
    private const string VersionId = "1.0.0";
    private const string VersionJsonUrl = "https://example.test/versions/1.0.0.json";
    private const string ClientUrl = "https://example.test/client.jar";
    private const string IndexUrl = "https://example.test/indexes/legacy.json";
    private const string CommonUrl = "https://example.test/libs/common.jar";
    private const string WinUrl = "https://example.test/libs/win.jar";
    private const string MacUrl = "https://example.test/libs/mac.jar";
    private const string PlatformUrl = "https://example.test/libs/platform.jar";
    private const string NativesUrl = "https://example.test/libs/natives-windows.jar";

    private static readonly PlatformInfo WindowsX64 = new("windows", "x64", "10.0");

    [Fact]
    public async Task InstallAsync_FreshDirectory_DownloadsAndVerifiesAllPlannedFiles()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var handler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        var service = CreateService(httpClient);
        var progress = new RecordingProgress();

        var result = await service.InstallAsync(fixture.Version, temp.Root, progress);

        Assert.Equal(VersionId, result.VersionId);
        Assert.Equal(7, result.DownloadedFiles);
        Assert.Equal(0, result.ReusedFiles);
        Assert.Equal(7, result.TotalFiles);
        Assert.Equal(
            InstallFixture.WindowsUrls.Sum(url => (long)fixture.Files[url].Length),
            result.DownloadedBytes);
        Assert.Equal(
            InstallFixture.WindowsUrls.Select(static url => new Uri(url)).OrderBy(static uri => uri.AbsoluteUri),
            handler.Requested.OrderBy(static uri => uri.AbsoluteUri));

        foreach (var url in InstallFixture.WindowsUrls)
        {
            var path = Path.Combine(temp.Root, RelativePathFor(url).Replace('/', Path.DirectorySeparatorChar));
            Assert.Equal(fixture.Files[url], await File.ReadAllBytesAsync(path));
        }

        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));

        Assert.Equal(7, progress.Reports.Count);
        var first = progress.Reports[0];
        Assert.Equal(1, first.CompletedItems);
        Assert.Equal(7, first.TotalItems);
        Assert.Equal("versions/1.0.0/1.0.0.json", first.RelativePath);

        var last = progress.Reports[^1];
        Assert.Equal(7, last.CompletedItems);
        Assert.Equal(7, last.TotalItems);
        Assert.Equal(last.TotalBytes, last.CompletedBytes);
    }

    [Fact]
    public async Task InstallAsync_SecondRun_ReusesAllFilesWithoutRequests()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        using (var firstClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files))))
        {
            await CreateService(firstClient).InstallAsync(fixture.Version, temp.Root);
        }

        var secondHandler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var secondClient = new HttpClient(secondHandler);
        var result = await CreateService(secondClient).InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(0, result.DownloadedFiles);
        Assert.Equal(7, result.ReusedFiles);
        Assert.Equal(0, result.DownloadedBytes);
        Assert.Empty(secondHandler.Requested);
    }

    [Fact]
    public async Task InstallAsync_CorruptedLibrary_RedownloadsOnlyThatFile()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        using (var firstClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files))))
        {
            await CreateService(firstClient).InstallAsync(fixture.Version, temp.Root);
        }

        var corruptedPath = Path.Combine(
            temp.Root,
            RelativePathFor(WinUrl).Replace('/', Path.DirectorySeparatorChar));
        await File.WriteAllTextAsync(corruptedPath, "broken");

        var secondHandler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var secondClient = new HttpClient(secondHandler);
        var result = await CreateService(secondClient).InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(1, result.DownloadedFiles);
        Assert.Equal(6, result.ReusedFiles);
        Assert.Equal([new Uri(WinUrl)], secondHandler.Requested);
        Assert.Equal(fixture.Files[WinUrl], await File.ReadAllBytesAsync(corruptedPath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_CorruptedVersionJson_IsReplaced()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        using (var firstClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files))))
        {
            await CreateService(firstClient).InstallAsync(fixture.Version, temp.Root);
        }

        var versionJsonPath = Path.Combine(
            temp.Root,
            RelativePathFor(VersionJsonUrl).Replace('/', Path.DirectorySeparatorChar));
        await File.WriteAllTextAsync(versionJsonPath, "not json");

        var secondHandler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var secondClient = new HttpClient(secondHandler);
        var result = await CreateService(secondClient).InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(1, result.DownloadedFiles);
        Assert.Equal(6, result.ReusedFiles);
        Assert.Equal([new Uri(VersionJsonUrl)], secondHandler.Requested);
        Assert.Equal(fixture.Files[VersionJsonUrl], await File.ReadAllBytesAsync(versionJsonPath));
    }

    [Fact]
    public async Task InstallAsync_ContentHashMismatch_ThrowsAndDoesNotLeaveFiles()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var tamperedBytes = Encoding.UTF8.GetBytes("tampered-client");
        var handler = new MapHttpMessageHandler(CreateResponder(
            fixture.Files,
            uri => uri.ToString() == ClientUrl
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(tamperedBytes) }
                : null));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);

        var ex = await Assert.ThrowsAsync<HashMismatchException>(
            () => service.InstallAsync(fixture.Version, temp.Root));

        Assert.Equal("versions/1.0.0/1.0.0.jar", ex.RelativePath);
        Assert.Equal(Sha1Hash.Compute(tamperedBytes), ex.ActualSha1);
        var targetPath = Path.Combine(
            temp.Root,
            RelativePathFor(ClientUrl).Replace('/', Path.DirectorySeparatorChar));
        Assert.False(File.Exists(targetPath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_VersionJsonHashMismatch_ThrowsBeforeOtherRequests()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var handler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);
        var invalidEntry = fixture.Version with { Sha1 = new string('0', 40) };

        var ex = await Assert.ThrowsAsync<HashMismatchException>(
            () => service.InstallAsync(invalidEntry, temp.Root));

        Assert.Equal("versions/1.0.0/1.0.0.json", ex.RelativePath);
        Assert.Equal(Sha1Hash.Compute(fixture.Files[VersionJsonUrl]), ex.ActualSha1);
        Assert.Equal([new Uri(VersionJsonUrl)], handler.Requested);
        var versionJsonPath = Path.Combine(
            temp.Root,
            RelativePathFor(VersionJsonUrl).Replace('/', Path.DirectorySeparatorChar));
        Assert.False(File.Exists(versionJsonPath));
    }

    [Fact]
    public async Task InstallAsync_NonSuccessStatusCode_ThrowsHttpRequestException()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var handler = new MapHttpMessageHandler(CreateResponder(
            fixture.Files,
            uri => uri.ToString() == WinUrl
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : null));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.InstallAsync(fixture.Version, temp.Root));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_InvalidVersionJson_ThrowsFormatException()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var invalidJsonBytes = Encoding.UTF8.GetBytes("{ not json");
        var files = new Dictionary<string, byte[]>(fixture.Files, StringComparer.Ordinal)
        {
            [VersionJsonUrl] = invalidJsonBytes,
        };
        var handler = new MapHttpMessageHandler(CreateResponder(files));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);
        var entry = fixture.Version with { Sha1 = Sha1Hash.Compute(invalidJsonBytes) };

        var ex = await Assert.ThrowsAsync<FormatException>(
            () => service.InstallAsync(entry, temp.Root));

        Assert.Contains("版本详情", ex.Message, StringComparison.Ordinal);
        Assert.Equal([new Uri(VersionJsonUrl)], handler.Requested);
    }

    [Fact]
    public async Task InstallAsync_Canceled_ThrowsOperationCanceledExceptionAndCleansUp()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new BlockingDownloadHandler(fixture.Files[VersionJsonUrl], entered);
        using var httpClient = new HttpClient(handler);
        using var cts = new CancellationTokenSource();
        var service = CreateService(httpClient);

        var installTask = service.InstallAsync(fixture.Version, temp.Root, cancellationToken: cts.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => installTask.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_RespectsMaxConcurrency()
    {
        var fixture = CreateFixture();
        using var temp = new TempDirectory();
        var handler = new ConcurrencyProbeHandler(fixture.Files, delayMilliseconds: 30);
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient, maxConcurrency: 2);

        var result = await service.InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(7, result.DownloadedFiles);
        Assert.InRange(handler.MaxActive, 1, 2);
    }

    [Fact]
    public async Task InstallAsync_WithAssets_DownloadsAssetObjectsAndCreatesLegacyVirtualCopies()
    {
        var fixture = CreateFixture(withAssets: true);
        using var temp = new TempDirectory();
        var handler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        var service = CreateService(httpClient);
        var progress = new RecordingProgress();
        var assetUrls = fixture.AssetHashes.Select(AssetUrl).ToList();
        var expectedUrls = InstallFixture.WindowsUrls.Concat(assetUrls).ToList();

        var result = await service.InstallAsync(fixture.Version, temp.Root, progress);

        Assert.Equal(9, result.DownloadedFiles);
        Assert.Equal(0, result.ReusedFiles);
        Assert.Equal(9, result.TotalFiles);
        Assert.Equal(
            expectedUrls.Sum(url => (long)fixture.Files[url].Length),
            result.DownloadedBytes);
        Assert.Equal(
            expectedUrls.Select(static url => new Uri(url)).OrderBy(static uri => uri.AbsoluteUri),
            handler.Requested.OrderBy(static uri => uri.AbsoluteUri));

        var hash1 = fixture.AssetHashes[0];
        var hash2 = fixture.AssetHashes[1];
        var object1Bytes = fixture.Files[AssetUrl(hash1)];
        var object2Bytes = fixture.Files[AssetUrl(hash2)];
        Assert.Equal(object1Bytes, await File.ReadAllBytesAsync(FullPath(temp.Root, ObjectRelativePath(hash1))));
        Assert.Equal(object2Bytes, await File.ReadAllBytesAsync(FullPath(temp.Root, ObjectRelativePath(hash2))));
        Assert.Equal(
            object1Bytes,
            await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/sounds/one.ogg")));
        Assert.Equal(
            object1Bytes,
            await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/sounds/one-copy.ogg")));
        Assert.Equal(
            object2Bytes,
            await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/lang/en_US.json")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "resources")));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));

        Assert.Equal(9, progress.Reports.Count);
        Assert.Equal(1, progress.Reports[0].CompletedItems);
        Assert.Equal("versions/1.0.0/1.0.0.json", progress.Reports[0].RelativePath);
        Assert.Equal(2, progress.Reports[1].CompletedItems);
        Assert.Equal("assets/indexes/legacy.json", progress.Reports[1].RelativePath);
        Assert.Equal(9, progress.Reports[1].TotalItems);
        Assert.Contains(progress.Reports, report => report.RelativePath == ObjectRelativePath(hash1));
        Assert.Contains(progress.Reports, report => report.RelativePath == ObjectRelativePath(hash2));

        var last = progress.Reports[^1];
        Assert.Equal(9, last.CompletedItems);
        Assert.Equal(last.TotalBytes, last.CompletedBytes);
    }

    [Fact]
    public async Task InstallAsync_WithAssets_SecondRun_ReusesAllFilesWithoutRequests()
    {
        var fixture = CreateFixture(withAssets: true);
        using var temp = new TempDirectory();
        using (var firstClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files))))
        {
            await CreateService(firstClient).InstallAsync(fixture.Version, temp.Root);
        }

        var secondHandler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var secondClient = new HttpClient(secondHandler);
        var result = await CreateService(secondClient).InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(0, result.DownloadedFiles);
        Assert.Equal(9, result.ReusedFiles);
        Assert.Equal(0, result.DownloadedBytes);
        Assert.Empty(secondHandler.Requested);
    }

    [Fact]
    public async Task InstallAsync_CorruptedAssetObject_RedownloadsOnlyThatObjectAndRepairsVirtualCopy()
    {
        var fixture = CreateFixture(withAssets: true);
        using var temp = new TempDirectory();
        using (var firstClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files))))
        {
            await CreateService(firstClient).InstallAsync(fixture.Version, temp.Root);
        }

        var hash1 = fixture.AssetHashes[0];
        var objectPath = FullPath(temp.Root, ObjectRelativePath(hash1));
        var virtualCopyPath = FullPath(temp.Root, "assets/virtual/legacy/minecraft/sounds/one-copy.ogg");
        await File.WriteAllTextAsync(objectPath, "broken-object");
        await File.WriteAllTextAsync(virtualCopyPath, "broken-virtual-copy");

        var secondHandler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var secondClient = new HttpClient(secondHandler);
        var result = await CreateService(secondClient).InstallAsync(fixture.Version, temp.Root);

        Assert.Equal(1, result.DownloadedFiles);
        Assert.Equal(8, result.ReusedFiles);
        Assert.Equal([new Uri(AssetUrl(hash1))], secondHandler.Requested);
        var objectBytes = fixture.Files[AssetUrl(hash1)];
        Assert.Equal(objectBytes, await File.ReadAllBytesAsync(objectPath));
        Assert.Equal(objectBytes, await File.ReadAllBytesAsync(virtualCopyPath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_WithMapToResourcesIndex_MapsAssetsToResourcesDirectory()
    {
        var fixture = CreateFixture(withAssets: true, mapToResources: true);
        using var temp = new TempDirectory();
        using var httpClient = new HttpClient(new MapHttpMessageHandler(CreateResponder(fixture.Files)));
        var service = CreateService(httpClient);

        await service.InstallAsync(fixture.Version, temp.Root);

        var hash1 = fixture.AssetHashes[0];
        var hash2 = fixture.AssetHashes[1];
        Assert.Equal(
            fixture.Files[AssetUrl(hash1)],
            await File.ReadAllBytesAsync(FullPath(temp.Root, "resources/minecraft/sounds/one.ogg")));
        Assert.Equal(
            fixture.Files[AssetUrl(hash2)],
            await File.ReadAllBytesAsync(FullPath(temp.Root, "resources/minecraft/lang/en_US.json")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "assets", "virtual")));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("{ not json", "资源索引不是有效的 JSON")]
    [InlineData("""{"objects": {"a.png": {"hash": "abc", "size": 1}}}""", "objects['a.png'].hash 不是有效的 SHA-1 十六进制摘要")]
    [InlineData("""{"objects": []}""", "资源索引不是有效的 JSON")]
    public async Task InstallAsync_InvalidAssetIndexJson_ThrowsFormatExceptionBeforeDownloadingOthers(
        string indexJson,
        string expectedMessage)
    {
        var fixture = CreateFixture(indexJsonOverride: indexJson);
        using var temp = new TempDirectory();
        var handler = new MapHttpMessageHandler(CreateResponder(fixture.Files));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);

        var ex = await Assert.ThrowsAsync<FormatException>(
            () => service.InstallAsync(fixture.Version, temp.Root));

        Assert.Contains(expectedMessage, ex.Message, StringComparison.Ordinal);
        Assert.Equal(
            [new Uri(VersionJsonUrl), new Uri(IndexUrl)],
            handler.Requested);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_AssetIndexHashMismatch_ThrowsBeforeDownloadingOthers()
    {
        var fixture = CreateFixture(withAssets: true);
        using var temp = new TempDirectory();
        var tamperedBytes = Encoding.UTF8.GetBytes("{\"objects\":{},\"virtual\":true}");
        var handler = new MapHttpMessageHandler(CreateResponder(
            fixture.Files,
            uri => uri.ToString() == IndexUrl
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(tamperedBytes) }
                : null));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);

        var ex = await Assert.ThrowsAsync<HashMismatchException>(
            () => service.InstallAsync(fixture.Version, temp.Root));

        Assert.Equal("assets/indexes/legacy.json", ex.RelativePath);
        Assert.Equal(Sha1Hash.Compute(tamperedBytes), ex.ActualSha1);
        Assert.Equal(
            [new Uri(VersionJsonUrl), new Uri(IndexUrl)],
            handler.Requested);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task InstallAsync_AssetObjectHashMismatch_ThrowsAndDoesNotLeaveObjectOrPartFile()
    {
        var fixture = CreateFixture(withAssets: true);
        using var temp = new TempDirectory();
        var hash1 = fixture.AssetHashes[0];
        var tamperedBytes = Encoding.UTF8.GetBytes("tampered-asset-object");
        var handler = new MapHttpMessageHandler(CreateResponder(
            fixture.Files,
            uri => uri.ToString() == AssetUrl(hash1)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(tamperedBytes) }
                : null));
        using var httpClient = new HttpClient(handler);
        var service = CreateService(httpClient);

        var ex = await Assert.ThrowsAsync<HashMismatchException>(
            () => service.InstallAsync(fixture.Version, temp.Root));

        Assert.Equal(ObjectRelativePath(hash1), ex.RelativePath);
        Assert.Equal(Sha1Hash.Compute(tamperedBytes), ex.ActualSha1);
        Assert.False(File.Exists(FullPath(temp.Root, ObjectRelativePath(hash1))));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public void Constructor_InvalidMaxConcurrency_ThrowsArgumentOutOfRangeException()
    {
        using var httpClient = new HttpClient();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new VersionInstallService(httpClient, maxConcurrency: 0));
    }

    private static VersionInstallService CreateService(
        HttpClient httpClient,
        int maxConcurrency = VersionInstallService.DefaultMaxConcurrency) =>
        new(httpClient, WindowsX64, maxConcurrency);

    private static InstallFixture CreateFixture(
        bool withAssets = false,
        bool mapToResources = false,
        string? indexJsonOverride = null)
    {
        static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
        static string Hash(byte[] bytes) => Sha1Hash.Compute(bytes);
        static string Size(byte[] bytes) => bytes.LongLength.ToString(CultureInfo.InvariantCulture);
        static string ArtifactJson(string url, byte[] content, string? path = null)
        {
            var pathPart = path is null ? string.Empty : $"\"path\":\"{path}\",";
            return $"{{{pathPart}\"sha1\":\"{Hash(content)}\",\"size\":{Size(content)},\"url\":\"{url}\"}}";
        }

        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var clientBytes = Utf8("client-jar-content");
        var asset1Bytes = Utf8("asset-object-one");
        var asset2Bytes = Utf8("asset-object-two");
        var asset1Hash = Hash(asset1Bytes);
        var asset2Hash = Hash(asset2Bytes);
        var indexJson = indexJsonOverride ?? (withAssets
            ? $$"""
              {
                "objects": {
                  "minecraft/sounds/one.ogg": { "hash": "{{asset1Hash}}", "size": {{Size(asset1Bytes)}} },
                  "minecraft/sounds/one-copy.ogg": { "hash": "{{asset1Hash}}", "size": {{Size(asset1Bytes)}} },
                  "minecraft/lang/en_US.json": { "hash": "{{asset2Hash}}", "size": {{Size(asset2Bytes)}} }
                }
                {{(mapToResources ? ",\n  \"map_to_resources\": true" : ",\n  \"virtual\": true")}}
              }
              """
            : "{\"objects\":{}}");
        var indexBytes = Utf8(indexJson);
        var commonBytes = Utf8("common-library");
        var winBytes = Utf8("windows-library");
        var macBytes = Utf8("mac-library");
        var platformBytes = Utf8("legacy-platform");
        var nativesBytes = Utf8("legacy-natives-windows-jar");

        files[ClientUrl] = clientBytes;
        files[IndexUrl] = indexBytes;
        files[CommonUrl] = commonBytes;
        files[WinUrl] = winBytes;
        files[MacUrl] = macBytes;
        files[PlatformUrl] = platformBytes;
        files[NativesUrl] = nativesBytes;
        if (withAssets)
        {
            files[AssetUrl(asset1Hash)] = asset1Bytes;
            files[AssetUrl(asset2Hash)] = asset2Bytes;
        }

        var metadataJson = $$"""
            {
              "id": "{{VersionId}}",
              "type": "release",
              "mainClass": "net.minecraft.client.main.Main",
              "assets": "legacy",
              "assetIndex": {
                "id": "legacy",
                "sha1": "{{Hash(indexBytes)}}",
                "size": {{Size(indexBytes)}},
                "totalSize": 100,
                "url": "{{IndexUrl}}"
              },
              "downloads": {
                "client": {{ArtifactJson(ClientUrl, clientBytes)}}
              },
              "javaVersion": { "component": "java-runtime-delta", "majorVersion": 21 },
              "libraries": [
                {
                  "name": "com.example:common:1.0",
                  "downloads": {
                    "artifact": {{ArtifactJson(CommonUrl, commonBytes, "com/example/common/1.0/common-1.0.jar")}}
                  }
                },
                {
                  "name": "com.example:mac-only:1.0",
                  "rules": [ { "action": "allow", "os": { "name": "osx" } } ],
                  "downloads": {
                    "artifact": {{ArtifactJson(MacUrl, macBytes, "com/example/mac-only/1.0/mac-only-1.0.jar")}}
                  }
                },
                {
                  "name": "com.example:win-only:1.0",
                  "rules": [ { "action": "allow", "os": { "name": "windows" } } ],
                  "downloads": {
                    "artifact": {{ArtifactJson(WinUrl, winBytes, "com/example/win-only/1.0/win-only-1.0.jar")}}
                  }
                },
                {
                  "name": "org.lwjgl:platform:2.9.4",
                  "rules": [ { "action": "allow", "os": { "name": "windows" } } ],
                  "natives": { "windows": "natives-windows" },
                  "downloads": {
                    "artifact": {{ArtifactJson(PlatformUrl, platformBytes, "org/lwjgl/platform/2.9.4/platform-2.9.4.jar")}},
                    "classifiers": {
                      "natives-windows": {{ArtifactJson(NativesUrl, nativesBytes, "org/lwjgl/platform/2.9.4/platform-2.9.4-natives-windows.jar")}}
                    }
                  }
                }
              ]
            }
            """;

        var versionJsonBytes = Utf8(metadataJson);
        files[VersionJsonUrl] = versionJsonBytes;
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var version = new VersionEntry(
            VersionId,
            "release",
            new Uri(VersionJsonUrl),
            timestamp,
            timestamp,
            Hash(versionJsonBytes));
        return new InstallFixture(
            version,
            files,
            withAssets ? [asset1Hash, asset2Hash] : []);
    }

    private static string AssetUrl(string hash) =>
        $"https://resources.download.minecraft.net/{hash[..2]}/{hash}";

    private static string ObjectRelativePath(string hash) => $"assets/objects/{hash[..2]}/{hash}";

    private static string FullPath(string root, string relativePath) =>
        Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string RelativePathFor(string url) => url switch
    {
        VersionJsonUrl => "versions/1.0.0/1.0.0.json",
        ClientUrl => "versions/1.0.0/1.0.0.jar",
        IndexUrl => "assets/indexes/legacy.json",
        CommonUrl => "libraries/com/example/common/1.0/common-1.0.jar",
        WinUrl => "libraries/com/example/win-only/1.0/win-only-1.0.jar",
        PlatformUrl => "libraries/org/lwjgl/platform/2.9.4/platform-2.9.4.jar",
        NativesUrl => "libraries/org/lwjgl/platform/2.9.4/platform-2.9.4-natives-windows.jar",
        _ => throw new ArgumentOutOfRangeException(nameof(url), url, "未映射的测试地址。"),
    };

    private static Func<Uri, HttpResponseMessage> CreateResponder(
        IReadOnlyDictionary<string, byte[]> files,
        Func<Uri, HttpResponseMessage?>? overrideResponder = null) =>
        uri =>
        {
            if (overrideResponder?.Invoke(uri) is { } custom)
            {
                return custom;
            }

            return files.TryGetValue(uri.ToString(), out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        };

    private sealed record InstallFixture(
        VersionEntry Version,
        IReadOnlyDictionary<string, byte[]> Files,
        IReadOnlyList<string> AssetHashes)
    {
        public static readonly IReadOnlyList<string> WindowsUrls =
        [
            VersionJsonUrl,
            ClientUrl,
            IndexUrl,
            CommonUrl,
            WinUrl,
            PlatformUrl,
            NativesUrl,
        ];
    }

    private sealed class MapHttpMessageHandler(Func<Uri, HttpResponseMessage> responder) : HttpMessageHandler
    {
        private readonly List<Uri> _requested = [];

        public IReadOnlyList<Uri> Requested
        {
            get
            {
                lock (_requested)
                {
                    return [.. _requested];
                }
            }
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            lock (_requested)
            {
                _requested.Add(uri);
            }

            return Task.FromResult(responder(uri));
        }
    }

    private sealed class BlockingDownloadHandler(
        byte[] versionJsonBytes,
        TaskCompletionSource entered) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri!.ToString() == VersionJsonUrl)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(versionJsonBytes),
                };
            }

            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class ConcurrencyProbeHandler(
        IReadOnlyDictionary<string, byte[]> files,
        int delayMilliseconds) : HttpMessageHandler
    {
        private int _active;
        private int _maxActive;

        public int MaxActive => Volatile.Read(ref _maxActive);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref _active);
            UpdateMax(current);
            try
            {
                var uri = request.RequestUri!;
                if (uri.ToString() != VersionJsonUrl)
                {
                    await Task.Delay(delayMilliseconds, cancellationToken);
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(files[uri.ToString()]),
                };
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        private void UpdateMax(int current)
        {
            var snapshot = Volatile.Read(ref _maxActive);
            while (current > snapshot)
            {
                var original = Interlocked.CompareExchange(ref _maxActive, current, snapshot);
                if (original == snapshot)
                {
                    break;
                }

                snapshot = original;
            }
        }
    }

    private sealed class RecordingProgress : IProgress<VersionInstallProgress>
    {
        private readonly List<VersionInstallProgress> _reports = [];

        public IReadOnlyList<VersionInstallProgress> Reports
        {
            get
            {
                lock (_reports)
                {
                    return [.. _reports];
                }
            }
        }

        public void Report(VersionInstallProgress value)
        {
            lock (_reports)
            {
                _reports.Add(value);
            }
        }
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "UFookLauncher.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }
            }
            catch (IOException)
            {
                // 临时目录清理失败不影响测试结果。
            }
            catch (UnauthorizedAccessException)
            {
                // 临时目录清理失败不影响测试结果。
            }
        }
    }
}
