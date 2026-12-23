using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using UFookLauncher.ViewModels;

namespace UFookLauncher.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (DataContext is MainViewModel viewModel)
        {
            _ = viewModel.LoadConfigCommand.ExecuteAsync(null);
            _ = viewModel.LoadAccountCommand.ExecuteAsync(null);
        }
    }

    private async void OnBrowseGameDirectoryClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            var storageProvider = topLevel?.StorageProvider;
            if (storageProvider is null)
            {
                viewModel.ReportGameDirectoryPickerError("当前窗口不支持系统目录选择器。");
                return;
            }

            if (!storageProvider.CanPickFolder)
            {
                viewModel.ReportGameDirectoryPickerError("当前平台不支持选择目录，请手动输入绝对路径。");
                return;
            }

            var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "选择游戏目录",
                AllowMultiple = false,
            });
            var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
            viewModel.ApplyPickedGameDirectory(path);
        }
        catch (Exception ex)
        {
            viewModel.ReportGameDirectoryPickerError(ex.Message);
        }
    }
}
