using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class LegacyAssetMapperTests
{
    private const string HashA = "c73500bc53b74956218ffe2085eabbcda4957d91";
    private const string HashB = "ff892f82a3362bc36103a0fb2c272949bf99d15b";

    private static readonly byte[] BytesA = "asset-object-a"u8.ToArray();
    private static readonly byte[] BytesB = "asset-object-b"u8.ToArray();

    [Fact]
    public async Task MapAsync_VirtualIndex_CopiesObjectsToVirtualDirectory()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        await WriteObjectAsync(temp.Root, HashB, BytesB);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject>
            {
                ["icons/icon_16x16.png"] = new(HashA, BytesA.Length),
                ["minecraft/lang/en_US.json"] = new(HashB, BytesB.Length),
            },
            Virtual: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index);

        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/icons/icon_16x16.png")));
        Assert.Equal(BytesB, await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/lang/en_US.json")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "resources")));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task MapAsync_MapToResourcesIndex_CopiesObjectsToResourcesDirectory()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject>
            {
                ["icons/icon_16x16.png"] = new(HashA, BytesA.Length),
            },
            MapToResources: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "pre-1.6", index);

        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "resources/icons/icon_16x16.png")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "assets", "virtual")));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task MapAsync_BothFlags_CopiesToBothTargets()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            Virtual: true,
            MapToResources: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index);

        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/icons/icon_16x16.png")));
        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "resources/icons/icon_16x16.png")));
    }

    [Fact]
    public async Task MapAsync_SharedHash_CopiesToEachResourceName()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject>
            {
                ["minecraft/sounds/one.ogg"] = new(HashA, BytesA.Length),
                ["minecraft/sounds/one-copy.ogg"] = new(HashA, BytesA.Length),
            },
            Virtual: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index);

        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/sounds/one.ogg")));
        Assert.Equal(BytesA, await File.ReadAllBytesAsync(FullPath(temp.Root, "assets/virtual/legacy/minecraft/sounds/one-copy.ogg")));
    }

    [Fact]
    public async Task MapAsync_NoLegacyFlags_DoesNothing()
    {
        using var temp = new TempDirectory();
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) });

        await new LegacyAssetMapper().MapAsync(temp.Root, "19", index);

        Assert.Empty(Directory.GetFileSystemEntries(temp.Root));
    }

    [Fact]
    public async Task MapAsync_ExistingMatchingTarget_IsSkipped()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var targetPath = FullPath(temp.Root, "assets/virtual/legacy/icons/icon_16x16.png");
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        await File.WriteAllBytesAsync(targetPath, BytesA);
        var sentinel = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(targetPath, sentinel);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            Virtual: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index);

        Assert.Equal(sentinel, File.GetLastWriteTimeUtc(targetPath));
        Assert.Equal(BytesA, await File.ReadAllBytesAsync(targetPath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task MapAsync_CorruptedTarget_IsReplacedAtomically()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var targetPath = FullPath(temp.Root, "resources/icons/icon_16x16.png");
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        await File.WriteAllTextAsync(targetPath, "corrupted");
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            MapToResources: true);

        await new LegacyAssetMapper().MapAsync(temp.Root, "pre-1.6", index);

        Assert.Equal(BytesA, await File.ReadAllBytesAsync(targetPath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task MapAsync_MissingSourceObject_ThrowsFileNotFoundException()
    {
        using var temp = new TempDirectory();
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            Virtual: true);

        var ex = await Assert.ThrowsAsync<FileNotFoundException>(
            () => new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index));

        Assert.Contains(HashA, ex.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(FullPath(temp.Root, "assets/virtual/legacy/icons/icon_16x16.png")));
    }

    [Fact]
    public async Task MapAsync_PreCanceledToken_ThrowsOperationCanceledException()
    {
        using var temp = new TempDirectory();
        await WriteObjectAsync(temp.Root, HashA, BytesA);
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            Virtual: true);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new LegacyAssetMapper().MapAsync(temp.Root, "legacy", index, cts.Token));

        Assert.False(File.Exists(FullPath(temp.Root, "assets/virtual/legacy/icons/icon_16x16.png")));
    }

    [Fact]
    public async Task MapAsync_BlankGameDirectory_ThrowsArgumentException()
    {
        var index = new AssetIndex(
            new Dictionary<string, AssetObject> { ["icons/icon_16x16.png"] = new(HashA, BytesA.Length) },
            Virtual: true);

        await Assert.ThrowsAsync<ArgumentException>(
            () => new LegacyAssetMapper().MapAsync("   ", "legacy", index));
    }

    private static string ObjectRelativePath(string hash) => $"assets/objects/{hash[..2]}/{hash}";

    private static string FullPath(string root, string relativePath) =>
        Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static async Task WriteObjectAsync(string root, string hash, byte[] content)
    {
        var path = FullPath(root, ObjectRelativePath(hash));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content);
        Assert.Equal(hash, Sha1Hash.Compute(content));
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
