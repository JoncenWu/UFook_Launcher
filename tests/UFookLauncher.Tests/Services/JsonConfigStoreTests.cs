using UFookLauncher.Core.Configuration;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class JsonConfigStoreTests
{
    [Fact]
    public async Task LoadAsync_MissingFile_ReturnsNull()
    {
        using var temp = new TempWorkspace();
        var store = new JsonConfigStore(Path.Combine(temp.Root, "nested", "config.json"));

        Assert.Null(await store.LoadAsync());
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsConfigAndCreatesDirectory()
    {
        using var temp = new TempWorkspace();
        var store = new JsonConfigStore(Path.Combine(temp.Root, "data", "config.json"));
        var expected = CreateAbsolutePath(temp.Root, "game");

        await store.SaveAsync(new LauncherConfig(expected));
        var loaded = await store.LoadAsync();

        Assert.NotNull(loaded);
        Assert.Equal(expected, loaded.GameDirectory);
        Assert.True(File.Exists(store.FilePath));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SaveAsync_OverwritesExistingConfig()
    {
        using var temp = new TempWorkspace();
        var store = new JsonConfigStore(Path.Combine(temp.Root, "config.json"));
        var first = CreateAbsolutePath(temp.Root, "game-a");
        var second = CreateAbsolutePath(temp.Root, "game-b");

        await store.SaveAsync(new LauncherConfig(first));
        await store.SaveAsync(new LauncherConfig(second));
        var loaded = await store.LoadAsync();

        Assert.NotNull(loaded);
        Assert.Equal(second, loaded.GameDirectory);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task LoadAsync_CorruptJson_ReturnsNull()
    {
        using var temp = new TempWorkspace();
        var path = Path.Combine(temp.Root, "config.json");
        await File.WriteAllTextAsync(path, "{ not valid json");
        var store = new JsonConfigStore(path);

        Assert.Null(await store.LoadAsync());
    }

    [Fact]
    public async Task LoadAsync_UnsupportedVersion_ReturnsNull()
    {
        using var temp = new TempWorkspace();
        var path = Path.Combine(temp.Root, "config.json");
        await File.WriteAllTextAsync(path, """{ "version": 99, "gameDirectory": "/tmp/game" }""");
        var store = new JsonConfigStore(path);

        Assert.Null(await store.LoadAsync());
    }

    [Fact]
    public void Constructor_BlankPath_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new JsonConfigStore("   "));
    }

    private static string CreateAbsolutePath(string root, string leaf)
    {
        var path = Path.Combine(root, leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private sealed class TempWorkspace : IDisposable
    {
        public TempWorkspace()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "ufook-config-tests-" + Guid.NewGuid().ToString("N"));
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
                // 清理失败不影响测试结果。
            }
            catch (UnauthorizedAccessException)
            {
                // 清理失败不影响测试结果。
            }
        }
    }
}
