using CommunityToolkit.Mvvm.ComponentModel;
using UFookLauncher.Core;
using UFookLauncher.Core.Paths;

namespace UFookLauncher.ViewModels;

/// <summary>主窗口视图模型。当前仅展示环境信息，游戏启动流程尚未接入。</summary>
public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string GameDirectory { get; set; } = GameDirectoryResolver.ResolveForCurrentUser();

    [ObservableProperty]
    public partial string StatusMessage { get; set; } =
        "当前为项目骨架版本：版本清单获取、游戏下载与启动流程尚未接入。";

    public string LauncherName => LauncherInfo.Name;

    public string VersionText => $"v{LauncherInfo.Version}";
}
