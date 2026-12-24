using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using UFookLauncher.Core;
using UFookLauncher.Core.Accounts;
using UFookLauncher.Services;
using UFookLauncher.ViewModels;
using UFookLauncher.Views;

namespace UFookLauncher;

public partial class App : Application
{
    private readonly HttpClient _manifestHttpClient = CreateHttpClient(TimeSpan.FromSeconds(15));
    private readonly HttpClient _downloadHttpClient = CreateHttpClient(TimeSpan.FromMinutes(10));
    private readonly HttpClient _authHttpClient = CreateHttpClient(TimeSpan.FromSeconds(30));

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var versionManifestSource = new HttpVersionManifestSource(_manifestHttpClient);
            var versionMetadataSource = new HttpVersionMetadataSource(_manifestHttpClient);
            var versionInstaller = new VersionInstallService(_downloadHttpClient);
            var javaProbe = new ProcessJavaRuntimeProbe();
            var javaRuntimeDetector = new SystemJavaRuntimeDetector(
                javaProbe,
                new SystemJavaRuntimeCandidateProvider());
            var javaRuntimeInstaller = new JavaRuntimeInstallService(
                _downloadHttpClient,
                new HttpAdoptiumJavaRuntimeSource(_manifestHttpClient),
                javaProbe);
            var gameLauncher = new GameLaunchService();
            var accountStore = JsonAccountStore.CreateDefault();
            var configStore = JsonConfigStore.CreateDefault();
            var microsoftAuthFlow = CreateMicrosoftAuthFlow();
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(
                    versionManifestSource,
                    versionMetadataSource,
                    versionInstaller,
                    javaRuntimeDetector,
                    javaRuntimeInstaller,
                    gameLauncher,
                    accountStore,
                    configStore,
                    microsoftAuthFlow,
                    installedVersionScanner: new InstalledVersionScanner()),
            };
            desktop.Exit += (_, _) =>
            {
                _manifestHttpClient.Dispose();
                _downloadHttpClient.Dispose();
                _authHttpClient.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private MicrosoftAuthFlow? CreateMicrosoftAuthFlow()
    {
        var clientId = Environment.GetEnvironmentVariable(MicrosoftAuthOptions.ClientIdEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return null;
        }

        var transport = new HttpMicrosoftAuthTransport(_authHttpClient);
        return new MicrosoftAuthFlow(transport, new MicrosoftAuthOptions(clientId));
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
