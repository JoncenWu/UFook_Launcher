using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Launch;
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
    public async Task LoadVersions_DefaultFilter_ShowsReleaseTypeLabelAndReleaseDate()
    {
        var (viewModel, _, _, _) = CreateViewModel();

        Assert.True(viewModel.IsVersionListEmpty);
        Assert.Contains("尚未加载版本清单", viewModel.VersionListEmptyText, StringComparison.Ordinal);

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.All(viewModel.Versions, static item =>
        {
            Assert.Equal("正式版", item.TypeLabel);
            Assert.Equal("2026-01-01", item.ReleaseDateText);
            Assert.Equal("正式版 · 2026-01-01", item.SummaryText);
        });
        Assert.Equal(
            ["正式版", "快照", "旧版 Beta", "旧版 Alpha", "全部"],
            viewModel.VersionTypeOptions.Select(static option => option.Label));
        Assert.Equal(VersionTypeSelection.Release, viewModel.SelectedVersionType?.Selection);
        Assert.False(viewModel.IsVersionListEmpty);
    }

    [Fact]
    public async Task LoadVersions_SwitchingTypeFilter_ShowsMatchingTypes()
    {
        var (viewModel, _, _, _) = CreateViewModel();
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        viewModel.SelectedVersionType = VersionTypeOption.Snapshot;

        Assert.Equal(["25w02a"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("25w02a", viewModel.SelectedVersion?.Id);
        Assert.Contains("1 个快照", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("当前选择 25w02a", viewModel.StatusMessage, StringComparison.Ordinal);

        viewModel.SelectedVersionType = VersionTypeOption.All;

        Assert.Equal(["1.21.4", "25w02a", "1.20.6"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("25w02a", viewModel.SelectedVersion?.Id);
        Assert.Contains("3 个版本", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VersionSearch_FiltersByIdIgnoringCase_AndKeepsVisibleSelection()
    {
        var (viewModel, _, _, _) = CreateViewModel();
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        viewModel.SelectedVersionType = VersionTypeOption.All;

        viewModel.VersionSearchText = "1.20";

        Assert.Equal(["1.20.6"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("1.20.6", viewModel.SelectedVersion?.Id);

        viewModel.VersionSearchText = "  25W  ";

        Assert.Equal(["25w02a"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("25w02a", viewModel.SelectedVersion?.Id);

        viewModel.VersionSearchText = string.Empty;

        Assert.Equal(["1.21.4", "25w02a", "1.20.6"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("25w02a", viewModel.SelectedVersion?.Id);
    }

    [Fact]
    public async Task VersionSearch_NoMatch_ShowsEmptyStateAndDisablesCommands()
    {
        var (viewModel, _, _, _) = CreateViewModel();
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        viewModel.VersionSearchText = "no-such-version";

        Assert.Empty(viewModel.Versions);
        Assert.Null(viewModel.SelectedVersion);
        Assert.True(viewModel.IsVersionListEmpty);
        Assert.Contains("没有符合搜索或筛选条件的版本", viewModel.VersionListEmptyText, StringComparison.Ordinal);
        Assert.Contains("没有符合当前搜索或筛选条件的版本", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));
        Assert.False(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.False(viewModel.LaunchGameCommand.CanExecute(null));

        viewModel.VersionSearchText = string.Empty;

        Assert.Equal(["1.21.4", "1.20.6"], viewModel.Versions.Select(static item => item.Id));
        Assert.Equal("1.21.4", viewModel.SelectedVersion?.Id);
        Assert.False(viewModel.IsVersionListEmpty);
        Assert.True(viewModel.InstallVersionCommand.CanExecute(null));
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
    public async Task LoadVersions_MarksInstalledVersionsFromScanner()
    {
        var scanner = new FakeInstalledVersionScanner
        {
            Handler = static _ => new HashSet<string>(StringComparer.Ordinal) { "1.20.6" },
        };
        var (viewModel, _, _, _) = CreateViewModel(installedVersionScanner: scanner);
        viewModel.GameDirectory = "game-dir";

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.Equal(["game-dir"], scanner.GameDirectories);
        Assert.False(viewModel.Versions.Single(static item => item.Id == "1.21.4").IsInstalled);
        Assert.True(viewModel.Versions.Single(static item => item.Id == "1.20.6").IsInstalled);
    }

    [Fact]
    public async Task VersionFilter_ResetsJavaStateOnlyWhenSelectionChanges()
    {
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>(
                [new JavaRuntimeInfo("/usr/bin/java", JavaVersion.Parse("21.0.3"), JavaRuntimeSource.System)]),
        };
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeDetector: detector);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);
        Assert.NotNull(viewModel.SelectedJavaRuntime);

        viewModel.SelectedVersionType = VersionTypeOption.All;

        Assert.Equal("1.21.4", viewModel.SelectedVersion?.Id);
        Assert.NotNull(viewModel.SelectedJavaRuntime);

        viewModel.VersionSearchText = "1.20";

        Assert.Equal("1.20.6", viewModel.SelectedVersion?.Id);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.Equal(0, viewModel.RequiredJavaMajorVersion);
        Assert.Contains("点击“检测并匹配 Java”", viewModel.JavaRuntimeRequirementText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallVersion_RefreshesInstalledMarkerWithoutResettingJavaState()
    {
        var installed = new HashSet<string>(StringComparer.Ordinal);
        var scanner = new FakeInstalledVersionScanner { Handler = _ => installed };
        var installer = new FakeInstaller((version, _, _, _) =>
        {
            installed.Add(version.Id);
            return Task.FromResult(new VersionInstallResult(version.Id, 1, 1, 10));
        });
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>(
                [new JavaRuntimeInfo("/usr/bin/java", JavaVersion.Parse("21.0.3"), JavaRuntimeSource.System)]),
        };
        var (viewModel, _, _, _) = CreateViewModel(
            installer: installer,
            javaRuntimeDetector: detector,
            installedVersionScanner: scanner);
        viewModel.GameDirectory = "game-dir";
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);
        Assert.NotNull(viewModel.SelectedJavaRuntime);
        Assert.False(viewModel.SelectedVersion!.IsInstalled);

        await viewModel.InstallVersionCommand.ExecuteAsync(null);

        Assert.True(viewModel.SelectedVersion!.IsInstalled);
        Assert.NotNull(viewModel.SelectedJavaRuntime);
        Assert.Contains("已就绪", viewModel.StatusMessage, StringComparison.Ordinal);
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
        Assert.Contains("版本数据格式错误", viewModel.ErrorMessage, StringComparison.Ordinal);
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
    public async Task SaveGameDirectory_RefreshesInstalledMarkersForNewDirectory()
    {
        var newDirectory = CreateAbsolutePath("m7-saved-game");
        var scanner = new FakeInstalledVersionScanner
        {
            Handler = directory => string.Equals(directory, newDirectory, StringComparison.Ordinal)
                ? new HashSet<string>(StringComparer.Ordinal) { "1.20.6" }
                : new HashSet<string>(StringComparer.Ordinal),
        };
        var (viewModel, _, _, _) = CreateViewModel(installedVersionScanner: scanner);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        viewModel.GameDirectoryInput = newDirectory;
        await viewModel.SaveGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(newDirectory, viewModel.GameDirectory);
        Assert.Contains(newDirectory, scanner.GameDirectories);
        Assert.False(viewModel.Versions.Single(static item => item.Id == "1.21.4").IsInstalled);
        Assert.True(viewModel.Versions.Single(static item => item.Id == "1.20.6").IsInstalled);
        Assert.Contains("游戏目录已设置为", viewModel.StatusMessage, StringComparison.Ordinal);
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
    public async Task LoadConfig_RestoresLaunchSettingsInputsAndSummary()
    {
        var saved = CreateAbsolutePath("ufook-settings-game");
        var settings = new GameLaunchSettings(512, 4096, "-XX:+UseG1GC", "--width 1280");
        var configStore = new FakeConfigStore { Config = new LauncherConfig(saved, settings) };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);

        Assert.Contains("内存使用 JVM 默认值", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Contains("未设置自定义 JVM 参数", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Contains("未设置自定义游戏参数", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);

        await viewModel.LoadConfigCommand.ExecuteAsync(null);

        Assert.Equal(saved, viewModel.GameDirectory);
        Assert.Equal("512", viewModel.MinimumMemoryText);
        Assert.Equal("4096", viewModel.MaximumMemoryText);
        Assert.Equal("-XX:+UseG1GC", viewModel.ExtraJvmArgumentsText);
        Assert.Equal("--width 1280", viewModel.ExtraGameArgumentsText);
        Assert.Contains("当前生效：最小内存 512 MB，最大内存 4096 MB", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Contains("自定义 JVM 参数：-XX:+UseG1GC", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Contains("自定义游戏参数：--width 1280", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task SaveLaunchSettings_ValidInput_NormalizesPersistsAndUpdatesSummary()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        var gameDirectory = viewModel.GameDirectory;
        viewModel.MinimumMemoryText = " 512 ";
        viewModel.MaximumMemoryText = "4096";
        viewModel.ExtraJvmArgumentsText = "  -XX:+UseG1GC  ";
        viewModel.ExtraGameArgumentsText = " --width 1280 ";

        Assert.Contains("内存使用 JVM 默认值", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);

        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        Assert.Equal(1, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.Equal(gameDirectory, configStore.Config.GameDirectory);
        Assert.Equal(512, configStore.Config.LaunchSettings.MinimumMemoryMegabytes);
        Assert.Equal(4096, configStore.Config.LaunchSettings.MaximumMemoryMegabytes);
        Assert.Equal("-XX:+UseG1GC", configStore.Config.LaunchSettings.ExtraJvmArguments);
        Assert.Equal("--width 1280", configStore.Config.LaunchSettings.ExtraGameArguments);
        Assert.Equal("512", viewModel.MinimumMemoryText);
        Assert.Equal("4096", viewModel.MaximumMemoryText);
        Assert.Equal("-XX:+UseG1GC", viewModel.ExtraJvmArgumentsText);
        Assert.Equal("--width 1280", viewModel.ExtraGameArgumentsText);
        Assert.Contains("启动设置已保存", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("最小内存 512 MB", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("最大内存 4096 MB", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("最小内存 512 MB，最大内存 4096 MB", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Contains("自定义 JVM 参数：-XX:+UseG1GC", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task SaveLaunchSettings_ClearedInputs_PersistsDefaultSettings()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        viewModel.MinimumMemoryText = "512";
        viewModel.MaximumMemoryText = "2048";
        viewModel.ExtraJvmArgumentsText = "-XX:+UseG1GC";
        viewModel.ExtraGameArgumentsText = "--demo";
        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        viewModel.MinimumMemoryText = string.Empty;
        viewModel.MaximumMemoryText = "  ";
        viewModel.ExtraJvmArgumentsText = string.Empty;
        viewModel.ExtraGameArgumentsText = "   ";
        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        Assert.Equal(2, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.True(configStore.Config.LaunchSettings.IsDefault);
        Assert.Equal(string.Empty, viewModel.MinimumMemoryText);
        Assert.Equal(string.Empty, viewModel.MaximumMemoryText);
        Assert.Equal(string.Empty, viewModel.ExtraJvmArgumentsText);
        Assert.Equal(string.Empty, viewModel.ExtraGameArgumentsText);
        Assert.Contains("内存使用 JVM 默认值", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData("abc", "4096", "最小内存必须为 64–1048576 之间的整数（MB）")]
    [InlineData("512", "0", "最大内存必须为 64–1048576 之间的整数（MB）")]
    [InlineData("4096", "512", "最小内存不能大于最大内存")]
    public async Task SaveLaunchSettings_InvalidMemory_DoesNotSaveAndSetsError(string minimum, string maximum, string expectedError)
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        viewModel.MinimumMemoryText = minimum;
        viewModel.MaximumMemoryText = maximum;

        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Null(configStore.Config);
        Assert.Contains(expectedError, viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("启动设置未保存", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("内存使用 JVM 默认值", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveLaunchSettings_UnterminatedQuote_DoesNotSaveAndSetsError()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        viewModel.ExtraJvmArgumentsText = "-Ddir=\"C:\\Program Files";

        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Contains("自定义 JVM 参数中的引号未闭合", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("启动设置未保存", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal("-Ddir=\"C:\\Program Files", viewModel.ExtraJvmArgumentsText);
    }

    [Fact]
    public async Task SaveLaunchSettings_StoreFailure_KeepsSavedSettingsAndKeepsInputs()
    {
        var configStore = new FakeConfigStore { SaveException = new IOException("disk full") };
        var (viewModel, _, _, _) = CreateViewModel(configStore: configStore);
        viewModel.MinimumMemoryText = "512";
        viewModel.MaximumMemoryText = "2048";

        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);

        Assert.Equal(0, configStore.SaveCount);
        Assert.Equal("512", viewModel.MinimumMemoryText);
        Assert.Equal("2048", viewModel.MaximumMemoryText);
        Assert.Contains("保存启动器配置失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("disk full", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("内存使用 JVM 默认值", viewModel.LaunchSettingsSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameDirectory_PreservesSavedLaunchSettings()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        viewModel.MinimumMemoryText = "512";
        viewModel.MaximumMemoryText = "2048";
        viewModel.ExtraJvmArgumentsText = "-XX:+UseG1GC";
        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);
        var target = CreateAbsolutePath("m8-saved-game");

        viewModel.GameDirectoryInput = target;
        await viewModel.SaveGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(2, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.Equal(target, configStore.Config.GameDirectory);
        Assert.Equal(512, configStore.Config.LaunchSettings.MinimumMemoryMegabytes);
        Assert.Equal(2048, configStore.Config.LaunchSettings.MaximumMemoryMegabytes);
        Assert.Equal("-XX:+UseG1GC", configStore.Config.LaunchSettings.ExtraJvmArguments);
        Assert.Equal("512", viewModel.MinimumMemoryText);
    }

    [Fact]
    public async Task ResetGameDirectory_PreservesSavedLaunchSettings()
    {
        var (viewModel, _, _, configStore) = CreateViewModel();
        viewModel.MinimumMemoryText = "256";
        viewModel.MaximumMemoryText = "1024";
        viewModel.ExtraGameArgumentsText = "--demo";
        await viewModel.SaveLaunchSettingsCommand.ExecuteAsync(null);
        viewModel.GameDirectoryInput = CreateAbsolutePath("m8-custom-game");

        await viewModel.ResetGameDirectoryCommand.ExecuteAsync(null);

        Assert.Equal(2, configStore.SaveCount);
        Assert.NotNull(configStore.Config);
        Assert.Equal(viewModel.DefaultGameDirectory, configStore.Config.GameDirectory);
        Assert.Equal(256, configStore.Config.LaunchSettings.MinimumMemoryMegabytes);
        Assert.Equal(1024, configStore.Config.LaunchSettings.MaximumMemoryMegabytes);
        Assert.Equal("--demo", configStore.Config.LaunchSettings.ExtraGameArguments);
    }

    [Fact]
    public async Task LaunchSettingsCommands_DisabledWhileDownloading()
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

        Assert.True(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.True(viewModel.IsLaunchSettingsEditingEnabled);

        var installTask = viewModel.InstallVersionCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.False(viewModel.IsLaunchSettingsEditingEnabled);

        viewModel.InstallVersionCancelCommand.Execute(null);
        await installTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.True(viewModel.IsLaunchSettingsEditingEnabled);
    }

    [Fact]
    public async Task LaunchSettingsCommands_DisabledWhileGameRunning()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeGameLauncher(async (_, _, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new GameLaunchResult(0);
        });
        var (viewModel, _, _, _) = await CreateLaunchReadyViewModelAsync(launcher);

        Assert.True(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.True(viewModel.IsLaunchSettingsEditingEnabled);

        var launchTask = viewModel.LaunchGameCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.IsGameRunning);
        Assert.False(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.False(viewModel.IsLaunchSettingsEditingEnabled);

        viewModel.LaunchGameCancelCommand.Execute(null);
        await launchTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsGameRunning);
        Assert.True(viewModel.SaveLaunchSettingsCommand.CanExecute(null));
        Assert.True(viewModel.IsLaunchSettingsEditingEnabled);
    }

    [Fact]
    public async Task LaunchGame_UsesSavedLaunchSettingsInPlan()
    {
        var savedDirectory = CreateAbsolutePath("m8-launch-settings-game");
        var settings = new GameLaunchSettings(
            512,
            2048,
            "-XX:+UseG1GC -Ddir=\"${game_directory}\"",
            "--width 1280 --title \"Hello World\"");
        var configStore = new FakeConfigStore { Config = new LauncherConfig(savedDirectory, settings) };
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            configStore: configStore);

        viewModel.MaximumMemoryText = "9999";
        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.NotNull(fakeLauncher.LastPlan);
        var arguments = fakeLauncher.LastPlan!.Arguments;
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(viewModel.GameDirectory));
        Assert.Contains("-Xms512M", arguments);
        Assert.Contains("-Xmx2048M", arguments);
        Assert.DoesNotContain("-Xmx9999M", arguments);
        Assert.Contains("-XX:+UseG1GC", arguments);
        Assert.Contains("-Ddir=" + root, arguments);
        Assert.Equal(["--width", "1280", "--title", "Hello World"], arguments.TakeLast(4));
        Assert.Equal("游戏 1.21.4 已退出（退出码 0）。", viewModel.StatusMessage);
        Assert.Null(viewModel.ErrorMessage);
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

    [Fact]
    public async Task JavaRuntimeCommands_AreDisabledUntilVersionSelected()
    {
        var (viewModel, _, _, _) = CreateViewModel();

        Assert.False(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.False(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));
        Assert.Equal("选择版本后点击“检测并匹配 Java”解析所需运行时。", viewModel.JavaRuntimeRequirementText);

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.True(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.True(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));
    }

    [Fact]
    public async Task MatchJavaRuntime_ResolvesRequirementAndSelectsManagedRuntime()
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = static (version, _) => Task.FromResult(
                FakeVersionMetadataSource.CreateMetadata(version.Id, new JavaVersionInfo("java-runtime-delta", 21))),
        };
        var systemRuntime = new JavaRuntimeInfo("/usr/bin/java", JavaVersion.Parse("21.0.1"), JavaRuntimeSource.System);
        var managedRuntime = new JavaRuntimeInfo(
            "/managed/runtime/java-21/bin/java",
            JavaVersion.Parse("21.0.5"),
            JavaRuntimeSource.Managed);
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>([systemRuntime, managedRuntime]),
        };
        var (viewModel, _, _, _) = CreateViewModel(metadataSource: metadataSource, javaRuntimeDetector: detector);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        viewModel.GameDirectory = "/managed";

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(21, viewModel.RequiredJavaMajorVersion);
        Assert.Contains("版本 1.21.4 需要 Java 21", viewModel.JavaRuntimeRequirementText, StringComparison.Ordinal);
        Assert.Equal(1, metadataSource.TotalFetchCount);
        Assert.Equal("/managed", detector.LastGameDirectory);
        Assert.Equal(2, viewModel.DetectedJavaRuntimes.Count);
        Assert.Equal("Java 21.0.1（系统）", viewModel.DetectedJavaRuntimes[0].Summary);
        Assert.Equal("Java 21.0.5（启动器管理）", viewModel.DetectedJavaRuntimes[1].Summary);
        Assert.Same(managedRuntime, viewModel.SelectedJavaRuntime);
        Assert.True(viewModel.HasMatchedJavaRuntimeText);
        Assert.Contains("已匹配 Java 21.0.5", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("启动器管理", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("/managed/runtime/java-21/bin/java", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.False(viewModel.IsDetectingJava);
        Assert.False(viewModel.IsInstallingJava);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task MatchJavaRuntime_ReusesCachedRequirementAndRefetchesWhenVersionChanges()
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = (version, _) => Task.FromResult(FakeVersionMetadataSource.CreateMetadata(
                version.Id,
                new JavaVersionInfo("java-runtime", version.Id == "1.21.4" ? 21 : 17))),
        };
        var detector = new FakeJavaRuntimeDetector();
        var (viewModel, _, _, _) = CreateViewModel(metadataSource: metadataSource, javaRuntimeDetector: detector);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);
        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(1, metadataSource.TotalFetchCount);
        Assert.Equal(1, metadataSource.FetchCounts["1.21.4"]);
        Assert.Equal(2, detector.DetectCount);

        viewModel.SelectedVersion = viewModel.Versions.Single(version => version.Id == "1.20.6");

        Assert.Equal(0, viewModel.RequiredJavaMajorVersion);
        Assert.Equal(string.Empty, viewModel.MatchedJavaRuntimeText);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.Contains("点击“检测并匹配 Java”", viewModel.JavaRuntimeRequirementText, StringComparison.Ordinal);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(17, viewModel.RequiredJavaMajorVersion);
        Assert.Equal(1, metadataSource.FetchCounts["1.20.6"]);
        Assert.Equal(2, metadataSource.TotalFetchCount);
        Assert.Equal(3, detector.DetectCount);
    }

    [Fact]
    public async Task MatchJavaRuntime_NoMatchingRuntime_SuggestsDownload()
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = static (version, _) => Task.FromResult(
                FakeVersionMetadataSource.CreateMetadata(version.Id, new JavaVersionInfo("java-runtime", 21))),
        };
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>(
                [new JavaRuntimeInfo("/usr/bin/java", JavaVersion.Parse("1.8.0_392"), JavaRuntimeSource.System)]),
        };
        var (viewModel, _, _, _) = CreateViewModel(metadataSource: metadataSource, javaRuntimeDetector: detector);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(21, viewModel.RequiredJavaMajorVersion);
        Assert.Single(viewModel.DetectedJavaRuntimes);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.Contains("未找到 Java 21 运行时", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("下载 Java 运行时", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("没有符合版本 1.21.4 要求的 Java 21", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData("http", "无法连接服务器")]
    [InlineData("timeout", "检测 Java 运行时超时")]
    [InlineData("format", "版本详情数据格式错误")]
    [InlineData("io", "检测 Java 运行时失败：access denied")]
    public async Task MatchJavaRuntime_MetadataFailure_SetsMappedErrorMessage(string kind, string expected)
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = (_, _) => Task.FromException<VersionMetadata>(kind switch
            {
                "http" => new HttpRequestException("connection refused"),
                "timeout" => new TaskCanceledException("timeout"),
                "format" => new FormatException("字段 javaVersion.majorVersion 缺失。"),
                _ => new IOException("access denied"),
            }),
        };
        var (viewModel, _, _, _) = CreateViewModel(metadataSource: metadataSource);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDetectingJava);
        Assert.Equal(0, viewModel.RequiredJavaMajorVersion);
        Assert.Empty(viewModel.DetectedJavaRuntimes);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.Contains(expected, viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MatchJavaRuntime_DetectorFailure_SetsMappedErrorMessage()
    {
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = (_, _) => Task.FromException<IReadOnlyList<JavaRuntimeInfo>>(new IOException("permission denied")),
        };
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeDetector: detector);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDetectingJava);
        Assert.Equal(21, viewModel.RequiredJavaMajorVersion);
        Assert.Empty(viewModel.DetectedJavaRuntimes);
        Assert.Contains("检测 Java 运行时失败：permission denied", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadJavaRuntime_InstallsAndRefreshesDetectedList()
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = static (version, _) => Task.FromResult(
                FakeVersionMetadataSource.CreateMetadata(version.Id, new JavaVersionInfo("java-runtime", 21))),
        };
        var installed = new JavaRuntimeInfo(
            "/managed/runtime/java-21/bin/java",
            JavaVersion.Parse("21.0.13"),
            JavaRuntimeSource.Managed);
        var installer = new FakeJavaRuntimeInstaller((_, _, _, _) => Task.FromResult(installed));
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>([installed]),
        };
        var (viewModel, _, _, _) = CreateViewModel(
            metadataSource: metadataSource,
            javaRuntimeDetector: detector,
            javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        viewModel.GameDirectory = "/managed";

        await viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(1, metadataSource.TotalFetchCount);
        Assert.Equal(1, installer.CallCount);
        Assert.Equal(21, installer.LastMajorVersion);
        Assert.Equal("/managed", installer.LastGameDirectory);
        Assert.Equal(1, detector.DetectCount);
        Assert.Equal(21, viewModel.RequiredJavaMajorVersion);
        Assert.Contains("版本 1.21.4 需要 Java 21", viewModel.JavaRuntimeRequirementText, StringComparison.Ordinal);
        Assert.Single(viewModel.DetectedJavaRuntimes);
        Assert.Same(installed, viewModel.SelectedJavaRuntime);
        Assert.Equal(100, viewModel.JavaInstallProgressPercent);
        Assert.Equal(string.Empty, viewModel.JavaInstallProgressText);
        Assert.Contains("已就绪", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("/managed/runtime/java-21/bin/java", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Contains("Java 21 运行时已就绪", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("启动器管理", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsInstallingJava);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task DownloadJavaRuntime_WhenDetectorOmitsInstalledRuntime_AppendsItAndMatches()
    {
        var installed = new JavaRuntimeInfo(
            "/managed/runtime/java-21/bin/java",
            JavaVersion.Parse("21.0.13"),
            JavaRuntimeSource.Managed);
        var installer = new FakeJavaRuntimeInstaller((_, _, _, _) => Task.FromResult(installed));
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(21, viewModel.RequiredJavaMajorVersion);
        Assert.Single(viewModel.DetectedJavaRuntimes);
        Assert.Same(installed, viewModel.SelectedJavaRuntime);
        Assert.Contains("Java 21.0.13 运行时已就绪", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task DownloadJavaRuntime_ReusesRequirementResolvedByMatch()
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = static (version, _) => Task.FromResult(
                FakeVersionMetadataSource.CreateMetadata(version.Id, new JavaVersionInfo("java-runtime", 17))),
        };
        var installer = new FakeJavaRuntimeInstaller();
        var detector = new FakeJavaRuntimeDetector();
        var (viewModel, _, _, _) = CreateViewModel(
            metadataSource: metadataSource,
            javaRuntimeDetector: detector,
            javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);
        await viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);

        Assert.Equal(1, metadataSource.TotalFetchCount);
        Assert.Equal(1, installer.CallCount);
        Assert.Equal(17, installer.LastMajorVersion);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData("unavailable", "未找到适用于当前平台（windows/x64）的 Java 21 运行时发行版。")]
    [InlineData("checksum", "Java 运行时完整性校验失败")]
    [InlineData("archive", "Java 运行时归档无效")]
    [InlineData("http", "无法连接下载服务器")]
    [InlineData("timeout", "下载 Java 运行时超时")]
    [InlineData("format", "Java 运行时数据格式错误")]
    [InlineData("platform", "当前操作系统 'freebsd' 不支持自动下载 Java 运行时。")]
    [InlineData("io", "安装 Java 运行时失败：disk full")]
    public async Task DownloadJavaRuntime_InstallerFailure_SetsMappedErrorMessage(string kind, string expected)
    {
        var installer = new FakeJavaRuntimeInstaller((_, _, _, _) => Task.FromException<JavaRuntimeInfo>(kind switch
        {
            "unavailable" => new JavaRuntimeUnavailableException(21, "windows", "x64"),
            "checksum" => new JavaRuntimeChecksumException("jdk-21.0.13+9", new string('a', 64), new string('b', 64)),
            "archive" => new InvalidDataException("Java 运行时归档中未找到 Java 可执行文件。"),
            "http" => new HttpRequestException("connection refused"),
            "timeout" => new TaskCanceledException("timeout"),
            "format" => new FormatException("字段 version.major 缺失或为空。"),
            "platform" => new NotSupportedException("当前操作系统 'freebsd' 不支持自动下载 Java 运行时。"),
            _ => new IOException("disk full"),
        }));
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        await viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsInstallingJava);
        Assert.Equal(0, viewModel.JavaInstallProgressPercent);
        Assert.Equal(string.Empty, viewModel.JavaInstallProgressText);
        Assert.Empty(viewModel.DetectedJavaRuntimes);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.Contains(expected, viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadJavaRuntime_Cancel_UpdatesStatusWithoutError()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installer = new FakeJavaRuntimeInstaller(async (_, _, _, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new JavaRuntimeInfo("/unused/java", JavaVersion.Parse("21"), JavaRuntimeSource.Managed);
        });
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        var installTask = viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.IsInstallingJava);
        Assert.False(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.False(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));

        viewModel.DownloadJavaRuntimeCancelCommand.Execute(null);
        await installTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsInstallingJava);
        Assert.Equal(0, viewModel.JavaInstallProgressPercent);
        Assert.Equal(string.Empty, viewModel.JavaInstallProgressText);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Contains("已取消 Java 21 运行时下载", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.True(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));
    }

    [Fact]
    public async Task DownloadJavaRuntime_ProgressReportsStageTexts()
    {
        var gateDownloading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gateVerifying = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gateExtracting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gateProbing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installed = new JavaRuntimeInfo(
            "/managed/runtime/java-21/bin/java",
            JavaVersion.Parse("21.0.13"),
            JavaRuntimeSource.Managed);
        var installer = new FakeJavaRuntimeInstaller(async (_, _, progress, cancellationToken) =>
        {
            progress!.Report(new JavaRuntimeInstallProgress(40, JavaRuntimeInstallStage.Downloading));
            await gateDownloading.Task.WaitAsync(cancellationToken);
            progress.Report(new JavaRuntimeInstallProgress(85, JavaRuntimeInstallStage.Verifying));
            await gateVerifying.Task.WaitAsync(cancellationToken);
            progress.Report(new JavaRuntimeInstallProgress(90, JavaRuntimeInstallStage.Extracting));
            await gateExtracting.Task.WaitAsync(cancellationToken);
            progress.Report(new JavaRuntimeInstallProgress(95, JavaRuntimeInstallStage.Probing));
            await gateProbing.Task.WaitAsync(cancellationToken);
            return installed;
        });
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeInstaller: installer);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        var installTask = viewModel.DownloadJavaRuntimeCommand.ExecuteAsync(null);

        await WaitUntilAsync(() => viewModel.JavaInstallProgressText.Contains("正在下载 Java 运行时（40%）", StringComparison.Ordinal));
        Assert.Equal(40, viewModel.JavaInstallProgressPercent);
        gateDownloading.TrySetResult();

        await WaitUntilAsync(() => viewModel.JavaInstallProgressText.Contains("正在校验 Java 运行时归档", StringComparison.Ordinal));
        Assert.Equal(85, viewModel.JavaInstallProgressPercent);
        gateVerifying.TrySetResult();

        await WaitUntilAsync(() => viewModel.JavaInstallProgressText.Contains("正在解压 Java 运行时", StringComparison.Ordinal));
        Assert.Equal(90, viewModel.JavaInstallProgressPercent);
        gateExtracting.TrySetResult();

        await WaitUntilAsync(() => viewModel.JavaInstallProgressText.Contains("正在验证 Java 运行时", StringComparison.Ordinal));
        Assert.Equal(95, viewModel.JavaInstallProgressPercent);
        gateProbing.TrySetResult();

        await installTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(100, viewModel.JavaInstallProgressPercent);
        Assert.Equal(string.Empty, viewModel.JavaInstallProgressText);
        Assert.Null(viewModel.ErrorMessage);
        Assert.NotNull(viewModel.SelectedJavaRuntime);
    }

    [Fact]
    public async Task LaunchGameCommand_RequiresVersionAndAccount_AllowsLaunchWithoutMatchedJava()
    {
        var detector = new FakeJavaRuntimeDetector
        {
            Handler = static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>(
                [new JavaRuntimeInfo("/java/bin/java", JavaVersion.Parse("21.0.1"), JavaRuntimeSource.Managed)]),
        };
        var (viewModel, _, _, _) = CreateViewModel(javaRuntimeDetector: detector);

        Assert.False(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.Equal("请先选择版本。", viewModel.LaunchHintText);

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.False(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.Equal("请先登录账户。", viewModel.LaunchHintText);

        viewModel.OfflineUsername = "Steve";
        await viewModel.SignInOfflineCommand.ExecuteAsync(null);

        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.Contains("将自动校验并补全版本 1.21.4 的文件", viewModel.LaunchHintText, StringComparison.Ordinal);
        Assert.Contains("自动准备 Java 运行时", viewModel.LaunchHintText, StringComparison.Ordinal);

        await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);

        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.Contains("可启动版本 1.21.4", viewModel.LaunchHintText, StringComparison.Ordinal);
        Assert.Contains("Java 21.0.1", viewModel.LaunchHintText, StringComparison.Ordinal);
        Assert.Contains("启动时会自动校验并补全版本文件", viewModel.LaunchHintText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchGame_WithoutMatchedJava_AutoDownloadsJavaAndLaunches()
    {
        var detector = new FakeJavaRuntimeDetector();
        var javaInstaller = new FakeJavaRuntimeInstaller();
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            javaRuntimeDetector: detector,
            javaRuntimeInstaller: javaInstaller,
            matchJava: false);

        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(1, javaInstaller.CallCount);
        Assert.Equal(21, javaInstaller.LastMajorVersion);
        Assert.Equal(viewModel.GameDirectory, javaInstaller.LastGameDirectory);
        Assert.NotNull(viewModel.SelectedJavaRuntime);
        Assert.Equal(
            "/managed/runtime/java-21/bin/java",
            viewModel.SelectedJavaRuntime!.ExecutablePath);
        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.NotNull(fakeLauncher.LastPlan);
        Assert.Equal(
            "/managed/runtime/java-21/bin/java",
            fakeLauncher.LastPlan!.JavaExecutablePath);
        Assert.Null(viewModel.ErrorMessage);
        Assert.False(viewModel.IsGameRunning);
        Assert.False(viewModel.IsPreparingGame);
        Assert.False(viewModel.IsInstallProgressVisible);
        Assert.Equal("游戏 1.21.4 已退出（退出码 0）。", viewModel.StatusMessage);
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("未找到 Java 21 运行时，正在自动下载", StringComparison.Ordinal));
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("Java 21.0.13 运行时已就绪", StringComparison.Ordinal));
        Assert.Contains("Java 21", viewModel.MatchedJavaRuntimeText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchGame_AutoPrepare_VerifiesVersionFilesBeforeLaunching()
    {
        var order = new List<string>();
        var installer = new FakeInstaller((version, gameDirectory, progress, _) =>
        {
            order.Add("install");
            Assert.Equal("1.21.4", version.Id);
            progress?.Report(new VersionInstallProgress(
                1,
                2,
                "versions/1.21.4/1.21.4.jar",
                5,
                10));
            return Task.FromResult(new VersionInstallResult(version.Id, 1, 2, 5));
        });
        var launcher = new FakeGameLauncher((_, _, _) =>
        {
            order.Add("launch");
            return Task.FromResult(new GameLaunchResult(0));
        });
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            versionInstaller: installer);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(["install", "launch"], order);
        Assert.Equal(viewModel.GameDirectory, installer.LastGameDirectory);
        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.False(viewModel.IsPreparingGame);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Empty(viewModel.DownloadProgressText);
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("正在校验并补全版本 1.21.4 文件", StringComparison.Ordinal));
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("版本文件校验完成：补全 1 个文件，复用 2 个文件", StringComparison.Ordinal));
        Assert.Equal("游戏 1.21.4 已退出（退出码 0）。", viewModel.StatusMessage);
    }

    [Fact]
    public async Task LaunchGame_AutoPrepare_CancelDuringVersionInstall_ReportsCancelWithoutLaunch()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installer = new FakeInstaller(async (_, _, _, cancellationToken) =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new VersionInstallResult("unused", 0, 0, 0);
        });
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            versionInstaller: installer);

        var launchTask = viewModel.LaunchGameCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(viewModel.IsGameRunning);
        Assert.True(viewModel.IsPreparingGame);
        Assert.True(viewModel.IsInstallProgressVisible);
        Assert.Contains(
            "正在校验并补全版本文件与 Java 运行时",
            viewModel.LaunchHintText,
            StringComparison.Ordinal);
        Assert.False(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.False(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));

        viewModel.LaunchGameCancelCommand.Execute(null);
        await launchTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsGameRunning);
        Assert.False(viewModel.IsPreparingGame);
        Assert.False(viewModel.IsInstallProgressVisible);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Contains("已取消版本 1.21.4 的启动准备", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(0, fakeLauncher.CallCount);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Empty(viewModel.DownloadProgressText);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("hash", "启动前校验文件失败")]
    [InlineData("http", "无法连接服务器")]
    [InlineData("io", "准备游戏文件失败：disk full")]
    public async Task LaunchGame_AutoPrepare_VersionFailure_MapsErrorAndAbortsLaunch(string kind, string expected)
    {
        var installer = new FakeInstaller((_, _, _, _) =>
            Task.FromException<VersionInstallResult>(kind switch
            {
                "hash" => new HashMismatchException("versions/1.21.4/1.21.4.jar", "expected", "actual"),
                "http" => new HttpRequestException("connection refused"),
                _ => new IOException("disk full"),
            }));
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            versionInstaller: installer);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(0, fakeLauncher.CallCount);
        Assert.False(viewModel.IsGameRunning);
        Assert.False(viewModel.IsPreparingGame);
        Assert.False(viewModel.IsInstallProgressVisible);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Empty(viewModel.DownloadProgressText);
        Assert.Contains(expected, viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("游戏未启动", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task LaunchGame_AutoPrepare_JavaDownloadProgress_ShowsInSharedProgressArea()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var javaInstaller = new FakeJavaRuntimeInstaller(async (major, _, progress, cancellationToken) =>
        {
            progress?.Report(new JavaRuntimeInstallProgress(40, JavaRuntimeInstallStage.Downloading));
            entered.TrySetResult();
            await release.Task.WaitAsync(cancellationToken);
            return new JavaRuntimeInfo(
                $"/managed/runtime/java-{major}/bin/java",
                JavaVersion.Parse($"{major}.0.13"),
                JavaRuntimeSource.Managed);
        });
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            javaRuntimeDetector: new FakeJavaRuntimeDetector(),
            javaRuntimeInstaller: javaInstaller,
            matchJava: false);

        var launchTask = viewModel.LaunchGameCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() =>
            viewModel.DownloadProgressText.Contains("正在自动下载 Java 运行时（40%）", StringComparison.Ordinal));

        Assert.True(viewModel.IsPreparingGame);
        Assert.True(viewModel.IsInstallProgressVisible);
        Assert.Equal(40, viewModel.ProgressPercent);
        Assert.Contains(
            "正在校验并补全版本文件与 Java 运行时",
            viewModel.LaunchHintText,
            StringComparison.Ordinal);
        Assert.Equal(0, fakeLauncher.CallCount);

        release.TrySetResult();
        await launchTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.False(viewModel.IsPreparingGame);
        Assert.Equal(0, viewModel.ProgressPercent);
        Assert.Empty(viewModel.DownloadProgressText);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LaunchGame_AutoPrepare_JavaDownloadFailure_MapsErrorAndAbortsLaunch()
    {
        var javaInstaller = new FakeJavaRuntimeInstaller((major, _, _, _) =>
            Task.FromException<JavaRuntimeInfo>(
                new JavaRuntimeUnavailableException(major, "Windows", "x64")));
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(
            launcher,
            javaRuntimeDetector: new FakeJavaRuntimeDetector(),
            javaRuntimeInstaller: javaInstaller,
            matchJava: false);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(1, javaInstaller.CallCount);
        Assert.Equal(0, fakeLauncher.CallCount);
        Assert.False(viewModel.IsGameRunning);
        Assert.False(viewModel.IsPreparingGame);
        Assert.False(viewModel.IsInstallProgressVisible);
        Assert.Contains("未找到适用于当前平台", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("Java 运行时不可用", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.SelectedJavaRuntime);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task LaunchGame_Success_BuildsPlanWithCachedMetadataLogsAndExitZero()
    {
        var launcher = new FakeGameLauncher((_, progress, _) =>
        {
            progress?.Report("game-log-1");
            progress?.Report("game-log-2");
            return Task.FromResult(new GameLaunchResult(0));
        });
        var (viewModel, metadataSource, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(launcher);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        await WaitUntilAsync(() =>
            viewModel.GameLogLines.Contains("game-log-1") && viewModel.GameLogLines.Contains("game-log-2"));
        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.Equal(1, metadataSource.TotalFetchCount);
        Assert.NotNull(fakeLauncher.LastPlan);
        var plan = fakeLauncher.LastPlan!;
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(viewModel.GameDirectory));
        Assert.Equal("/java/bin/java", plan.JavaExecutablePath);
        Assert.Equal(root, plan.WorkingDirectory);
        Assert.Equal(Path.Combine(root, "versions", "1.21.4", "natives"), plan.NativesDirectory);
        Assert.Equal("Steve", ArgumentValue(plan.Arguments, "--username"));
        Assert.Equal("5627dd98e6be3c21b8a8e92344183641", ArgumentValue(plan.Arguments, "--uuid"));
        Assert.Equal("0", ArgumentValue(plan.Arguments, "--accessToken"));
        Assert.Equal("legacy", ArgumentValue(plan.Arguments, "--userType"));
        Assert.Equal("1.21.4", ArgumentValue(plan.Arguments, "--version"));
        Assert.Contains(plan.Arguments, argument => argument.Contains("net.minecraft.client.main.Main", StringComparison.Ordinal));
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("正在启动版本 1.21.4", StringComparison.Ordinal));
        Assert.Contains("game-log-1", viewModel.GameLogText, StringComparison.Ordinal);
        Assert.Contains("game-log-2", viewModel.GameLogText, StringComparison.Ordinal);
        Assert.Equal("游戏 1.21.4 已退出（退出码 0）。", viewModel.StatusMessage);
        Assert.Null(viewModel.ErrorMessage);
        Assert.False(viewModel.IsGameRunning);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task LaunchGame_NonZeroExit_SetsErrorMessageAndStatus()
    {
        var launcher = new FakeGameLauncher((_, _, _) => Task.FromResult(new GameLaunchResult(7)));
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(launcher);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.False(viewModel.IsGameRunning);
        Assert.Equal("游戏进程异常退出（退出码 7）。", viewModel.ErrorMessage);
        Assert.Contains("退出码 7", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task LaunchGame_Cancel_StopsRunningGameWithoutError()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeGameLauncher(async (_, _, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new GameLaunchResult(0);
        });
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(launcher);

        var launchTask = viewModel.LaunchGameCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.True(viewModel.IsGameRunning);
        Assert.False(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.False(viewModel.LoadVersionsCommand.CanExecute(null));
        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));
        Assert.False(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.False(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));
        Assert.False(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.False(viewModel.ResetGameDirectoryCommand.CanExecute(null));
        Assert.False(viewModel.IsGameDirectoryEditingEnabled);
        Assert.False(viewModel.IsVersionSelectionEnabled);
        Assert.Contains("正在运行中", viewModel.LaunchHintText, StringComparison.Ordinal);
        Assert.Contains(viewModel.GameLogLines, line =>
            line.Contains("正在启动版本 1.21.4", StringComparison.Ordinal));

        viewModel.LaunchGameCancelCommand.Execute(null);
        await launchTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsGameRunning);
        Assert.Null(viewModel.ErrorMessage);
        Assert.Contains("已停止版本 1.21.4 的运行", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
        Assert.True(viewModel.LoadVersionsCommand.CanExecute(null));
        Assert.True(viewModel.InstallVersionCommand.CanExecute(null));
        Assert.True(viewModel.MatchJavaRuntimeCommand.CanExecute(null));
        Assert.True(viewModel.DownloadJavaRuntimeCommand.CanExecute(null));
        Assert.True(viewModel.SaveGameDirectoryCommand.CanExecute(null));
        Assert.True(viewModel.ResetGameDirectoryCommand.CanExecute(null));
        Assert.True(viewModel.IsGameDirectoryEditingEnabled);
        Assert.True(viewModel.IsVersionSelectionEnabled);
    }

    [Fact]
    public async Task LaunchGame_MicrosoftSessionExpired_RefreshesAndSavesSession()
    {
        var expired = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "old-access-token",
            DateTimeOffset.UtcNow.AddMinutes(-10));
        var store = new FakeAccountStore { Session = expired };
        var flow = new MicrosoftAuthFlow(new FakeMicrosoftTransport(), new MicrosoftAuthOptions("client-id"));
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, fakeStore) = await CreateLaunchReadyViewModelAsync(
            launcher,
            accountStore: store,
            microsoftAuthFlow: flow);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(1, fakeStore.SaveCount);
        Assert.Equal("mc-access", fakeStore.Session?.MinecraftAccessToken);
        Assert.Equal("mc-access", viewModel.CurrentAccount?.MinecraftAccessToken);
        Assert.NotNull(fakeLauncher.LastPlan);
        Assert.Equal("mc-access", ArgumentValue(fakeLauncher.LastPlan!.Arguments, "--accessToken"));
        Assert.Equal("msa", ArgumentValue(fakeLauncher.LastPlan!.Arguments, "--userType"));
        Assert.Equal("069a79f444e94726a5befca90e38aaf5", ArgumentValue(fakeLauncher.LastPlan!.Arguments, "--uuid"));
        Assert.Null(viewModel.ErrorMessage);
        Assert.Contains("退出码 0", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchGame_MicrosoftSessionWithValidToken_DoesNotRefresh()
    {
        var valid = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "fresh-token",
            DateTimeOffset.UtcNow.AddHours(12));
        var store = new FakeAccountStore { Session = valid };
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, fakeStore) = await CreateLaunchReadyViewModelAsync(
            launcher,
            accountStore: store,
            microsoftAuthFlow: null);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(0, fakeStore.SaveCount);
        Assert.NotNull(fakeLauncher.LastPlan);
        Assert.Equal("fresh-token", ArgumentValue(fakeLauncher.LastPlan!.Arguments, "--accessToken"));
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task LaunchGame_ExpiredMicrosoftSessionWithoutAuthFlow_ReportsError()
    {
        var expired = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "old-access-token",
            DateTimeOffset.UtcNow.AddMinutes(-10));
        var store = new FakeAccountStore { Session = expired };
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, fakeStore) = await CreateLaunchReadyViewModelAsync(
            launcher,
            accountStore: store,
            microsoftAuthFlow: null);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(0, fakeLauncher.CallCount);
        Assert.Equal(0, fakeStore.SaveCount);
        Assert.False(viewModel.IsGameRunning);
        Assert.Contains("启动游戏失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("未配置客户端 ID", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("游戏未启动", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchGame_MicrosoftRefreshSaveFailure_AbortsLaunch()
    {
        var expired = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "old-access-token",
            DateTimeOffset.UtcNow.AddMinutes(-10));
        var store = new FakeAccountStore
        {
            Session = expired,
            SaveException = new IOException("disk full"),
        };
        var flow = new MicrosoftAuthFlow(new FakeMicrosoftTransport(), new MicrosoftAuthOptions("client-id"));
        var launcher = new FakeGameLauncher();
        var (viewModel, _, fakeLauncher, fakeStore) = await CreateLaunchReadyViewModelAsync(
            launcher,
            accountStore: store,
            microsoftAuthFlow: flow);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.Equal(0, fakeLauncher.CallCount);
        Assert.Equal(0, fakeStore.SaveCount);
        Assert.False(viewModel.IsGameRunning);
        Assert.Contains("保存会话失败", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("disk full", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("游戏未启动", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http", "无法连接服务器")]
    [InlineData("timeout", "启动游戏准备超时")]
    [InlineData("format", "启动参数或版本数据格式错误")]
    [InlineData("io", "准备游戏文件失败：access denied")]
    public async Task LaunchGame_MetadataFailure_SetsMappedErrorMessage(string kind, string expected)
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = (_, _) => Task.FromException<VersionMetadata>(kind switch
            {
                "http" => new HttpRequestException("connection refused"),
                "timeout" => new TaskCanceledException("timeout"),
                "format" => new FormatException("缺少启动参数"),
                _ => new IOException("access denied"),
            }),
        };
        var store = new FakeAccountStore
        {
            Session = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")),
        };
        var launcher = new FakeGameLauncher();
        var (viewModel, _, _, _) = CreateViewModel(
            accountStore: store,
            metadataSource: metadataSource,
            gameLauncher: launcher);
        await viewModel.LoadAccountCommand.ExecuteAsync(null);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        viewModel.SelectedJavaRuntime =
            new JavaRuntimeInfo("/java/bin/java", JavaVersion.Parse("21"), JavaRuntimeSource.Managed);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGameRunning);
        Assert.Equal(0, launcher.CallCount);
        Assert.Contains(expected, viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("游戏未启动", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("file", "缺少游戏文件")]
    [InlineData("invalid", "启动游戏失败：无法启动游戏进程：boom")]
    [InlineData("http", "启动游戏失败：无法连接服务器")]
    [InlineData("io", "准备游戏文件失败：access denied")]
    [InlineData("format", "启动参数或版本数据格式错误：未知占位符")]
    public async Task LaunchGame_LauncherFailure_SetsMappedErrorMessage(string kind, string expected)
    {
        var launcher = new FakeGameLauncher((_, _, _) => Task.FromException<GameLaunchResult>(kind switch
        {
            "file" => new FileNotFoundException("缺少游戏文件：/tmp/missing.jar。请先点击“下载并校验版本”。"),
            "invalid" => new InvalidOperationException("无法启动游戏进程：boom"),
            "http" => new HttpRequestException("connection refused"),
            "io" => new IOException("access denied"),
            _ => new FormatException("未知占位符"),
        }));
        var (viewModel, _, fakeLauncher, _) = await CreateLaunchReadyViewModelAsync(launcher);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsGameRunning);
        Assert.Equal(1, fakeLauncher.CallCount);
        Assert.Contains(expected, viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("游戏未启动", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.True(viewModel.LaunchGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task LaunchGame_LogsExceedingMaximum_AreTrimmed()
    {
        var launcher = new FakeGameLauncher((_, progress, _) =>
        {
            for (var i = 0; i < 600; i++)
            {
                progress?.Report($"line-{i}");
            }

            return Task.FromResult(new GameLaunchResult(0));
        });
        var (viewModel, _, _, _) = await CreateLaunchReadyViewModelAsync(launcher);

        await viewModel.LaunchGameCommand.ExecuteAsync(null);
        await WaitUntilAsync(() =>
            viewModel.GameLogLines.Count == MainViewModel.MaxGameLogLines
            && viewModel.GameLogLines.Contains("line-599"));

        Assert.Equal(MainViewModel.MaxGameLogLines, viewModel.GameLogLines.Count);
        Assert.Equal(MainViewModel.MaxGameLogLines, viewModel.GameLogText.Split(Environment.NewLine).Length);
        Assert.Contains("line-599", viewModel.GameLogText, StringComparison.Ordinal);
    }

    private static async Task<(MainViewModel ViewModel, FakeVersionMetadataSource MetadataSource, FakeGameLauncher GameLauncher, FakeAccountStore AccountStore)> CreateLaunchReadyViewModelAsync(
        FakeGameLauncher? gameLauncher = null,
        FakeAccountStore? accountStore = null,
        MicrosoftAuthFlow? microsoftAuthFlow = null,
        FakeConfigStore? configStore = null,
        FakeInstaller? versionInstaller = null,
        FakeJavaRuntimeDetector? javaRuntimeDetector = null,
        FakeJavaRuntimeInstaller? javaRuntimeInstaller = null,
        bool matchJava = true)
    {
        var metadataSource = new FakeVersionMetadataSource
        {
            Handler = static (version, _) => Task.FromResult(FakeVersionMetadataSource.CreateMetadata(
                version.Id,
                new JavaVersionInfo("java-runtime", 21),
                CreateLaunchArguments())),
        };
        var detector = javaRuntimeDetector ?? new FakeJavaRuntimeDetector
        {
            Handler = static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>(
                [new JavaRuntimeInfo("/java/bin/java", JavaVersion.Parse("21.0.5"), JavaRuntimeSource.Managed)]),
        };
        var launcher = gameLauncher ?? new FakeGameLauncher();
        var store = accountStore ?? new FakeAccountStore
        {
            Session = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve")),
        };
        var (viewModel, _, _, _) = CreateViewModel(
            installer: versionInstaller,
            accountStore: store,
            microsoftAuthFlow: microsoftAuthFlow,
            metadataSource: metadataSource,
            javaRuntimeDetector: detector,
            javaRuntimeInstaller: javaRuntimeInstaller,
            gameLauncher: launcher,
            configStore: configStore);
        if (configStore is not null)
        {
            await viewModel.LoadConfigCommand.ExecuteAsync(null);
        }

        await viewModel.LoadAccountCommand.ExecuteAsync(null);
        await viewModel.LoadVersionsCommand.ExecuteAsync(null);
        if (matchJava)
        {
            await viewModel.MatchJavaRuntimeCommand.ExecuteAsync(null);
        }

        viewModel.GameDirectory = CreateAbsolutePath("ufook-vm-launch-game");
        return (viewModel, metadataSource, launcher, store);
    }

    private static VersionArguments CreateLaunchArguments() => new(
        [new VersionArgument([], ["-cp", "${classpath}"])],
        [
            new VersionArgument([], ["--username", "${auth_player_name}"]),
            new VersionArgument([], ["--uuid", "${auth_uuid}"]),
            new VersionArgument([], ["--accessToken", "${auth_access_token}"]),
            new VersionArgument([], ["--userType", "${user_type}"]),
            new VersionArgument([], ["--version", "${version_name}"]),
        ]);

    private static string? ArgumentValue(IReadOnlyList<string> arguments, string name)
    {
        for (var i = 0; i < arguments.Count - 1; i++)
        {
            if (string.Equals(arguments[i], name, StringComparison.Ordinal))
            {
                return arguments[i + 1];
            }
        }

        return null;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "等待视图模型状态更新超时。");
            await Task.Delay(10);
        }
    }

    private static (MainViewModel ViewModel, FakeInstaller Installer, FakeAccountStore AccountStore, FakeConfigStore ConfigStore) CreateViewModel(
        FakeInstaller? installer = null,
        FakeAccountStore? accountStore = null,
        FakeConfigStore? configStore = null,
        MicrosoftAuthFlow? microsoftAuthFlow = null,
        FakeVersionMetadataSource? metadataSource = null,
        FakeJavaRuntimeDetector? javaRuntimeDetector = null,
        FakeJavaRuntimeInstaller? javaRuntimeInstaller = null,
        FakeGameLauncher? gameLauncher = null,
        PlatformInfo? platform = null,
        FakeInstalledVersionScanner? installedVersionScanner = null)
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
            metadataSource ?? new FakeVersionMetadataSource(),
            fakeInstaller,
            javaRuntimeDetector ?? new FakeJavaRuntimeDetector(),
            javaRuntimeInstaller ?? new FakeJavaRuntimeInstaller(),
            gameLauncher ?? new FakeGameLauncher(),
            fakeAccountStore,
            fakeConfigStore,
            microsoftAuthFlow,
            platform,
            installedVersionScanner);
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

    private sealed class FakeInstalledVersionScanner : IInstalledVersionScanner
    {
        public Func<string, IReadOnlySet<string>> Handler { get; set; } =
            static _ => new HashSet<string>(StringComparer.Ordinal);

        public List<string> GameDirectories { get; } = [];

        public IReadOnlySet<string> FindInstalledVersionIds(string gameDirectory)
        {
            GameDirectories.Add(gameDirectory);
            return Handler(gameDirectory);
        }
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

    private sealed class FakeVersionMetadataSource : IVersionMetadataSource
    {
        public Dictionary<string, int> FetchCounts { get; } = new(StringComparer.Ordinal);

        public int TotalFetchCount { get; private set; }

        public Func<VersionEntry, CancellationToken, Task<VersionMetadata>> Handler { get; set; } =
            static (version, _) => Task.FromResult(
                CreateMetadata(version.Id, new JavaVersionInfo("java-runtime", 21)));

        public Task<VersionMetadata> FetchAsync(VersionEntry version, CancellationToken cancellationToken = default)
        {
            TotalFetchCount++;
            FetchCounts[version.Id] = FetchCounts.GetValueOrDefault(version.Id) + 1;
            return Handler(version, cancellationToken);
        }

        public static VersionMetadata CreateMetadata(
            string id,
            JavaVersionInfo? javaVersion,
            VersionArguments? arguments = null,
            string? minecraftArguments = null,
            VersionLogging? logging = null) => new(
            id,
            "release",
            "net.minecraft.client.main.Main",
            "1.21",
            new AssetIndexInfo(
                "1.21",
                new Uri("https://example.test/assets/index.json"),
                new string('a', 40),
                1,
                null),
            new DownloadInfo(
                new Uri($"https://example.test/versions/{id}.json"),
                new string('b', 40),
                1,
                null),
            javaVersion,
            [],
            arguments,
            minecraftArguments,
            logging);
    }

    private sealed class FakeJavaRuntimeDetector : IJavaRuntimeDetector
    {
        public Func<string?, CancellationToken, Task<IReadOnlyList<JavaRuntimeInfo>>> Handler { get; set; } =
            static (_, _) => Task.FromResult<IReadOnlyList<JavaRuntimeInfo>>([]);

        public int DetectCount { get; private set; }

        public string? LastGameDirectory { get; private set; }

        public Task<IReadOnlyList<JavaRuntimeInfo>> DetectAsync(
            string? gameDirectory = null,
            CancellationToken cancellationToken = default)
        {
            DetectCount++;
            LastGameDirectory = gameDirectory;
            return Handler(gameDirectory, cancellationToken);
        }
    }

    private sealed class FakeJavaRuntimeInstaller : IJavaRuntimeInstaller
    {
        private readonly Func<int, string, IProgress<JavaRuntimeInstallProgress>?, CancellationToken, Task<JavaRuntimeInfo>> _handler;

        public FakeJavaRuntimeInstaller(
            Func<int, string, IProgress<JavaRuntimeInstallProgress>?, CancellationToken, Task<JavaRuntimeInfo>>? handler = null)
        {
            _handler = handler ?? (static (majorVersion, _, _, _) => Task.FromResult(
                new JavaRuntimeInfo(
                    $"/managed/runtime/java-{majorVersion}/bin/java",
                    JavaVersion.Parse($"{majorVersion}.0.13"),
                    JavaRuntimeSource.Managed)));
        }

        public int CallCount { get; private set; }

        public int LastMajorVersion { get; private set; }

        public string? LastGameDirectory { get; private set; }

        public Task<JavaRuntimeInfo> EnsureInstalledAsync(
            int majorVersion,
            string gameDirectory,
            IProgress<JavaRuntimeInstallProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastMajorVersion = majorVersion;
            LastGameDirectory = gameDirectory;
            return _handler(majorVersion, gameDirectory, progress, cancellationToken);
        }
    }

    private sealed class FakeGameLauncher : IGameLauncher
    {
        private readonly Func<GameLaunchPlan, IProgress<string>?, CancellationToken, Task<GameLaunchResult>> _handler;

        public FakeGameLauncher(
            Func<GameLaunchPlan, IProgress<string>?, CancellationToken, Task<GameLaunchResult>>? handler = null)
        {
            _handler = handler ?? (static (_, _, _) => Task.FromResult(new GameLaunchResult(0)));
        }

        public int CallCount { get; private set; }

        public GameLaunchPlan? LastPlan { get; private set; }

        public Task<GameLaunchResult> LaunchAsync(
            GameLaunchPlan plan,
            IProgress<string>? logProgress = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastPlan = plan;
            return _handler(plan, logProgress, cancellationToken);
        }
    }
}
