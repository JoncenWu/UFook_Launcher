using UFookLauncher.Core.Accounts;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class JsonAccountStoreTests
{
    [Fact]
    public async Task LoadAsync_MissingFile_ReturnsNull()
    {
        using var temp = new TempWorkspace();
        var store = new JsonAccountStore(Path.Combine(temp.Root, "nested", "account.json"));

        Assert.Null(await store.LoadAsync());
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsOfflineAndMicrosoftSessions()
    {
        using var temp = new TempWorkspace();
        var store = new JsonAccountStore(Path.Combine(temp.Root, "data", "account.json"));
        var offline = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve"));

        await store.SaveAsync(offline);
        var loadedOffline = await store.LoadAsync();

        Assert.NotNull(loadedOffline);
        Assert.Equal(AccountKind.Offline, loadedOffline.Kind);
        Assert.Equal("Steve", loadedOffline.Profile.Name);
        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", loadedOffline.Profile.Id);
        Assert.Null(loadedOffline.RefreshToken);

        var expiresAt = new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.Zero);
        var microsoft = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "mc-token",
            expiresAt);

        await store.SaveAsync(microsoft);
        var loadedMicrosoft = await store.LoadAsync();

        Assert.NotNull(loadedMicrosoft);
        Assert.Equal(AccountKind.Microsoft, loadedMicrosoft.Kind);
        Assert.Equal("Notch", loadedMicrosoft.Profile.Name);
        Assert.Equal("refresh-token", loadedMicrosoft.RefreshToken);
        Assert.Equal("mc-token", loadedMicrosoft.MinecraftAccessToken);
        Assert.Equal(expiresAt, loadedMicrosoft.MinecraftAccessTokenExpiresAt);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task LoadAsync_CorruptJson_ReturnsNull()
    {
        using var temp = new TempWorkspace();
        var path = Path.Combine(temp.Root, "account.json");
        await File.WriteAllTextAsync(path, "{ not valid json");
        var store = new JsonAccountStore(path);

        Assert.Null(await store.LoadAsync());
    }

    [Fact]
    public async Task ClearAsync_RemovesFileAndIsIdempotent()
    {
        using var temp = new TempWorkspace();
        var store = new JsonAccountStore(Path.Combine(temp.Root, "account.json"));
        await store.SaveAsync(AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")));
        Assert.True(File.Exists(store.FilePath));

        await store.ClearAsync();
        await store.ClearAsync();

        Assert.False(File.Exists(store.FilePath));
    }

    [Fact]
    public async Task SaveAsync_OnUnix_RestrictsFilePermissionsToOwner()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = new TempWorkspace();
        var store = new JsonAccountStore(Path.Combine(temp.Root, "account.json"));

        await store.SaveAsync(AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")));

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(store.FilePath));
    }

    private sealed class TempWorkspace : IDisposable
    {
        public TempWorkspace()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "ufook-account-tests-" + Guid.NewGuid().ToString("N"));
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
