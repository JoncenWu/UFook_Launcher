using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UFookLauncher.Core;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Core.Paths;
using UFookLauncher.Services;

namespace UFookLauncher.ViewModels;

/// <summary>主窗口视图模型：展示环境信息，并通过命令获取与选择 Minecraft 正式版版本。</summary>
public partial class MainViewModel : ViewModelBase
{
    private const string ReleaseType = "release";

    private readonly IVersionManifestSource _versionManifestSource;

    /// <summary>供 XAML 设计时预览使用的无参构造函数；不会发起网络请求。</summary>
    public MainViewModel()
        : this(new HttpVersionManifestSource(new HttpClient()))
    {
    }

    /// <summary>创建主窗口视图模型并注入版本清单数据源。</summary>
    /// <param name="versionManifestSource">版本清单数据源。</param>
    public MainViewModel(IVersionManifestSource versionManifestSource)
    {
        ArgumentNullException.ThrowIfNull(versionManifestSource);
        _versionManifestSource = versionManifestSource;
    }

    /// <summary>已加载的正式版版本条目，保持清单原始顺序。</summary>
    public ObservableCollection<VersionEntry> Versions { get; } = [];

    [ObservableProperty]
    public partial string GameDirectory { get; set; } = GameDirectoryResolver.ResolveForCurrentUser();

    [ObservableProperty]
    public partial VersionEntry? SelectedVersion { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    public partial bool IsLoading { get; set; }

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

    private bool CanLoadVersions() => !IsLoading;

    partial void OnSelectedVersionChanged(VersionEntry? value)
    {
        if (!IsLoading && value is not null)
        {
            StatusMessage = $"已加载 {Versions.Count} 个正式版，当前选择 {value.Id}。";
        }
    }
}
