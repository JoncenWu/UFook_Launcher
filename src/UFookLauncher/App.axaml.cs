using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using UFookLauncher.Core;
using UFookLauncher.Services;
using UFookLauncher.ViewModels;
using UFookLauncher.Views;

namespace UFookLauncher;

public partial class App : Application
{
    private readonly HttpClient _manifestHttpClient = CreateHttpClient(TimeSpan.FromSeconds(15));
    private readonly HttpClient _downloadHttpClient = CreateHttpClient(TimeSpan.FromMinutes(10));

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var versionManifestSource = new HttpVersionManifestSource(_manifestHttpClient);
            var versionInstaller = new VersionInstallService(_downloadHttpClient);
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(versionManifestSource, versionInstaller),
            };
            desktop.Exit += (_, _) =>
            {
                _manifestHttpClient.Dispose();
                _downloadHttpClient.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static HttpClient CreateHttpClient(TimeSpan timeout)
    {
        var client = new HttpClient
        {
            Timeout = timeout,
        };
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            $"UFookLauncher/{LauncherInfo.Version}");
        return client;
    }
}
