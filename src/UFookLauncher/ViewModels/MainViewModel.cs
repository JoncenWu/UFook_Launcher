using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UFookLauncher.Core;
using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Launch;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Core.Paths;
using UFookLauncher.Services;

namespace UFookLauncher.ViewModels;

/// <summary>
/// 主窗口视图模型：展示环境信息，获取、搜索与筛选 Minecraft 版本清单并标记已安装版本，
/// 下载校验所选版本文件，管理离线 / Microsoft 账户登录，加载与保存启动器配置（游戏目录与启动设置），
/// 按版本要求检测、匹配或下载 Java 运行时，并在一键启动前自动校验补全版本文件、组装启动参数、
/// 运行游戏进程与转发游戏日志。
/// </summary>
public partial class MainViewModel : ViewModelBase
{
    private static readonly TimeSpan TokenRefreshMargin = TimeSpan.FromMinutes(5);

    private readonly IVersionManifestSource _versionManifestSource;
    private readonly IVersionMetadataSource _versionMetadataSource;
    private readonly IVersionInstaller _versionInstaller;
    private readonly IJavaRuntimeDetector _javaRuntimeDetector;
    private readonly IJavaRuntimeInstaller _javaRuntimeInstaller;
    private readonly IGameLauncher _gameLauncher;
    private readonly IAccountStore _accountStore;
    private readonly IConfigStore _configStore;
    private readonly MicrosoftAuthFlow? _microsoftAuthFlow;
    private readonly IInstalledVersionScanner? _installedVersionScanner;
    private readonly PlatformInfo _platform;
    private readonly string _defaultGameDirectory;
    private readonly object _gameLogGate = new();
    private readonly Dictionary<string, VersionMetadata> _versionMetadataCache = new(StringComparer.Ordinal);
    private IReadOnlyList<VersionEntry> _allVersions = [];
    private HashSet<string> _installedVersionIds = new(StringComparer.Ordinal);
    private bool _hasLoadedVersions;
    private bool _isApplyingVersionFilter;
    private GameLaunchSettings _savedLaunchSettings = GameLaunchSettings.Default;

    /// <summary>游戏日志保留的最大行数。</summary>
    public const int MaxGameLogLines = 500;

    /// <summary>供 XAML 设计时预览使用的无参构造函数；不会发起网络请求。</summary>
    public MainViewModel()
        : this(
            new HttpVersionManifestSource(new HttpClient()),
            new HttpVersionMetadataSource(new HttpClient()),
            new VersionInstallService(new HttpClient()),
            new SystemJavaRuntimeDetector(new ProcessJavaRuntimeProbe(), new SystemJavaRuntimeCandidateProvider()),
            new JavaRuntimeInstallService(
                new HttpClient(),
                new HttpAdoptiumJavaRuntimeSource(new HttpClient()),
                new ProcessJavaRuntimeProbe()),
            new GameLaunchService(),
            JsonAccountStore.CreateDefault(),
            JsonConfigStore.CreateDefault(),
            installedVersionScanner: new InstalledVersionScanner())
    {
    }

    /// <summary>创建主窗口视图模型并注入版本、Java 运行时、游戏启动、账户与配置依赖。</summary>
    /// <param name="versionManifestSource">版本清单数据源。</param>
    /// <param name="versionMetadataSource">版本详情数据源（用于解析 Java 版本要求与启动参数）。</param>
    /// <param name="versionInstaller">版本文件安装器。</param>
    /// <param name="javaRuntimeDetector">本机 Java 运行时探测器。</param>
    /// <param name="javaRuntimeInstaller">Java 运行时下载与安装服务。</param>
    /// <param name="gameLauncher">游戏进程启动服务。</param>
    /// <param name="accountStore">账户会话存储。</param>
    /// <param name="configStore">启动器配置存储。</param>
    /// <param name="microsoftAuthFlow">Microsoft 登录流程；未配置客户端 ID 时为 <see langword="null"/>。</param>
    /// <param name="platform">目标平台信息；为 <see langword="null"/> 时使用当前运行环境。</param>
    /// <param name="installedVersionScanner">已安装版本扫描器；为 <see langword="null"/> 时不标记任何版本已安装。</param>
    public MainViewModel(
        IVersionManifestSource versionManifestSource,
        IVersionMetadataSource versionMetadataSource,
        IVersionInstaller versionInstaller,
        IJavaRuntimeDetector javaRuntimeDetector,
        IJavaRuntimeInstaller javaRuntimeInstaller,
        IGameLauncher gameLauncher,
        IAccountStore accountStore,
        IConfigStore configStore,
        MicrosoftAuthFlow? microsoftAuthFlow = null,
        PlatformInfo? platform = null,
        IInstalledVersionScanner? installedVersionScanner = null)
    {
        ArgumentNullException.ThrowIfNull(versionManifestSource);
        ArgumentNullException.ThrowIfNull(versionMetadataSource);
        ArgumentNullException.ThrowIfNull(versionInstaller);
        ArgumentNullException.ThrowIfNull(javaRuntimeDetector);
        ArgumentNullException.ThrowIfNull(javaRuntimeInstaller);
        ArgumentNullException.ThrowIfNull(gameLauncher);
        ArgumentNullException.ThrowIfNull(accountStore);
        ArgumentNullException.ThrowIfNull(configStore);
        _versionManifestSource = versionManifestSource;
        _versionMetadataSource = versionMetadataSource;
        _versionInstaller = versionInstaller;
        _javaRuntimeDetector = javaRuntimeDetector;
        _javaRuntimeInstaller = javaRuntimeInstaller;
        _gameLauncher = gameLauncher;
        _accountStore = accountStore;
        _configStore = configStore;
        _microsoftAuthFlow = microsoftAuthFlow;
        _installedVersionScanner = installedVersionScanner;
        _platform = platform ?? PlatformInfo.Current;
        _defaultGameDirectory = GameDirectoryResolver.ResolveForCurrentUser();
        GameDirectory = _defaultGameDirectory;
        GameDirectoryInput = _defaultGameDirectory;
    }

    /// <summary>当前筛选结果中的版本列表项，保持清单原始顺序。</summary>
    public ObservableCollection<VersionListItem> Versions { get; } = [];

    /// <summary>最近一次检测到的 Java 运行时展示列表。</summary>
    public ObservableCollection<JavaRuntimeItem> DetectedJavaRuntimes { get; } = [];

    /// <summary>当前（或最近一次）游戏进程的日志行，最多保留 <see cref="MaxGameLogLines"/> 行。</summary>
    public ObservableCollection<string> GameLogLines { get; } = [];

    /// <summary>当前生效的游戏目录（版本安装使用该值）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GameDirectorySummary))]
    public partial string GameDirectory { get; set; } = string.Empty;

    /// <summary>游戏目录输入框的编辑缓冲；保存并通过校验后才更新生效目录。</summary>
    [ObservableProperty]
    public partial string GameDirectoryInput { get; set; } = string.Empty;

    /// <summary>最小堆内存输入缓冲（MB）；留空表示不指定 `-Xms`。</summary>
    [ObservableProperty]
    public partial string MinimumMemoryText { get; set; } = string.Empty;

    /// <summary>最大堆内存输入缓冲（MB）；留空表示不指定 `-Xmx`。</summary>
    [ObservableProperty]
    public partial string MaximumMemoryText { get; set; } = string.Empty;

    /// <summary>自定义 JVM 参数输入缓冲（追加在版本 JVM 参数之后）。</summary>
    [ObservableProperty]
    public partial string ExtraJvmArgumentsText { get; set; } = string.Empty;

    /// <summary>自定义游戏参数输入缓冲（追加在版本游戏参数之后）。</summary>
    [ObservableProperty]
    public partial string ExtraGameArgumentsText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    [NotifyCanExecuteChangedFor(nameof(MatchJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    public partial VersionListItem? SelectedVersion { get; set; }

    /// <summary>版本号搜索关键词；去除首尾空白后为空表示不过滤，匹配不区分大小写。</summary>
    [ObservableProperty]
    public partial string VersionSearchText { get; set; } = string.Empty;

    /// <summary>当前版本类型筛选选项；默认为仅正式版。</summary>
    [ObservableProperty]
    public partial VersionTypeOption? SelectedVersionType { get; set; } = VersionTypeOption.Release;

    /// <summary>版本列表为空时显示的提示文本；区分尚未加载与筛选无结果。</summary>
    [ObservableProperty]
    public partial string VersionListEmptyText { get; set; } =
        "尚未加载版本清单，点击“获取版本清单”加载版本列表。";

    [ObservableProperty]
    public partial bool IsVersionListEmpty { get; set; } = true;

    /// <summary>版本类型筛选下拉框可选项。</summary>
    public IReadOnlyList<VersionTypeOption> VersionTypeOptions => VersionTypeOption.Options;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveGameDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetGameDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveLaunchSettingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    [NotifyPropertyChangedFor(nameof(IsGameDirectoryEditingEnabled))]
    [NotifyPropertyChangedFor(nameof(IsLaunchSettingsEditingEnabled))]
    [NotifyPropertyChangedFor(nameof(IsVersionSelectionEnabled))]
    [NotifyPropertyChangedFor(nameof(IsInstallProgressVisible))]
    public partial bool IsDownloading { get; set; }

    /// <summary>是否正在执行启动前准备（校验并补全版本文件、准备 Java 运行时）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    [NotifyPropertyChangedFor(nameof(IsInstallProgressVisible))]
    public partial bool IsPreparingGame { get; set; }

    /// <summary>是否显示下载 / 启动准备进度区域。</summary>
    public bool IsInstallProgressVisible => IsDownloading || IsPreparingGame;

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

    [ObservableProperty]
    public partial string OfflineUsername { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccount))]
    [NotifyPropertyChangedFor(nameof(AccountDisplayName))]
    [NotifyPropertyChangedFor(nameof(AccountIdText))]
    [NotifyPropertyChangedFor(nameof(AccountKindText))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    public partial AccountSession? CurrentAccount { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInOfflineCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignInMicrosoftCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
    public partial bool IsAuthenticating { get; set; }

    [ObservableProperty]
    public partial bool IsMicrosoftSignInPending { get; set; }

    [ObservableProperty]
    public partial string MicrosoftSignInPrompt { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MatchJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    public partial bool IsDetectingJava { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MatchJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    public partial bool IsInstallingJava { get; set; }

    [ObservableProperty]
    public partial int RequiredJavaMajorVersion { get; set; }

    [ObservableProperty]
    public partial string JavaRuntimeRequirementText { get; set; } =
        "选择版本后点击“检测并匹配 Java”解析所需运行时。";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMatchedJavaRuntimeText))]
    public partial string MatchedJavaRuntimeText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    public partial JavaRuntimeInfo? SelectedJavaRuntime { get; set; }

    [ObservableProperty]
    public partial int JavaInstallProgressPercent { get; set; }

    [ObservableProperty]
    public partial string JavaInstallProgressText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveGameDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetGameDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveLaunchSettingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(MatchJavaRuntimeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadJavaRuntimeCommand))]
    [NotifyPropertyChangedFor(nameof(LaunchHintText))]
    [NotifyPropertyChangedFor(nameof(IsGameDirectoryEditingEnabled))]
    [NotifyPropertyChangedFor(nameof(IsLaunchSettingsEditingEnabled))]
    [NotifyPropertyChangedFor(nameof(IsVersionSelectionEnabled))]
    public partial bool IsGameRunning { get; set; }

    [ObservableProperty]
    public partial string GameLogText { get; set; } = string.Empty;

    /// <summary>是否存在需要展示的错误提示。</summary>
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>是否存在 Java 匹配结论文本。</summary>
    public bool HasMatchedJavaRuntimeText => !string.IsNullOrWhiteSpace(MatchedJavaRuntimeText);

    /// <summary>是否允许编辑游戏目录（下载或游戏运行期间禁用）。</summary>
    public bool IsGameDirectoryEditingEnabled => !IsDownloading && !IsGameRunning;

    /// <summary>是否允许编辑启动设置（下载或游戏运行期间禁用）。</summary>
    public bool IsLaunchSettingsEditingEnabled => !IsDownloading && !IsGameRunning;

    /// <summary>是否允许切换版本列表（下载或游戏运行期间禁用）。</summary>
    public bool IsVersionSelectionEnabled => !IsDownloading && !IsGameRunning;

    /// <summary>当前是否可启动游戏及缺失步骤的说明文本。</summary>
    public string LaunchHintText
    {
        get
        {
            if (IsPreparingGame)
            {
                return "正在校验并补全版本文件与 Java 运行时，可点击“停止游戏”取消。";
            }

            if (IsGameRunning)
            {
                return "游戏正在运行中，可点击“停止游戏”终止进程。";
            }

            if (IsDownloading)
            {
                return "正在下载版本文件，请等待完成后再启动。";
            }

            if (IsDetectingJava || IsInstallingJava)
            {
                return "正在处理 Java 运行时，请等待完成后再启动。";
            }

            if (SelectedVersion is null)
            {
                return "请先选择版本。";
            }

            if (!HasAccount)
            {
                return "请先登录账户。";
            }

            if (SelectedJavaRuntime is null)
            {
                return $"点击“启动游戏”将自动校验并补全版本 {SelectedVersion.Id} 的文件，并自动准备 Java 运行时。";
            }

            return $"可启动版本 {SelectedVersion.Id}（Java {SelectedJavaRuntime.Version.DisplayVersion}）；启动时会自动校验并补全版本文件。";
        }
    }

    /// <summary>当前平台默认游戏目录（用于“恢复默认”）。</summary>
    public string DefaultGameDirectory => _defaultGameDirectory;

    /// <summary>当前生效游戏目录的展示文本。</summary>
    public string GameDirectorySummary => $"当前生效：{GameDirectory}";

    /// <summary>当前生效启动设置的展示文本。</summary>
    public string LaunchSettingsSummary => $"当前生效：{BuildLaunchSettingsSummary(_savedLaunchSettings)}。";

    /// <summary>当前是否已登录账户。</summary>
    public bool HasAccount => CurrentAccount is not null;

    /// <summary>当前账户显示名称；未登录时为“未登录”。</summary>
    public string AccountDisplayName => CurrentAccount?.Profile.Name ?? "未登录";

    /// <summary>当前账户的规范化 UUID；未登录时为空字符串。</summary>
    public string AccountIdText => CurrentAccount?.Profile.Id ?? string.Empty;

    /// <summary>当前账户类型的中文名称；未登录时为空字符串。</summary>
    public string AccountKindText => CurrentAccount?.Kind switch
    {
        AccountKind.Offline => "离线账户",
        AccountKind.Microsoft => "Microsoft 账户",
        _ => string.Empty,
    };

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
            _allVersions = manifest.Versions;
            _hasLoadedVersions = true;
            _installedVersionIds = ScanInstalledVersionIds();

            ApplyVersionFilter(preferredId: manifest.Latest.Release);

            StatusMessage = SelectedVersion is not null
                ? BuildLoadedStatusMessage()
                : _allVersions.Count == 0
                    ? "已获取版本清单，但清单为空。"
                    : "已加载版本清单，但没有符合当前搜索或筛选条件的版本。";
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

    private bool CanLoadVersions() => !IsLoading && !IsDownloading && !IsGameRunning;

    [RelayCommand(CanExecute = nameof(CanInstallVersion), IncludeCancelCommand = true)]
    private async Task InstallVersionAsync(CancellationToken cancellationToken)
    {
        var version = SelectedVersion?.Entry;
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

            RefreshInstalledVersions();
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
            ErrorMessage = $"版本数据格式错误：{ex.Message}";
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

    private bool CanInstallVersion() => !IsLoading && !IsDownloading && !IsGameRunning && SelectedVersion is not null;

    private void OnInstallProgress(VersionInstallProgress progress)
    {
        if (!IsDownloading && !IsPreparingGame)
        {
            return;
        }

        ProgressPercent = progress.TotalBytes > 0
            ? Math.Clamp(progress.CompletedBytes * 100.0 / progress.TotalBytes, 0, 100)
            : progress.TotalItems > 0
                ? Math.Clamp(progress.CompletedItems * 100.0 / progress.TotalItems, 0, 100)
                : 0;

        var prefix = IsPreparingGame ? "启动前校验并补全" : "正在下载并校验";
        DownloadProgressText =
            $"{prefix}（{progress.CompletedItems}/{progress.TotalItems}）：{progress.RelativePath}";
    }

    [RelayCommand]
    private async Task LoadConfigAsync(CancellationToken cancellationToken)
    {
        try
        {
            var config = await _configStore.LoadAsync(cancellationToken);
            if (config is null)
            {
                return;
            }

            GameDirectory = config.GameDirectory;
            GameDirectoryInput = config.GameDirectory;
            ApplyLaunchSettings(config.LaunchSettings);
            RefreshInstalledVersions();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 调用方取消加载时保持当前游戏目录。
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"读取启动器配置失败，已使用默认游戏目录：{ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditGameDirectory))]
    private async Task SaveGameDirectoryAsync(CancellationToken cancellationToken)
    {
        if (!GameDirectoryPath.TryNormalize(GameDirectoryInput, out var normalized, out var error))
        {
            ErrorMessage = error;
            StatusMessage = "游戏目录未保存：路径无效。";
            return;
        }

        ErrorMessage = null;
        try
        {
            var config = new LauncherConfig(normalized, _savedLaunchSettings);
            await _configStore.SaveAsync(config, cancellationToken);
            GameDirectory = config.GameDirectory;
            GameDirectoryInput = config.GameDirectory;
            RefreshInstalledVersions();
            StatusMessage = $"游戏目录已设置为 {config.GameDirectory}。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消保存游戏目录。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"保存启动器配置失败：{ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditGameDirectory))]
    private async Task ResetGameDirectoryAsync(CancellationToken cancellationToken)
    {
        ErrorMessage = null;
        try
        {
            var config = new LauncherConfig(_defaultGameDirectory, _savedLaunchSettings);
            await _configStore.SaveAsync(config, cancellationToken);
            GameDirectory = config.GameDirectory;
            GameDirectoryInput = config.GameDirectory;
            RefreshInstalledVersions();
            StatusMessage = $"已恢复默认游戏目录 {config.GameDirectory}。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消恢复默认游戏目录。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"保存启动器配置失败：{ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditLaunchSettings))]
    private async Task SaveLaunchSettingsAsync(CancellationToken cancellationToken)
    {
        if (!GameLaunchSettings.TryParse(
                MinimumMemoryText,
                MaximumMemoryText,
                ExtraJvmArgumentsText,
                ExtraGameArgumentsText,
                out var settings,
                out var error)
            || settings is null)
        {
            ErrorMessage = error ?? "启动设置输入无效。";
            StatusMessage = "启动设置未保存：输入无效。";
            return;
        }

        ErrorMessage = null;
        try
        {
            var config = new LauncherConfig(GameDirectory, settings);
            await _configStore.SaveAsync(config, cancellationToken);
            ApplyLaunchSettings(config.LaunchSettings);
            StatusMessage = $"启动设置已保存：{BuildLaunchSettingsSummary(config.LaunchSettings)}。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消保存启动设置。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"保存启动器配置失败：{ex.Message}";
        }
    }

    private bool CanEditLaunchSettings() => !IsDownloading && !IsGameRunning;

    /// <summary>填入目录选择器返回的本地路径（仅更新输入框，需保存后生效）。</summary>
    /// <param name="path">所选目录的本地路径；为空时忽略。</param>
    public void ApplyPickedGameDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        GameDirectoryInput = path;
        StatusMessage = "已选择游戏目录，点击“保存目录”后生效。";
    }

    /// <summary>记录打开系统目录选择器失败的原因。</summary>
    /// <param name="message">失败原因。</param>
    public void ReportGameDirectoryPickerError(string message)
    {
        ErrorMessage = $"选择游戏目录失败：{message}";
    }

    private bool CanEditGameDirectory() => !IsDownloading && !IsGameRunning;

    [RelayCommand]
    private async Task LoadAccountAsync(CancellationToken cancellationToken)
    {
        try
        {
            var session = await _accountStore.LoadAsync(cancellationToken);
            if (session is null)
            {
                return;
            }

            CurrentAccount = session;
            if (session.Kind == AccountKind.Offline)
            {
                OfflineUsername = session.Profile.Name;
            }

            StatusMessage = $"已恢复账户：{session.Profile.Name}（{AccountKindText}）。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 调用方取消加载时保持未登录状态。
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"读取已保存账户失败：{ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanManageAccount))]
    private async Task SignInOfflineAsync(CancellationToken cancellationToken)
    {
        var username = OfflineUsername.Trim();
        if (!OfflineAccount.IsValidUsername(username))
        {
            ErrorMessage =
                $"离线用户名必须为 {OfflineAccount.MinUsernameLength}-{OfflineAccount.MaxUsernameLength} 位字母、数字或下划线。";
            StatusMessage = "离线登录未完成：用户名不合法。";
            return;
        }

        IsAuthenticating = true;
        ErrorMessage = null;
        try
        {
            var session = AccountSession.CreateOffline(OfflineAccount.CreateProfile(username));
            CurrentAccount = session;
            OfflineUsername = username;
            StatusMessage = $"已以离线账户 {username} 登录。";
            await SaveSessionAsync(session, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消离线登录。";
        }
        finally
        {
            IsAuthenticating = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanManageAccount), IncludeCancelCommand = true)]
    private async Task SignInMicrosoftAsync(CancellationToken cancellationToken)
    {
        if (_microsoftAuthFlow is null)
        {
            ErrorMessage =
                $"未配置 Microsoft 登录客户端 ID：请设置环境变量 {MicrosoftAuthOptions.ClientIdEnvironmentVariable} 后重启启动器。";
            return;
        }

        IsAuthenticating = true;
        IsMicrosoftSignInPending = false;
        MicrosoftSignInPrompt = string.Empty;
        ErrorMessage = null;
        StatusMessage = "正在请求 Microsoft 设备码…";

        try
        {
            var session = await _microsoftAuthFlow.SignInAsync(OnDeviceCodeChallenge, cancellationToken);
            CurrentAccount = session;
            StatusMessage = $"已以 Microsoft 账户 {session.Profile.Name} 登录。";
            await SaveSessionAsync(session, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消 Microsoft 登录。";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Microsoft 登录超时，请检查网络后重试。";
        }
        catch (HttpRequestException ex)
        {
            ErrorMessage = $"Microsoft 登录失败：无法连接认证服务器（{ex.Message}）。";
        }
        catch (MicrosoftAuthException ex)
        {
            ErrorMessage = $"Microsoft 登录失败：{ex.Message}";
        }
        catch (FormatException ex)
        {
            ErrorMessage = $"Microsoft 登录响应格式错误：{ex.Message}";
        }
        finally
        {
            IsMicrosoftSignInPending = false;
            IsAuthenticating = false;
            MicrosoftSignInPrompt = string.Empty;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSignOut))]
    private async Task SignOutAsync(CancellationToken cancellationToken)
    {
        IsAuthenticating = true;
        ErrorMessage = null;
        try
        {
            await _accountStore.ClearAsync(cancellationToken);
            CurrentAccount = null;
            StatusMessage = "已退出当前账户。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消退出账户。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"退出账户失败：{ex.Message}";
        }
        finally
        {
            IsAuthenticating = false;
        }
    }

    private bool CanManageAccount() => !IsAuthenticating;

    private bool CanSignOut() => !IsAuthenticating && CurrentAccount is not null;

    private void OnDeviceCodeChallenge(DeviceCodeChallenge challenge)
    {
        IsMicrosoftSignInPending = true;
        var prompt =
            $"请在浏览器打开 {challenge.VerificationUri} 并输入代码 {challenge.UserCode} 完成 Microsoft 登录。";
        MicrosoftSignInPrompt = string.IsNullOrWhiteSpace(challenge.Message)
            ? prompt
            : $"{prompt} {challenge.Message}";
        StatusMessage = $"等待 Microsoft 登录授权：访问 {challenge.VerificationUri} 并输入代码 {challenge.UserCode}。";
    }

    private async Task SaveSessionAsync(AccountSession session, CancellationToken cancellationToken)
    {
        try
        {
            await _accountStore.SaveAsync(session, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ErrorMessage = "账户已登录，但保存到本地被取消。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"账户已登录，但保存到本地失败：{ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanMatchJavaRuntime))]
    private async Task MatchJavaRuntimeAsync(CancellationToken cancellationToken)
    {
        var version = SelectedVersion?.Entry;
        if (version is null)
        {
            return;
        }

        IsDetectingJava = true;
        ErrorMessage = null;
        try
        {
            var requiredMajor = await ResolveRequiredJavaMajorAsync(version, cancellationToken);
            RequiredJavaMajorVersion = requiredMajor;
            JavaRuntimeRequirementText = $"版本 {version.Id} 需要 Java {requiredMajor}。";
            StatusMessage = $"正在检测 Java 运行时（版本 {version.Id} 需要 Java {requiredMajor}）…";

            var runtimes = await _javaRuntimeDetector.DetectAsync(GameDirectory, cancellationToken);
            ApplyJavaDetectionResult(version, requiredMajor, runtimes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "已取消 Java 运行时检测。";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "检测 Java 运行时超时，请检查网络后重试。";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "检测 Java 运行时失败：无法连接服务器，请检查网络后重试。";
        }
        catch (FormatException ex)
        {
            ErrorMessage = $"检测 Java 运行时失败，版本详情数据格式错误：{ex.Message}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"检测 Java 运行时失败：{ex.Message}";
        }
        finally
        {
            IsDetectingJava = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanDownloadJavaRuntime), IncludeCancelCommand = true)]
    private async Task DownloadJavaRuntimeAsync(CancellationToken cancellationToken)
    {
        var version = SelectedVersion?.Entry;
        if (version is null)
        {
            return;
        }

        var requiredMajor = 0;
        IsInstallingJava = true;
        ErrorMessage = null;
        JavaInstallProgressPercent = 0;
        JavaInstallProgressText = "正在准备下载 Java 运行时…";

        try
        {
            requiredMajor = await ResolveRequiredJavaMajorAsync(version, cancellationToken);
            RequiredJavaMajorVersion = requiredMajor;
            JavaRuntimeRequirementText = $"版本 {version.Id} 需要 Java {requiredMajor}。";
            StatusMessage = $"正在准备 Java {requiredMajor} 运行时…";

            var progress = new Progress<JavaRuntimeInstallProgress>(OnJavaInstallProgress);
            var runtime = await _javaRuntimeInstaller.EnsureInstalledAsync(
                requiredMajor,
                GameDirectory,
                progress,
                cancellationToken);

            JavaInstallProgressPercent = 100;
            var runtimes = await _javaRuntimeDetector.DetectAsync(GameDirectory, cancellationToken);
            if (!runtimes.Any(runtimeItem => string.Equals(
                    runtimeItem.ExecutablePath,
                    runtime.ExecutablePath,
                    StringComparison.OrdinalIgnoreCase)))
            {
                runtimes = [.. runtimes, runtime];
            }

            ApplyJavaDetectionResult(version, requiredMajor, runtimes);
            MatchedJavaRuntimeText =
                $"Java {runtime.Version.DisplayVersion} 运行时已就绪：{runtime.ExecutablePath}";
            StatusMessage =
                $"Java {requiredMajor} 运行时已就绪：{runtime.Version.DisplayVersion}（{JavaRuntimeItem.GetSourceText(runtime.Source)}）。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            JavaInstallProgressPercent = 0;
            StatusMessage = requiredMajor > 0
                ? $"已取消 Java {requiredMajor} 运行时下载。"
                : "已取消 Java 运行时下载。";
        }
        catch (OperationCanceledException)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = "下载 Java 运行时超时，请检查网络后重试。";
        }
        catch (HttpRequestException)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = "下载 Java 运行时失败：无法连接下载服务器，请检查网络后重试。";
        }
        catch (JavaRuntimeUnavailableException ex)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = ex.Message;
        }
        catch (JavaRuntimeChecksumException ex)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = $"Java 运行时完整性校验失败：{ex.Message}";
        }
        catch (InvalidDataException ex)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = $"Java 运行时归档无效：{ex.Message}";
        }
        catch (FormatException ex)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = $"Java 运行时数据格式错误：{ex.Message}";
        }
        catch (NotSupportedException ex)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            JavaInstallProgressPercent = 0;
            ErrorMessage = $"安装 Java 运行时失败：{ex.Message}";
        }
        finally
        {
            IsInstallingJava = false;
            JavaInstallProgressText = string.Empty;
        }
    }

    private bool CanMatchJavaRuntime() =>
        !IsDetectingJava && !IsInstallingJava && !IsGameRunning && SelectedVersion is not null;

    private bool CanDownloadJavaRuntime() =>
        !IsDetectingJava && !IsInstallingJava && !IsGameRunning && SelectedVersion is not null;

    private async Task<int> ResolveRequiredJavaMajorAsync(
        VersionEntry version,
        CancellationToken cancellationToken)
    {
        var metadata = await GetVersionMetadataAsync(version, cancellationToken);
        return JavaRuntimeSelector.GetRequiredMajorVersion(metadata);
    }

    private async Task<VersionMetadata> GetVersionMetadataAsync(
        VersionEntry version,
        CancellationToken cancellationToken)
    {
        if (_versionMetadataCache.TryGetValue(version.Id, out var cached))
        {
            return cached;
        }

        var metadata = await _versionMetadataSource.FetchAsync(version, cancellationToken);
        _versionMetadataCache[version.Id] = metadata;
        return metadata;
    }

    private void ApplyJavaDetectionResult(
        VersionEntry version,
        int requiredMajor,
        IReadOnlyList<JavaRuntimeInfo> runtimes)
    {
        RequiredJavaMajorVersion = requiredMajor;
        JavaRuntimeRequirementText = $"版本 {version.Id} 需要 Java {requiredMajor}。";

        DetectedJavaRuntimes.Clear();
        foreach (var runtime in runtimes)
        {
            DetectedJavaRuntimes.Add(new JavaRuntimeItem(runtime));
        }

        var selected = JavaRuntimeSelector.Select(requiredMajor, runtimes);
        SelectedJavaRuntime = selected;
        if (selected is not null)
        {
            var sourceText = JavaRuntimeItem.GetSourceText(selected.Source);
            MatchedJavaRuntimeText =
                $"已匹配 Java {selected.Version.DisplayVersion}（{sourceText}）：{selected.ExecutablePath}";
            StatusMessage = $"已为版本 {version.Id} 匹配 Java {selected.Version.DisplayVersion}（{sourceText}）。";
        }
        else
        {
            MatchedJavaRuntimeText = $"未找到 Java {requiredMajor} 运行时，可点击“下载 Java 运行时”自动安装。";
            StatusMessage = $"已检测 {runtimes.Count} 个 Java 运行时，但没有符合版本 {version.Id} 要求的 Java {requiredMajor}。";
        }
    }

    private void OnJavaInstallProgress(JavaRuntimeInstallProgress progress)
    {
        if (!IsInstallingJava)
        {
            return;
        }

        JavaInstallProgressPercent = Math.Clamp(progress.Percent, 0, 100);
        JavaInstallProgressText = progress.Stage switch
        {
            JavaRuntimeInstallStage.Checking => "正在检查已有 Java 运行时…",
            JavaRuntimeInstallStage.Resolving => "正在查询可下载的 Java 运行时…",
            JavaRuntimeInstallStage.Downloading => $"正在下载 Java 运行时（{JavaInstallProgressPercent}%）…",
            JavaRuntimeInstallStage.Verifying => "正在校验 Java 运行时归档…",
            JavaRuntimeInstallStage.Extracting => "正在解压 Java 运行时…",
            JavaRuntimeInstallStage.Probing => "正在验证 Java 运行时…",
            JavaRuntimeInstallStage.Completed => "Java 运行时安装完成。",
            _ => "正在处理 Java 运行时…",
        };
    }

    [RelayCommand(CanExecute = nameof(CanLaunchGame), IncludeCancelCommand = true)]
    private async Task LaunchGameAsync(CancellationToken cancellationToken)
    {
        var version = SelectedVersion?.Entry;
        var account = CurrentAccount;
        if (version is null || account is null)
        {
            return;
        }

        IsGameRunning = true;
        IsPreparingGame = true;
        ErrorMessage = null;
        ClearGameLog();
        ProgressPercent = 0;
        DownloadProgressText = $"正在校验并补全版本 {version.Id} 文件…";
        AppendGameLog($"[启动器] 正在准备启动版本 {version.Id}…");
        StatusMessage = $"正在校验并补全版本 {version.Id} 的文件…";
        var isPreparing = true;

        try
        {
            var metadata = await GetVersionMetadataAsync(version, cancellationToken);
            var javaRuntime = await PrepareLaunchFilesAsync(version, metadata, cancellationToken);

            account = await EnsureLaunchAccountAsync(account, cancellationToken);
            var plan = GameLaunchPlanBuilder.Build(
                metadata,
                account,
                javaRuntime,
                GameDirectory,
                _platform,
                _savedLaunchSettings);
            var sourceText = JavaRuntimeItem.GetSourceText(javaRuntime.Source);
            AppendGameLog(
                $"[启动器] 正在启动版本 {version.Id}（Java {javaRuntime.Version.DisplayVersion}，{sourceText}）…");
            StatusMessage = $"正在启动版本 {version.Id}…";
            IsPreparingGame = false;
            ProgressPercent = 0;
            DownloadProgressText = string.Empty;
            isPreparing = false;

            var progress = new Progress<string>(AppendGameLog);
            var result = await _gameLauncher.LaunchAsync(plan, progress, cancellationToken);
            if (result.ExitCode == 0)
            {
                StatusMessage = $"游戏 {version.Id} 已退出（退出码 0）。";
            }
            else
            {
                StatusMessage = $"游戏 {version.Id} 已退出（退出码 {result.ExitCode}）。";
                ErrorMessage = $"游戏进程异常退出（退出码 {result.ExitCode}）。";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = isPreparing
                ? $"已取消版本 {version.Id} 的启动准备。"
                : $"已停止版本 {version.Id} 的运行。";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "游戏未启动：准备超时。";
            ErrorMessage = "启动游戏准备超时，请检查网络后重试。";
        }
        catch (MicrosoftAuthException ex)
        {
            StatusMessage = "游戏未启动：账户令牌刷新失败。";
            ErrorMessage = $"刷新 Microsoft 账户令牌失败：{ex.Message} 请重新登录。";
        }
        catch (FileNotFoundException ex)
        {
            StatusMessage = "游戏未启动：缺少必需文件。";
            ErrorMessage = ex.Message;
        }
        catch (HashMismatchException ex)
        {
            StatusMessage = "游戏未启动：文件完整性校验失败。";
            ErrorMessage = $"启动前校验文件失败：{ex.Message}";
        }
        catch (JavaRuntimeUnavailableException ex)
        {
            StatusMessage = "游戏未启动：Java 运行时不可用。";
            ErrorMessage = ex.Message;
        }
        catch (JavaRuntimeChecksumException ex)
        {
            StatusMessage = "游戏未启动：Java 运行时完整性校验失败。";
            ErrorMessage = $"Java 运行时完整性校验失败：{ex.Message}";
        }
        catch (InvalidDataException ex)
        {
            StatusMessage = "游戏未启动：Java 运行时归档无效。";
            ErrorMessage = $"Java 运行时归档无效：{ex.Message}";
        }
        catch (NotSupportedException ex)
        {
            StatusMessage = "游戏未启动：当前平台不受支持。";
            ErrorMessage = ex.Message;
        }
        catch (HttpRequestException)
        {
            StatusMessage = "游戏未启动：无法获取版本详情或下载文件。";
            ErrorMessage = "启动游戏失败：无法连接服务器，请检查网络后重试。";
        }
        catch (FormatException ex)
        {
            StatusMessage = "游戏未启动：数据格式错误。";
            ErrorMessage = $"启动参数或版本数据格式错误：{ex.Message}";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = "游戏未启动。";
            ErrorMessage = $"启动游戏失败：{ex.Message}";
        }
        catch (ArgumentException ex)
        {
            StatusMessage = "游戏未启动。";
            ErrorMessage = $"启动游戏失败：{ex.Message}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = "游戏未启动：文件准备失败。";
            ErrorMessage = $"准备游戏文件失败：{ex.Message}";
        }
        finally
        {
            IsPreparingGame = false;
            IsGameRunning = false;
            ProgressPercent = 0;
            DownloadProgressText = string.Empty;
        }
    }

    private async Task<JavaRuntimeInfo> PrepareLaunchFilesAsync(
        VersionEntry version,
        VersionMetadata metadata,
        CancellationToken cancellationToken)
    {
        AppendGameLog($"[启动器] 正在校验并补全版本 {version.Id} 文件…");
        var installProgress = new Progress<VersionInstallProgress>(OnInstallProgress);
        var installResult = await _versionInstaller.InstallAsync(
            version,
            GameDirectory,
            installProgress,
            cancellationToken);
        RefreshInstalledVersions();
        AppendGameLog(
            installResult.DownloadedFiles > 0
                ? $"[启动器] 版本文件校验完成：补全 {installResult.DownloadedFiles} 个文件，复用 {installResult.ReusedFiles} 个文件。"
                : $"[启动器] 版本文件校验完成：{installResult.ReusedFiles} 个文件均完整，无需补全。");

        var requiredMajor = JavaRuntimeSelector.GetRequiredMajorVersion(metadata);
        RequiredJavaMajorVersion = requiredMajor;
        JavaRuntimeRequirementText = $"版本 {version.Id} 需要 Java {requiredMajor}。";
        ProgressPercent = 0;
        DownloadProgressText = $"正在检测 Java {requiredMajor} 运行时…";

        var runtimes = await _javaRuntimeDetector.DetectAsync(GameDirectory, cancellationToken);
        var runtime = JavaRuntimeSelector.Select(requiredMajor, runtimes);
        if (runtime is null)
        {
            AppendGameLog($"[启动器] 未找到 Java {requiredMajor} 运行时，正在自动下载…");
            StatusMessage = $"未找到 Java {requiredMajor} 运行时，正在自动下载…";
            var javaProgress = new Progress<JavaRuntimeInstallProgress>(OnAutoLaunchJavaProgress);
            runtime = await _javaRuntimeInstaller.EnsureInstalledAsync(
                requiredMajor,
                GameDirectory,
                javaProgress,
                cancellationToken);
            AppendGameLog(
                $"[启动器] Java {runtime.Version.DisplayVersion} 运行时已就绪：{runtime.ExecutablePath}");

            var refreshed = await _javaRuntimeDetector.DetectAsync(GameDirectory, cancellationToken);
            runtimes = refreshed.Any(item => string.Equals(
                item.ExecutablePath,
                runtime.ExecutablePath,
                StringComparison.OrdinalIgnoreCase))
                ? refreshed
                : [.. refreshed, runtime];
        }

        ApplyJavaDetectionResult(version, requiredMajor, runtimes);
        return SelectedJavaRuntime ?? runtime;
    }

    private void OnAutoLaunchJavaProgress(JavaRuntimeInstallProgress progress)
    {
        if (!IsPreparingGame)
        {
            return;
        }

        ProgressPercent = Math.Clamp(progress.Percent, 0, 100);
        DownloadProgressText = progress.Stage switch
        {
            JavaRuntimeInstallStage.Checking => "正在检查托管 Java 运行时…",
            JavaRuntimeInstallStage.Resolving => "正在查询可下载的 Java 运行时…",
            JavaRuntimeInstallStage.Downloading => $"正在自动下载 Java 运行时（{progress.Percent}%）…",
            JavaRuntimeInstallStage.Verifying => "正在校验 Java 运行时归档…",
            JavaRuntimeInstallStage.Extracting => "正在解压 Java 运行时…",
            JavaRuntimeInstallStage.Probing => "正在验证 Java 运行时…",
            JavaRuntimeInstallStage.Completed => "Java 运行时安装完成。",
            _ => "正在准备 Java 运行时…",
        };
    }

    private bool CanLaunchGame() =>
        !IsGameRunning
        && !IsDownloading
        && !IsDetectingJava
        && !IsInstallingJava
        && SelectedVersion is not null
        && CurrentAccount is not null;

    private async Task<AccountSession> EnsureLaunchAccountAsync(
        AccountSession account,
        CancellationToken cancellationToken)
    {
        if (account.Kind != AccountKind.Microsoft)
        {
            return account;
        }

        var needsRefresh = account.MinecraftAccessToken is null
            || account.MinecraftAccessTokenExpiresAt is null
            || account.MinecraftAccessTokenExpiresAt <= DateTimeOffset.UtcNow + TokenRefreshMargin;
        if (!needsRefresh)
        {
            return account;
        }

        if (_microsoftAuthFlow is null)
        {
            throw new InvalidOperationException(
                $"Microsoft 账户令牌需要刷新，但未配置客户端 ID（环境变量 {MicrosoftAuthOptions.ClientIdEnvironmentVariable}）；请重新登录或改用离线账户。");
        }

        var refreshed = await _microsoftAuthFlow.RefreshAsync(account, cancellationToken);
        try
        {
            await _accountStore.SaveAsync(refreshed, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"刷新 Microsoft 账户令牌后保存会话失败：{ex.Message}", ex);
        }

        CurrentAccount = refreshed;
        return refreshed;
    }

    private void ClearGameLog()
    {
        lock (_gameLogGate)
        {
            GameLogLines.Clear();
            GameLogText = string.Empty;
        }
    }

    private void AppendGameLog(string? line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }

        lock (_gameLogGate)
        {
            GameLogLines.Add(line);
            while (GameLogLines.Count > MaxGameLogLines)
            {
                GameLogLines.RemoveAt(0);
            }

            GameLogText = string.Join(Environment.NewLine, GameLogLines);
        }
    }

    partial void OnVersionSearchTextChanged(string value)
    {
        ApplyVersionFilter(updateStatus: true);
    }

    partial void OnSelectedVersionTypeChanged(VersionTypeOption? value)
    {
        if (value is null)
        {
            SelectedVersionType = VersionTypeOption.Release;
            return;
        }

        ApplyVersionFilter(updateStatus: true);
    }

    partial void OnSelectedVersionChanged(VersionListItem? value)
    {
        if (_isApplyingVersionFilter || IsLoading || value is null)
        {
            return;
        }

        ResetVersionDependentState();
        StatusMessage = BuildLoadedStatusMessage();
    }

    private void ApplyVersionFilter(bool updateStatus = false, string? preferredId = null)
    {
        var previous = SelectedVersion;
        var selection = SelectedVersionType?.Selection ?? VersionTypeSelection.Release;
        var filtered = VersionListFilter.Filter(_allVersions, VersionSearchText, selection);

        var existing = new Dictionary<string, VersionListItem>(StringComparer.Ordinal);
        foreach (var item in Versions)
        {
            existing[item.Id] = item;
        }

        var target = new List<VersionListItem>(filtered.Count);
        foreach (var entry in filtered)
        {
            var item = existing.TryGetValue(entry.Id, out var current) ? current : new VersionListItem(entry);
            item.IsInstalled = _installedVersionIds.Contains(entry.Id);
            target.Add(item);
        }

        var unchanged = target.Count == Versions.Count && target.SequenceEqual(Versions);
        if (!unchanged)
        {
            _isApplyingVersionFilter = true;
            try
            {
                Versions.Clear();
                foreach (var item in target)
                {
                    Versions.Add(item);
                }

                var desiredId = previous?.Id ?? preferredId;
                SelectedVersion = target.FirstOrDefault(item =>
                        string.Equals(item.Id, desiredId, StringComparison.Ordinal))
                    ?? target.FirstOrDefault();
            }
            finally
            {
                _isApplyingVersionFilter = false;
            }
        }

        if (!string.Equals(previous?.Id, SelectedVersion?.Id, StringComparison.Ordinal))
        {
            ResetVersionDependentState();
        }

        IsVersionListEmpty = Versions.Count == 0;
        VersionListEmptyText = _hasLoadedVersions
            ? "没有符合搜索或筛选条件的版本。"
            : "尚未加载版本清单，点击“获取版本清单”加载版本列表。";

        if (updateStatus)
        {
            StatusMessage = SelectedVersion is not null
                ? BuildLoadedStatusMessage()
                : _hasLoadedVersions
                    ? "已加载版本清单，但没有符合当前搜索或筛选条件的版本。"
                    : StatusMessage;
        }
    }

    private void RefreshInstalledVersions()
    {
        _installedVersionIds = ScanInstalledVersionIds();
        ApplyVersionFilter();
    }

    private HashSet<string> ScanInstalledVersionIds()
    {
        var installed = new HashSet<string>(StringComparer.Ordinal);
        if (_installedVersionScanner is null)
        {
            return installed;
        }

        try
        {
            return new HashSet<string>(
                _installedVersionScanner.FindInstalledVersionIds(GameDirectory),
                StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return installed;
        }
    }

    private string BuildLoadedStatusMessage()
    {
        if (SelectedVersion is null)
        {
            return "已加载版本清单，但没有符合当前搜索或筛选条件的版本。";
        }

        var label = (SelectedVersionType?.Selection ?? VersionTypeSelection.Release) switch
        {
            VersionTypeSelection.Release => "正式版",
            VersionTypeSelection.Snapshot => "快照",
            VersionTypeSelection.OldBeta => "旧版 Beta",
            VersionTypeSelection.OldAlpha => "旧版 Alpha",
            _ => "版本",
        };
        return $"已加载 {Versions.Count} 个{label}，当前选择 {SelectedVersion.Id}。";
    }

    private void ResetVersionDependentState()
    {
        RequiredJavaMajorVersion = 0;
        JavaRuntimeRequirementText = "点击“检测并匹配 Java”解析所选版本所需的 Java 运行时。";
        MatchedJavaRuntimeText = string.Empty;
        SelectedJavaRuntime = null;
    }

    private void ApplyLaunchSettings(GameLaunchSettings settings)
    {
        _savedLaunchSettings = settings;
        MinimumMemoryText = settings.MinimumMemoryMegabytes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        MaximumMemoryText = settings.MaximumMemoryMegabytes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        ExtraJvmArgumentsText = settings.ExtraJvmArguments;
        ExtraGameArgumentsText = settings.ExtraGameArguments;
        OnPropertyChanged(nameof(LaunchSettingsSummary));
    }

    private static string BuildLaunchSettingsSummary(GameLaunchSettings settings)
    {
        var memory = (settings.MinimumMemoryMegabytes, settings.MaximumMemoryMegabytes) switch
        {
            (not null, not null) =>
                $"最小内存 {settings.MinimumMemoryMegabytes} MB，最大内存 {settings.MaximumMemoryMegabytes} MB",
            (not null, null) => $"最小内存 {settings.MinimumMemoryMegabytes} MB",
            (null, not null) => $"最大内存 {settings.MaximumMemoryMegabytes} MB",
            _ => "内存使用 JVM 默认值",
        };
        var jvm = settings.ExtraJvmArguments.Length == 0
            ? "未设置自定义 JVM 参数"
            : $"自定义 JVM 参数：{settings.ExtraJvmArguments}";
        var game = settings.ExtraGameArguments.Length == 0
            ? "未设置自定义游戏参数"
            : $"自定义游戏参数：{settings.ExtraGameArguments}";
        return $"{memory}；{jvm}；{game}";
    }
}
