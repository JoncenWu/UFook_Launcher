using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UFookLauncher.Core;
using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Configuration;
using UFookLauncher.Core.Hashing;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Core.Paths;
using UFookLauncher.Services;

namespace UFookLauncher.ViewModels;

/// <summary>
/// 主窗口视图模型：展示环境信息，获取与选择 Minecraft 正式版，下载校验所选版本文件，
/// 管理离线 / Microsoft 账户登录，以及加载与保存启动器配置（游戏目录）。
/// </summary>
public partial class MainViewModel : ViewModelBase
{
    private const string ReleaseType = "release";

    private readonly IVersionManifestSource _versionManifestSource;
    private readonly IVersionInstaller _versionInstaller;
    private readonly IAccountStore _accountStore;
    private readonly IConfigStore _configStore;
    private readonly MicrosoftAuthFlow? _microsoftAuthFlow;
    private readonly string _defaultGameDirectory;

    /// <summary>供 XAML 设计时预览使用的无参构造函数；不会发起网络请求。</summary>
    public MainViewModel()
        : this(
            new HttpVersionManifestSource(new HttpClient()),
            new VersionInstallService(new HttpClient()),
            JsonAccountStore.CreateDefault(),
            JsonConfigStore.CreateDefault())
    {
    }

    /// <summary>创建主窗口视图模型并注入版本清单数据源、版本安装器、账户与配置依赖。</summary>
    /// <param name="versionManifestSource">版本清单数据源。</param>
    /// <param name="versionInstaller">版本文件安装器。</param>
    /// <param name="accountStore">账户会话存储。</param>
    /// <param name="configStore">启动器配置存储。</param>
    /// <param name="microsoftAuthFlow">Microsoft 登录流程；未配置客户端 ID 时为 <see langword="null"/>。</param>
    public MainViewModel(
        IVersionManifestSource versionManifestSource,
        IVersionInstaller versionInstaller,
        IAccountStore accountStore,
        IConfigStore configStore,
        MicrosoftAuthFlow? microsoftAuthFlow = null)
    {
        ArgumentNullException.ThrowIfNull(versionManifestSource);
        ArgumentNullException.ThrowIfNull(versionInstaller);
        ArgumentNullException.ThrowIfNull(accountStore);
        ArgumentNullException.ThrowIfNull(configStore);
        _versionManifestSource = versionManifestSource;
        _versionInstaller = versionInstaller;
        _accountStore = accountStore;
        _configStore = configStore;
        _microsoftAuthFlow = microsoftAuthFlow;
        _defaultGameDirectory = GameDirectoryResolver.ResolveForCurrentUser();
        GameDirectory = _defaultGameDirectory;
        GameDirectoryInput = _defaultGameDirectory;
    }

    /// <summary>已加载的正式版版本条目，保持清单原始顺序。</summary>
    public ObservableCollection<VersionEntry> Versions { get; } = [];

    /// <summary>当前生效的游戏目录（版本安装使用该值）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GameDirectorySummary))]
    public partial string GameDirectory { get; set; } = string.Empty;

    /// <summary>游戏目录输入框的编辑缓冲；保存并通过校验后才更新生效目录。</summary>
    [ObservableProperty]
    public partial string GameDirectoryInput { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    public partial VersionEntry? SelectedVersion { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadVersionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallVersionCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveGameDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetGameDirectoryCommand))]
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

    [ObservableProperty]
    public partial string OfflineUsername { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccount))]
    [NotifyPropertyChangedFor(nameof(AccountDisplayName))]
    [NotifyPropertyChangedFor(nameof(AccountIdText))]
    [NotifyPropertyChangedFor(nameof(AccountKindText))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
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

    /// <summary>是否存在需要展示的错误提示。</summary>
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>当前平台默认游戏目录（用于“恢复默认”）。</summary>
    public string DefaultGameDirectory => _defaultGameDirectory;

    /// <summary>当前生效游戏目录的展示文本。</summary>
    public string GameDirectorySummary => $"当前生效：{GameDirectory}";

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
            var config = new LauncherConfig(normalized);
            await _configStore.SaveAsync(config, cancellationToken);
            GameDirectory = config.GameDirectory;
            GameDirectoryInput = config.GameDirectory;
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
            var config = new LauncherConfig(_defaultGameDirectory);
            await _configStore.SaveAsync(config, cancellationToken);
            GameDirectory = config.GameDirectory;
            GameDirectoryInput = config.GameDirectory;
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

    private bool CanEditGameDirectory() => !IsDownloading;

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

    partial void OnSelectedVersionChanged(VersionEntry? value)
    {
        if (!IsLoading && value is not null)
        {
            StatusMessage = $"已加载 {Versions.Count} 个正式版，当前选择 {value.Id}。";
        }
    }
}
