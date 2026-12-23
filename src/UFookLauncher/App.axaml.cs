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
    private readonly HttpClient _httpClient = CreateHttpClient();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var versionManifestSource = new HttpVersionManifestSource(_httpClient);
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(versionManifestSource),
            };
            desktop.Exit += (_, _) => _httpClient.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15),
        };
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            $"UFookLauncher/{LauncherInfo.Version}");
        return client;
    }
}
