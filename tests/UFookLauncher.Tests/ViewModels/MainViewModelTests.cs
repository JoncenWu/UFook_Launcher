using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.ViewModels;
using Xunit;

namespace UFookLauncher.Tests.ViewModels;

public class MainViewModelTests
{
    [Fact]
    public async Task LoadVersions_FiltersReleasesAndSelectsLatestRelease()
    {
        var (viewModel, _, _, _) = CreateViewModel();

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.Equal(["1.21.4", "1.20.6"], viewModel.Versions.Select(static version => version.Id));
        Assert.Equal("1.21.4", viewModel.SelectedVersion?.Id);
        Assert.Contains("2 个正式版", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
        Assert.False(viewModel.IsLoading);
    }

    [Fact]
    public async Task InstallCommand_IsDisabledUntilVersionSelected()
    {
        var (viewModel, _, _, _) = CreateViewModel();

        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.True(viewModel.InstallVersionCommand.CanExecute(null));
    }

    [Fact]
    public async Task InstallVersion_Success_InvokesInstallerAndUpdatesState()
    {
        var installer = new FakeInstaller(static (version, _, _, _) =>
            Task.FromResult(new VersionInstallResult(version.Id, 2, 3, 1234)));
        var (viewModel, _, _, _) = CreateViewModel(installer);
        viewModel.GameDirectory = "game-dir";
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.Equal("1.21.4", installer.LastVersion?.Id);
        Assert.Equal("game-dir", installer.LastGameDirectory);
        Assert.Equal(100, viewModel.ProgressPercent);
        Assert.False(viewModel.IsDownloading);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Empty(viewModel.DownloadProgressText);
        Assert.Contains("已就绪", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("新增下载 2 个文件", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("复用 3 个已校验文件", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_HashMismatch_SetsIntegrityErrorMessage()
    {
        var installer = new FakeInstaller(static (_, _, _, _) =>
            Task.FromException<VersionInstallResult>(new HashMismatchException(
                "versions/1.21.4/1.21.4.jar",
                new string('a', 40),
                new string('b', 40))));
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDownloading);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.True(viewModel.HasError);
        Assert.Contains("完整性校验失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("versions/1.21.4/1.21.4.jar", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_NetworkFailure_SetsNetworkErrorMessage()
    {
        var installer = new FakeInstaller(static (_, _, _, _) =>
            Task.FromException<VersionInstallResult>(new HttpRequestException("connection refused")));
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDownloading);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Contains("无法连接下载服务器", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_FormatFailure_SetsDataErrorMessage()
    {
        var installer = new FakeInstaller(static (_, _, _, _) =>
            Task.FromException<VersionInstallResult>(new FormatException("字段 id 缺失或为空。")));
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDownloading);
        Assert.Contains("版本详情数据格式错误", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("字段 id 缺失或为空。", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_WriteFailure_SetsWriteErrorMessage()
    {
        var installer = new FakeInstaller(static (_, _, _, _) =>
            Task.FromException<VersionInstallResult>(new IOException("磁盘空间不足")));
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDownloading);
        Assert.Contains("写入游戏目录失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("磁盘空间不足", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_Canceled_UpdatesStatusWithoutError()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installer = new FakeInstaller(async (_, _, _, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new VersionInstallResult("unused", 0, 0, 0);
        });
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        var installTask = viewModel.InstallVersionCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.IsDownloading);
        Assert.False(viewModel.LoadVersionsCommand.CanExecute(null));
        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));

        viewModel.InstallVersionCancelCommand.Execute(null);
        await installTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsDownloading);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Contains("已取消", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoadAccount_RestoresSavedOfflineSession()
    {
        var store = new FakeAccountStore
        {
            Session = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")),
        };
        var (viewModel, _, _, _) = CreateViewModel(accountStore: store);

        await viewModel.LoadAccountCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasAccount);
        Assert.Equal("Steve", viewModel.AccountDisplayName);
        Assert.Equal("离线账户", viewModel.AccountKindText);
        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", viewModel.AccountIdText);
        Assert.Equal("Steve", viewModel.OfflineUsername);
        Assert.Contains("已恢复账户", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LoadAccount_NoSavedSession_RemainsSignedOut()
    {
        var (viewModel, _, _, _) = CreateViewModel();

        await viewModel.LoadAccountCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasAccount);
        Assert.Null(viewModel.CurrentAccount);
        Assert.Equal("未登录", viewModel.AccountDisplayName);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LoadAccount_StoreFailure_SetsErrorMessage()
    {
        var store = new FakeAccountStore { LoadException = new IOException("access denied") };
        var (viewModel, _, _, _) = CreateViewModel(accountStore: store);

        await viewModel.LoadAccountCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasAccount);
        Assert.Contains("读取已保存账户失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("access denied", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInOffline_ValidUsername_SavesAndSignsIn()
    {
        var (viewModel, _, store, _) = CreateViewModel();

        viewModel.OfflineUsername = "Steve";
        await viewModel.SignInOfflineCommand.ExecuteAsync(null);

        Assert.Equal(1, store.SaveCount);
        Assert.NotNull(store.Session);
        Assert.Equal(AccountKind.Offline, store.Session.Kind);
        Assert.Equal("Steve", store.Session.Profile.Name);
        Assert.NotNull(viewModel.CurrentAccount);
        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", viewModel.AccountIdText);
        Assert.Equal("离线账户", viewModel.AccountKindText);
        Assert.Contains("已以离线账户 Steve 登录", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
        Assert.False(viewModel.IsAuthenticating);
        Assert.True(viewModel.SignInOfflineCommand.CanExecute(null));
        Assert.True(viewModel.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task SignInOffline_InvalidUsername_SetsValidationErrorWithoutSaving()
    {
        var (viewModel, _, store, _) = CreateViewModel();
        viewModel.OfflineUsername = "ab";

        await viewModel.SignInOfflineCommand.ExecuteAsync(null);

        Assert.Equal(0, store.SaveCount);
        Assert.Null(viewModel.CurrentAccount);
        Assert.Contains("3-16", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsAuthenticating);
    }

    [Fact]
    public async Task SignInOffline_SaveFailure_StillSignsInAndReportsError()
    {
        var store = new FakeAccountStore { SaveException = new IOException("disk full") };
        var (viewModel, _, _, _) = CreateViewModel(accountStore: store);
        viewModel.OfflineUsername = "Steve";

        await viewModel.SignInOfflineCommand.ExecuteAsync(null);

        Assert.NotNull(viewModel.CurrentAccount);
        Assert.Contains("保存到本地失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("disk full", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsAuthenticating);
    }

    [Fact]
    public async Task SignOut_ClearsStoreAndResetsAccount()
    {
        var store = new FakeAccountStore
        {
            Session = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")),
        };
        var (viewModel, _, _, _) = CreateViewModel(accountStore: store);
        await viewModel.LoadAccountCommand.ExecuteAsync(null);
        Assert.True(viewModel.SignOutCommand.CanExecute(null));

        await viewModel.SignOutCommand.ExecuteAsync(null);

        Assert.Equal(1, store.ClearCount);
        Assert.Null(store.Session);
        Assert.Null(viewModel.CurrentAccount);
        Assert.False(viewModel.HasAccount);
        Assert.False(viewModel.SignOutCommand.CanExecute(null));
        Assert.Contains("已退出当前账户", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInMicrosoft_NotConfigured_SetsConfigurationError()
    {
        var (viewModel, _, store, _) = CreateViewModel();

        await viewModel.SignInMicrosoftCommand.ExecuteAsync(null);

        Assert.Contains("UFOOKLAUNCHER_MS_CLIENT_ID", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Equal(0, store.SaveCount);
        Assert.False(viewModel.IsAuthenticating);
    }

    [Fact]
    public async Task SignInMicrosoft_Success_SavesSessionAndShowsAccount()
    {
        var transport = new FakeMicrosoftTransport();
        var flow = new MicrosoftAuthFlow(transport, new MicrosoftAuthOptions("client-id"));
        var (viewModel, _, store, _) = CreateViewModel(microsoftAuthFlow: flow);

        await viewModel.SignInMicrosoftCommand.ExecuteAsync(null);

        Assert.NotNull(store.Session);
        Assert.Equal(AccountKind.Microsoft, store.Session.Kind);
        Assert.Equal("Notch", store.Session.Profile.Name);
        Assert.Equal("refresh-token", store.Session.RefreshToken);
        Assert.Equal("mc-access", store.Session.MinecraftAccessToken);
        Assert.NotNull(viewModel.CurrentAccount);
        Assert.Equal("Microsoft 账户", viewModel.AccountKindText);
        Assert.Contains("已以 Microsoft 账户 Notch 登录", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
        Assert.False(viewModel.IsAuthenticating);
        Assert.False(viewModel.IsMicrosoftSignInPending);
        Assert.Equal(string.Empty, viewModel.MicrosoftSignInPrompt);
    }

    [Fact]
    public async Task SignInMicrosoft_Pending_ShowsDeviceCodePromptAndCanCancel()
    {
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new FakeMicrosoftTransport
        {
            PollAsync = async (_, cancellationToken) =>
            {
                pollStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return MicrosoftTokenPollResult.Pending;
            },
        };
        var flow = new MicrosoftAuthFlow(transport, new MicrosoftAuthOptions("client-id"));
        var (viewModel, _, store, _) = CreateViewModel(microsoftAuthFlow: flow);

        var signInTask = viewModel.SignInMicrosoftCommand.ExecuteAsync(null);
        await pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.IsAuthenticating);
        Assert.True(viewModel.IsMicrosoftSignInPending);
        Assert.Contains("https://example.test/device", viewModel.MicrosoftSignInPrompt, StringComparison.Ordinal);
        Assert.Contains("ABCD-1234", viewModel.MicrosoftSignInPrompt, StringComparison.Ordinal);
        Assert.False(viewModel.SignInOfflineCommand.CanExecute(null));
        Assert.False(viewModel.SignInMicrosoftCommand.CanExecute(null));
        Assert.False(viewModel.SignOutCommand.CanExecute(null));

        viewModel.SignInMicrosoftCancelCommand.Execute(null);
        await signInTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsAuthenticating);
        Assert.False(viewModel.IsMicrosoftSignInPending);
        Assert.Equal(string.Empty, viewModel.MicrosoftSignInPrompt);
        Assert.Null(viewModel.CurrentAccount);
        Assert.Equal(0, store.SaveCount);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Contains("已取消 Microsoft 登录", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInMicrosoft_AuthError_SetsMappedMessage()
    {
        var transport = new FakeMicrosoftTransport
        {
            PollAsync = static (_, _) => Task.FromException<MicrosoftTokenPollResult>(
                new MicrosoftAuthException(MicrosoftAuthErrorCodes.ExpiredToken, "设备码已过期。")),
        };
        var flow = new MicrosoftAuthFlow(transport, new MicrosoftAuthOptions("client-id"));
        var (viewModel, _, store, _) = CreateViewModel(microsoftAuthFlow: flow);

        await viewModel.SignInMicrosoftCommand.ExecuteAsync(null);

        Assert.Null(viewModel.CurrentAccount);
        Assert.Equal(0, store.SaveCount);
        Assert.Contains("Microsoft 登录失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("设备码已过期", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsAuthenticating);
        Assert.False(viewModel.IsMicrosoftSignInPending);
    }

    [Fact]
    public async Task SignInMicrosoft_Timeout_SetsTimeoutMessage()
    {
        var transport = new FakeMicrosoftTransport
        {
            PollAsync = static (_, _) => Task.FromException<MicrosoftTokenPollResult>(
                new TaskCanceledException("timeout")),
        };
        var flow = new MicrosoftAuthFlow(transport, new MicrosoftAuthOptions("client-id"));
        var (viewModel, _, _, _) = CreateViewModel(microsoftAuthFlow: flow);

        await viewModel.SignInMicrosoftCommand.ExecuteAsync(null);

        Assert.Contains("Microsoft 登录超时", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.CurrentAccount);
    }

    [Fact]
    public async Task LoadConfig_AppliesSavedGameDirectoryToActiveAndInput()
    {
        var saved = CreateAbsolutePath("ufook-saved-game");
        var configStore = new FakeConfigStore { Config = new LauncherConfig(saved) };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);

        await viewModel.LoadConfigCommand.ExecuteAsync(null);

        Assert.Equal(saved, viewModel.GameDirectory);
        Assert.Equal(saved, viewModel.GameDirectoryInput);
        Assert.Equal($"当前生效：{saved}", viewModel.GameDirectorySummary);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LoadConfig_NoSavedConfig_KeepsDefaultGameDirectory()
    {
        var (viewModel, _, _, _) = CreateViewModel();
        var defaultDirectory = viewModel.DefaultGameDirectory;

        Assert.Equal(defaultDirectory, viewModel.GameDirectory);
        Assert.Equal(defaultDirectory, viewModel.GameDirectoryInput);

        await viewModel.LoadConfigCommand.ExecuteAsync(null);

        Assert.Equal(defaultDirectory, viewModel.GameDirectory);
        Assert.Equal(defaultDirectory, viewModel.GameDirectoryInput);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LoadConfig_StoreFailure_SetsErrorMessageAndKeepsDefault()
    {
        var configStore = new FakeConfigStore { LoadException = new IOException("access denied") };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);
        var defaultDirectory = viewModel.DefaultGameDirectory;

        await viewModel.LoadConfigCommand.ExecuteAsync(null);

        Assert.Equal(defaultDirectory, viewModel.GameDirectory);
        Assert.Equal(defaultDirectory, viewModel.GameDirectoryInput);
        Assert.Contains("读取启动器配置失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("access denied", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameDirectory_ValidInput_NormalizesAndPersistsConfig()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        var target = CreateAbsolutePath("ufook-new-game");

        viewModel.GameDirectoryInput = $"  {target}{Path.DirectorySeparatorChar}  ";
        await viewModel.SaveGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(1, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.Equal(target, configStore.Config.GameDirectory);
        Assert.Equal(target, viewModel.GameDirectory);
        Assert.Equal(target, viewModel.GameDirectoryInput);
        Assert.Equal($"当前生效：{target}", viewModel.GameDirectorySummary);
        Assert.Contains("游戏目录已设置为", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task SaveGameDirectory_InvalidInput_DoesNotSaveOrChangeActiveDirectory()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        var activeBefore = viewModel.GameDirectory;

        viewModel.GameDirectoryInput = Path.Combine("relative", "game");
        await viewModel.SaveGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Null(configStore.Config);
        Assert.Equal(activeBefore, viewModel.GameDirectory);
        Assert.Contains("绝对路径", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("未保存", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameDirectory_StoreFailure_KeepsActiveDirectoryAndKeepsInput()
    {
        var configStore = new FakeConfigStore { SaveException = new IOException("disk full") };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);
        var activeBefore = viewModel.GameDirectory;
        var target = CreateAbsolutePath("ufook-failed-game");

        viewModel.GameDirectoryInput = target;
        await viewModel.SaveGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Equal(activeBefore, viewModel.GameDirectory);
        Assert.Equal(target, viewModel.GameDirectoryInput);
        Assert.Contains("保存启动器配置失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("disk full", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResetGameDirectory_RestoresDefaultAndPersists()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        var defaultDirectory = viewModel.DefaultGameDirectory;
        viewModel.GameDirectoryInput = CreateAbsolutePath("ufook-custom-game");

        await viewModel.ResetGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(1, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.Equal(defaultDirectory, configStore.Config.GameDirectory);
        Assert.Equal(defaultDirectory, viewModel.GameDirectory);
        Assert.Equal(defaultDirectory, viewModel.GameDirectoryInput);
        Assert.Contains("已恢复默认游戏目录", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task ResetGameDirectory_StoreFailure_KeepsActiveDirectoryAndSetsError()
    {
        var configStore = new FakeConfigStore { SaveException = new IOException("read-only") };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);
        var activeBefore = viewModel.GameDirectory;
        viewModel.GameDirectoryInput = CreateAbsolutePath("ufook-custom-game");

        await viewModel.ResetGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Equal(activeBefore, viewModel.GameDirectory);
        Assert.Contains("保存启动器配置失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("read-only", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GameDirectoryCommands_DisabledWhileDownloading()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installer = new FakeInstaller(async (_, _, _, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new VersionInstallResult("unused", 0, 0, 0);
        });
        var (viewModel, _, _, _) = CreateViewModel(installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.True(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.True(viewModel.ResetGameDirectoryCommand.CanExecute(null));

        var installTask = viewModel.InstallVersionCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.False(viewModel.ResetGameDirectoryCommand.CanExecute(null));

        viewModel.InstallVersionCancelCommand.Execute(null);
        await installTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.True(viewModel.ResetGameDirectoryCommand.CanExecute(null));
    }

    [Fact]
    public async Task ApplyPickedGameDirectory_UpdatesInputOnlyUntilSaved()
    {
        var (viewModel, _, _, _) = CreateViewModel();
        var activeBefore = viewModel.GameDirectory;
        var picked = CreateAbsolutePath("ufook-picked-game");

        viewModel.ApplyPickedGameDirectory(picked);

        Assert.Equal(picked, viewModel.GameDirectoryInput);
        Assert.Equal(activeBefore, viewModel.GameDirectory);
        Assert.Contains("保存目录", viewModel.StatusMessage, StringComparison.Ordinal);

        viewModel.ApplyPickedGameDirectory("   ");

        Assert.Equal(picked, viewModel.GameDirectoryInput);

        viewModel.ReportGameDirectoryPickerError("permission denied");

        Assert.Contains("选择游戏目录失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("permission denied", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    private static (MainViewModel ViewModel, FakeInstaller Installer, FakeAccountStore AccountStore, FakeConfigStore ConfigStore) CreateViewModel(
        FakeInstaller? installer = null,
        FakeAccountStore? accountStore = null,
        FakeConfigStore? configStore = null,
        MicrosoftAuthFlow? microsoftAuthFlow = null)
    {
        var manifest = new VersionManifest(
            new VersionManifestLatest("1.21.4", "25w02a"),
            [
                CreateEntry("1.21.4", "release"),
                CreateEntry("25w02a", "snapshot"),
                CreateEntry("1.20.6", "release"),
            ]);
        var fakeInstaller = installer ?? new FakeInstaller();
        var fakeAccountStore = accountStore ?? new FakeAccountStore();
        var fakeConfigStore = configStore ?? new FakeConfigStore();
        var viewModel = new MainViewModel(
            new FakeManifestSource(manifest),
            fakeInstaller,
            fakeAccountStore,
            fakeConfigStore,
            microsoftAuthFlow);
        return (viewModel, fakeInstaller, fakeAccountStore, fakeConfigStore);
    }

    private static string CreateAbsolutePath(string leaf)
    {
        var path = Path.Combine(Path.GetTempPath(), leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static VersionEntry CreateEntry(string id, string type)
    {
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new VersionEntry(
            id,
            type,
            new Uri($"https://example.test/versions/{id}.json"),
            timestamp,
            timestamp,
            new string('a', 40));
    }

    private sealed class FakeManifestSource(VersionManifest manifest) : IVersionManifestSource
    {
        public Task<VersionManifest> FetchAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(manifest);
    }

    private sealed class FakeConfigStore : IConfigStore
    {
        public LauncherConfig? Config { get; set; }

        public int SaveCount { get; private set; }

        public Exception? LoadException { get; set; }

        public Exception? SaveException { get; set; }

        public Task<LauncherConfig?> LoadAsync(CancellationToken cancellationToken = default) =>
            LoadException is null
                ? Task.FromResult(Config)
                : Task.FromException<LauncherConfig?>(LoadException);

        public Task SaveAsync(LauncherConfig config, CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
            {
                return Task.FromException(SaveException);
            }

            Config = config;
            SaveCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAccountStore : IAccountStore
    {
        public AccountSession? Session { get; set; }

        public int SaveCount { get; private set; }

        public int ClearCount { get; private set; }

        public Exception? LoadException { get; set; }

        public Exception? SaveException { get; set; }

        public Exception? ClearException { get; set; }

        public Task<AccountSession?> LoadAsync(CancellationToken cancellationToken = default) =>
            LoadException is null
                ? Task.FromResult(Session)
                : Task.FromException<AccountSession?>(LoadException);

        public Task SaveAsync(AccountSession session, CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
            {
                return Task.FromException(SaveException);
            }

            Session = session;
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            if (ClearException is not null)
            {
                return Task.FromException(ClearException);
            }

            Session = null;
            ClearCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeMicrosoftTransport : IMicrosoftAuthTransport
    {
        public Func<MicrosoftAuthOptions, CancellationToken, Task<MicrosoftTokenPollResult>> PollAsync { get; set; } =
            static (_, _) => Task.FromResult(new MicrosoftTokenPollResult(
                MicrosoftTokenPollStatus.Success,
                "ms-access",
                "refresh-token"));

        public Task<DeviceCodeChallenge> RequestDeviceCodeAsync(
            MicrosoftAuthOptions options,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new DeviceCodeChallenge(
                "device-code",
                "ABCD-1234",
                new Uri("https://example.test/device"),
                TimeSpan.FromMinutes(15),
                TimeSpan.FromSeconds(5)));

        public Task<MicrosoftTokenPollResult> PollTokenAsync(
            MicrosoftAuthOptions options,
            string deviceCode,
            CancellationToken cancellationToken = default) =>
            PollAsync(options, cancellationToken);

        public Task<MicrosoftTokenPollResult> RefreshTokenAsync(
            MicrosoftAuthOptions options,
            string refreshToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new MicrosoftTokenPollResult(
                MicrosoftTokenPollStatus.Success,
                "ms-access",
                "refresh-token"));

        public Task<XboxLiveToken> AuthenticateXboxLiveAsync(
            string microsoftAccessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new XboxLiveToken("xbl-token", "xbl-uhs"));

        public Task<XboxXstsToken> AuthorizeXboxXstsAsync(
            string xboxLiveToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new XboxXstsToken("xsts-token", "xsts-uhs"));

        public Task<MinecraftAccessToken> LoginMinecraftAsync(
            string xstsToken,
            string userHash,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new MinecraftAccessToken(
                "mc-access",
                new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero)));

        public Task<PlayerProfile> GetMinecraftProfileAsync(
            string minecraftAccessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"));
    }

    private sealed class FakeInstaller : IVersionInstaller
    {
        private readonly Func<VersionEntry, string, IProgress<VersionInstallProgress>?, CancellationToken, Task<VersionInstallResult>> _handler;

        public FakeInstaller(
            Func<VersionEntry, string, IProgress<VersionInstallProgress>?, CancellationToken, Task<VersionInstallResult>>? handler = null)
        {
            _handler = handler ?? (static (version, _, _, _) =>
                Task.FromResult(new VersionInstallResult(version.Id, 0, 0, 0)));
        }

        public VersionEntry? LastVersion { get; private set; }

        public string? LastGameDirectory { get; private set; }

        public Task<VersionInstallResult> InstallAsync(
            VersionEntry version,
            string gameDirectory,
            IProgress<VersionInstallProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            LastVersion = version;
            LastGameDirectory = gameDirectory;
            return _handler(version, gameDirectory, progress, cancellationToken);
        }
    }
}
