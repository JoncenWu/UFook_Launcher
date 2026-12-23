using System.IO.Compression;
using UFookLauncher.Core.Launch;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class NativeLibraryExtractorTests
{
    [Fact]
    public async Task Extract_ExtractsFilesExcludesPrefixesAndCleansStaleFiles()
    {
        using var temp = new TempDirectory();
        var natives = Path.Combine(temp.Root, "natives");
        Directory.CreateDirectory(natives);
        await File.WriteAllTextAsync(Path.Combine(natives, "stale.txt"), "old");
        var archivePath = Path.Combine(temp.Root, "natives.jar");
        CreateZip(archivePath, ("lwjgl.dll", "dll-bytes"), ("sub/test.txt", "sub-bytes"), ("META-INF/MANIFEST.MF", "manifest"));
        var extractor = new NativeLibraryExtractor();

        extractor.Extract(natives, [new NativeArchive(archivePath, ["META-INF/"])]);

        Assert.False(File.Exists(Path.Combine(natives, "stale.txt")));
        Assert.Equal("dll-bytes", await File.ReadAllTextAsync(Path.Combine(natives, "lwjgl.dll")));
        Assert.Equal("sub-bytes", await File.ReadAllTextAsync(Path.Combine(natives, "sub", "test.txt")));
        Assert.False(File.Exists(Path.Combine(natives, "META-INF", "MANIFEST.MF")));
    }

    [Fact]
    public async Task Extract_NoArchives_RecreatesEmptyDirectory()
    {
        using var temp = new TempDirectory();
        var natives = Path.Combine(temp.Root, "natives");
        Directory.CreateDirectory(natives);
        await File.WriteAllTextAsync(Path.Combine(natives, "stale.txt"), "old");
        var extractor = new NativeLibraryExtractor();

        extractor.Extract(natives, []);

        Assert.True(Directory.Exists(natives));
        Assert.Empty(Directory.GetFileSystemEntries(natives));
    }

    [Fact]
    public async Task Extract_MissingArchive_ThrowsFileNotFoundException()
    {
        using var temp = new TempDirectory();
        var natives = Path.Combine(temp.Root, "natives");
        var missing = Path.Combine(temp.Root, "missing.jar");
        var extractor = new NativeLibraryExtractor();

        var ex = await Assert.ThrowsAsync<FileNotFoundException>(
            () => Task.Run(() => extractor.Extract(natives, [new NativeArchive(missing, [])])));

        Assert.Contains("缺少原生库归档", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("../evil.dll")]
    [InlineData("sub/../../evil.dll")]
    [InlineData("/absolute/evil.dll")]
    [InlineData("C:/evil.dll")]
    public async Task Extract_UnsafeEntry_ThrowsInvalidDataExceptionAndDoesNotWriteOutside(string entryName)
    {
        using var temp = new TempDirectory();
        var natives = Path.Combine(temp.Root, "natives");
        var archivePath = Path.Combine(temp.Root, "natives.jar");
        CreateZip(archivePath, (entryName, "evil"));
        var outside = Path.Combine(temp.Root, "evil.dll");
        var extractor = new NativeLibraryExtractor();

        var ex = await Assert.ThrowsAsync<InvalidDataException>(
            () => Task.Run(() => extractor.Extract(natives, [new NativeArchive(archivePath, [])])));

        Assert.Contains("不安全的条目", ex.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(outside));
    }

    private static void CreateZip(string path, params (string Name, string Content)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            var entry = archive.CreateEntry(name);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream);
            writer.Write(content);
        }
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Root = Path.Combine(Path.GetTempPath(), $"ufook-native-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
