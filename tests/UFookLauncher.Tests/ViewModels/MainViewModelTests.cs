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
        var (viewModel, _) = CreateViewModel();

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
        var (viewModel, _) = CreateViewModel();

        Assert.False(viewModel.InstallVersionCommand.CanExecute(null));

        await viewModel.LoadVersionsCommand.ExecuteAsync(null);

        Assert.True(viewModel.InstallVersionCommand.CanExecute(null));
    }

    [Fact]
    public async Task InstallVersion_Success_InvokesInstallerAndUpdatesState()
    {
        var installer = new FakeInstaller(static (version, _, _, _) =>
            Task.FromResult(new VersionInstallResult(version.Id, 2, 3, 1234)));
        var (viewModel, _) = CreateViewModel(installer);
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
        var (viewModel, _) = CreateViewModel(installer);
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
        var (viewModel, _) = CreateViewModel(installer);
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
        var (viewModel, _) = CreateViewModel(installer);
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
        var (viewModel, _) = CreateViewModel(installer);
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
        var (viewModel, _) = CreateViewModel(installer);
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

    private static (MainViewModel ViewModel, FakeInstaller Installer) CreateViewModel(
        FakeInstaller? installer = null)
    {
        var manifest = new VersionManifest(
            new VersionManifestLatest("1.21.4", "25w02a"),
            [
                CreateEntry("1.21.4", "release"),
                CreateEntry("25w02a", "snapshot"),
                CreateEntry("1.20.6", "release"),
            ]);
        var fakeInstaller = installer ?? new FakeInstaller();
        var viewModel = new MainViewModel(new FakeManifestSource(manifest), fakeInstaller)
        {
            GameDirectory = "game-dir",
        };
        return (viewModel, fakeInstaller);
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
