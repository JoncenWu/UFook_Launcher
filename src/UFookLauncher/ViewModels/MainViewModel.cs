using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UFookLauncher.Core;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Core.Paths;
using UFookLauncher.Services;

namespace UFookLauncher.ViewModels;

/// <summary>主窗口视图模型：展示环境信息，获取与选择 Minecraft 正式版，并下载校验所选版本文件。</summary>
public partial class MainViewModel : ViewModelBase
{
    private const string ReleaseType = "release";

    private readonly IVersionManifestSource _versionManifestSource;
    private readonly IVersionInstaller _versionInstaller;

    /// <summary>供 XAML 设计时预览使用的无参构造函数；不会发起网络请求。</summary>
    public MainViewModel()
        : this(
            new HttpVersionManifestSource(new HttpClient()),
            new VersionInstallService(new HttpClient()))
    {
    }

    /// <summary>创建主窗口视图模型并注入版本清单数据源与版本安装器。</summary>
    /// <param name="versionManifestSource">版本清单数据源。</param>
    /// <param name="versionInstaller">版本文件安装器。</param>
    public MainViewModel(
        IVersionManifestSource versionManifestSource,
        IVersionInstaller versionInstaller)
    {
        ArgumentNullException.ThrowIfNull(versionManifestSource);
        ArgumentNullException.ThrowIfNull(versionInstaller);
        _versionManifestSource = versionManifestSource;
        _versionInstaller = versionInstaller;
    }

    /// <summary>已加载的正式版版本条目，保持清单原始顺序。</summary>
    public ObservableCollection<VersionEntry> Versions { get; } = [];

    [ObservableProperty]
    public partial string GameDirectory { get; set; } = GameDirectoryResolver.ResolveForCurrentUser();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    public partial VersionEntry? SelectedVersion { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial double ProgressPercent { get; set; }

    [ObservableProperty]
    public partial string DownloadProgressText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } =
        "尚未获取版本清单，点击“获取版本清单”加载 Minecraft 正式版列表。";

    /// <summary>是否存在需要展示的错误提示。</summary>
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string LauncherName => LauncherInfo.Name;

    public string VersionText => $"v{LauncherInfo.Version}";

    [RelayCommand(CanExecute = nameof(CanLoadVersions))]
    private async Task LoadVersionsAsync(CancellationToken cancellationToken)
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            var manifest = await _versionManifestSource.FetchAsync(cancellationToken);
            var releases = manifest.Versions
                .Where(static version => string.Equals(version.Type, ReleaseType, StringComparison.Ordinal))
                .ToList();

            Versions.Clear();
            foreach (var release in releases)
            {
                Versions.Add(release);
            }

            SelectedVersion = releases.FirstOrDefault(version =>
                    string.Equals(version.Id, manifest.Latest.Release, StringComparison.Ordinal))
                ?? releases.FirstOrDefault();

            StatusMessage = SelectedVersion is null
                ? "已获取版本清单，但其中没有可选的正式版。"
                : $"已加载 {Versions.Count} 个正式版，当前选择 {SelectedVersion.Id}。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消版本清单获取。";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "获取版本清单超时，请检查网络后重试。";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "无法连接版本清单服务器，请检查网络后重试。";
        }
        catch (FormatException ex)
        {
            ErrorMessage = $"版本清单数据格式错误：{ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private bool CanLoadVersions() => !IsLoading && !IsDownloading;

    [RelayCommand(CanExecute = nameof(CanInstallVersion), IncludeCancelCommand = true)]
    private async Task InstallVersionAsync(CancellationToken cancellationToken)
    {
        var version = SelectedVersion;
        if (version is null)
        {
            return;
        }

        IsDownloading = true;
        ErrorMessage = null;
        ProgressPercent = 0;
        DownloadProgressText = $"正在准备下载 {version.Id}…";
        StatusMessage = $"正在下载并校验版本 {version.Id}…";

        var progress = new Progress<VersionInstallProgress>(OnInstallProgress);
        try
        {
            var result = await _versionInstaller.InstallAsync(
                version,
                GameDirectory,
                progress,
                cancellationToken);

            ProgressPercent = 100;
            StatusMessage =
                $"版本 {version.Id} 已就绪：新增下载 {result.DownloadedFiles} 个文件，复用 {result.ReusedFiles} 个已校验文件，共 {result.TotalFiles} 个文件。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ProgressPercent = 0;
            StatusMessage = $"已取消版本 {version.Id} 的下载。";
        }
        catch (OperationCanceledException)
        {
            ProgressPercent = 0;
            ErrorMessage = "下载版本文件超时，请检查网络后重试。";
        }
        catch (HttpRequestException)
        {
            ProgressPercent = 0;
            ErrorMessage = "下载版本文件失败：无法连接下载服务器，请检查网络后重试。";
        }
        catch (HashMismatchException ex)
        {
            ProgressPercent = 0;
            ErrorMessage = $"文件完整性校验失败：{ex.Message}";
        }
        catch (FormatException ex)
        {
            ProgressPercent = 0;
            ErrorMessage = $"版本详情数据格式错误：{ex.Message}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ProgressPercent = 0;
            ErrorMessage = $"写入游戏目录失败：{ex.Message}";
        }
        finally
        {
            IsDownloading = false;
            DownloadProgressText = string.Empty;
        }
    }

    private bool CanInstallVersion() => !IsLoading && !IsDownloading && SelectedVersion is not null;

    private void OnInstallProgress(VersionInstallProgress progress)
    {
        if (!IsDownloading)
        {
            return;
        }

        ProgressPercent = progress.TotalBytes > 0
            ? Math.Clamp(progress.CompletedBytes * 100.0 / progress.TotalBytes, 0, 100)
            : progress.TotalItems > 0
                ? Math.Clamp(progress.CompletedItems * 100.0 / progress.TotalItems, 0, 100)
                : 0;

        DownloadProgressText =
            $"正在下载并校验（{progress.CompletedItems}/{progress.TotalItems}）：{progress.RelativePath}";
    }

    partial void OnSelectedVersionChanged(VersionEntry? value)
    {
        if (!IsLoading && value is not null)
        {
            StatusMessage = $"已加载 {Versions.Count} 个正式版，当前选择 {value.Id}。";
        }
    }
}
