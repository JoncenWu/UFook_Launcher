using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Launch;
using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Launch;

public class GameLaunchPlanBuilderTests
{
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static readonly PlatformInfo WindowsX64 = new("windows", "x64", "10.0");
    private static readonly PlatformInfo LinuxX64 = new("linux", "x64", "6.0");

    private static readonly AccountSession OfflineAccount =
        AccountSession.CreateOffline(OfflineAccountProfile());

    private static readonly JavaRuntimeInfo JavaRuntime =
        new("/java/bin/java", JavaVersion.Parse("21.0.5"), JavaRuntimeSource.Managed);

    [Fact]
    public void Build_ModernVersion_AssemblesClasspathJvmGameArgumentsAndPlaceholders()
    {
        var root = TestRoot("modern");
        var metadata = CreateMetadata(
            [
                Library(
                    "com.example:common:1.0",
                    artifact: Info("com/example/common/1.0/common-1.0.jar")),
                Library(
                    "com.example:win-only:1.0",
                    rules: [AllowOs("windows")],
                    artifact: Info("com/example/win/1.0/win-1.0.jar")),
                Library(
                    "com.example:mac-only:1.0",
                    rules: [AllowOs("osx")],
                    artifact: Info("com/example/mac/1.0/mac-1.0.jar")),
                Library(
                    "org.lwjgl:platform:2.9.4",
                    rules: [AllowOs("windows")],
                    classifiers: new Dictionary<string, DownloadInfo>
                    {
                        ["natives-windows-64"] = Info("org/lwjgl/platform/2.9.4/platform-natives-windows-64.jar"),
                    },
                    natives: new Dictionary<string, string> { ["windows"] = "natives-windows-${arch}" },
                    exclude: ["META-INF/"]),
            ],
            new VersionArguments(
                [
                    new VersionArgument([], ["-Djava.library.path=${natives_directory}"]),
                    new VersionArgument([AllowOs("windows")], ["-Xss1M"]),
                    new VersionArgument([AllowOs("osx")], ["-XstartOnFirstThread"]),
                    new VersionArgument([], ["-cp", "${classpath}"]),
                ],
                [
                    new VersionArgument([], ["--username", "${auth_player_name}"]),
                    new VersionArgument([], ["--uuid", "${auth_uuid}"]),
                    new VersionArgument([], ["--accessToken", "${auth_access_token}"]),
                    new VersionArgument([], ["--userType", "${user_type}"]),
                    new VersionArgument([], ["--userProperties", "${user_properties}"]),
                    new VersionArgument([], ["--gameDir", "${game_directory}"]),
                    new VersionArgument([], ["--assetsDir", "${assets_root}"]),
                    new VersionArgument([], ["--assetIndex", "${assets_index_name}"]),
                    new VersionArgument([], ["--version", "${version_name}"]),
                    new VersionArgument([], ["--versionType", "${version_type}"]),
                    new VersionArgument(
                        [new LibraryRule(RuleAction.Allow, null, new Dictionary<string, bool> { ["is_demo_user"] = true })],
                        ["--demo"]),
                    new VersionArgument(
                        [new LibraryRule(RuleAction.Allow, null, new Dictionary<string, bool> { ["has_custom_resolution"] = true })],
                        ["--width", "${resolution_width}"]),
                    new VersionArgument([AllowOs("windows")], ["--windows-arg"]),
                ]),
            logging: new VersionLogging(new LoggingClientConfig(
                "-Dlog4j.configurationFile=${path}",
                new LoggingConfigFile(
                    "client-1.21.2.xml",
                    new Uri("https://example.test/log4j.xml"),
                    HashB,
                    100))));

        var plan = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64);

        var normalizedRoot = NormalizeRoot(root);
        var nativesDirectory = Path.Combine(normalizedRoot, "versions", "1.21.4", "natives");
        var assetsRoot = Path.Combine(normalizedRoot, "assets");
        var logConfigPath = Path.Combine(assetsRoot, "log_configs", "client-1.21.2.xml");
        var commonJar = Path.Combine(normalizedRoot, "libraries", "com", "example", "common", "1.0", "common-1.0.jar");
        var winJar = Path.Combine(normalizedRoot, "libraries", "com", "example", "win", "1.0", "win-1.0.jar");
        var clientJar = Path.Combine(normalizedRoot, "versions", "1.21.4", "1.21.4.jar");
        var classpath = string.Join(";", commonJar, winJar, clientJar);
        var nativeJar = Path.Combine(
            normalizedRoot,
            "libraries",
            "org",
            "lwjgl",
            "platform",
            "2.9.4",
            "platform-natives-windows-64.jar");

        Assert.Equal("/java/bin/java", plan.JavaExecutablePath);
        Assert.Equal(normalizedRoot, plan.WorkingDirectory);
        Assert.Equal(nativesDirectory, plan.NativesDirectory);
        Assert.Equal(Path.Combine(assetsRoot, "indexes", "19.json"), plan.AssetIndexPath);
        Assert.Equal(logConfigPath, plan.LogConfigPath);
        Assert.Equal([commonJar, winJar, clientJar], plan.ClasspathEntries);
        Assert.Equal(
            [
                "-Dlog4j.configurationFile=" + logConfigPath,
                "-Djava.library.path=" + nativesDirectory,
                "-Xss1M",
                "-cp",
                classpath,
                "net.minecraft.client.main.Main",
                "--username",
                "Steve",
                "--uuid",
                "5627dd98e6be3c21b8a8e92344183641",
                "--accessToken",
                "0",
                "--userType",
                "legacy",
                "--userProperties",
                "{}",
                "--gameDir",
                normalizedRoot,
                "--assetsDir",
                assetsRoot,
                "--assetIndex",
                "19",
                "--version",
                "1.21.4",
                "--versionType",
                "release",
                "--windows-arg",
            ],
            plan.Arguments);
        Assert.DoesNotContain(plan.Arguments, static arg => arg.Contains("demo", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Arguments, static arg => arg.Contains("resolution", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Arguments, static arg => arg.Contains("mac-1.0", StringComparison.Ordinal));

        var nativeArchive = Assert.Single(plan.NativeArchives);
        Assert.Equal(nativeJar, nativeArchive.ArchivePath);
        Assert.Equal(["META-INF/"], nativeArchive.ExcludedPrefixes);
    }

    [Fact]
    public void Build_MicrosoftAccountWithoutLogging_InjectsLibraryPathAndClasspathAndUsesMsaPlaceholders()
    {
        var root = TestRoot("microsoft");
        var account = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "mc-access-token",
            new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero));
        var metadata = CreateMetadata(
            [],
            new VersionArguments(
                [new VersionArgument([], ["-Xmx1G"])],
                [
                    new VersionArgument([], ["--accessToken", "${auth_access_token}"]),
                    new VersionArgument([], ["--userType", "${user_type}"]),
                    new VersionArgument([], ["--uuid", "${auth_uuid}"]),
                ]));

        var plan = GameLaunchPlanBuilder.Build(metadata, account, JavaRuntime, root, LinuxX64);

        var normalizedRoot = NormalizeRoot(root);
        var nativesDirectory = Path.Combine(normalizedRoot, "versions", "1.21.4", "natives");
        var clientJar = Path.Combine(normalizedRoot, "versions", "1.21.4", "1.21.4.jar");

        Assert.Null(plan.LogConfigPath);
        Assert.Equal([clientJar], plan.ClasspathEntries);
        Assert.Empty(plan.NativeArchives);
        Assert.Equal(
            [
                "-Xmx1G",
                "-Djava.library.path=" + nativesDirectory,
                "-cp",
                clientJar,
                "net.minecraft.client.main.Main",
                "--accessToken",
                "mc-access-token",
                "--userType",
                "msa",
                "--uuid",
                "069a79f444e94726a5befca90e38aaf5",
            ],
            plan.Arguments);
    }

    [Fact]
    public void Build_LegacyMinecraftArguments_UsesDefaultJvmArgumentsAndSplitsTemplate()
    {
        var root = TestRoot("legacy");
        var metadata = CreateMetadata(
            [
                Library(
                    "org.lwjgl:platform:2.9.4",
                    rules: [AllowOs("windows")],
                    classifiers: new Dictionary<string, DownloadInfo>
                    {
                        ["natives-windows-64"] = Info("org/lwjgl/platform/2.9.4/platform-natives-windows-64.jar"),
                    },
                    natives: new Dictionary<string, string> { ["windows"] = "natives-windows-${arch}" }),
            ],
            minecraftArguments:
                "--username ${auth_player_name} --uuid ${auth_uuid} --gameDir ${game_directory} " +
                "--userProperties ${user_properties} --userType ${user_type}");

        var plan = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64);

        var normalizedRoot = NormalizeRoot(root);
        var nativesDirectory = Path.Combine(normalizedRoot, "versions", "1.21.4", "natives");
        var clientJar = Path.Combine(normalizedRoot, "versions", "1.21.4", "1.21.4.jar");
        Assert.Equal(
            [
                "-Djava.library.path=" + nativesDirectory,
                "-cp",
                clientJar,
                "net.minecraft.client.main.Main",
                "--username",
                "Steve",
                "--uuid",
                "5627dd98e6be3c21b8a8e92344183641",
                "--gameDir",
                normalizedRoot,
                "--userProperties",
                "{}",
                "--userType",
                "legacy",
            ],
            plan.Arguments);
        var native = Assert.Single(plan.NativeArchives);
        Assert.Equal(
            Path.Combine(
                normalizedRoot,
                "libraries",
                "org",
                "lwjgl",
                "platform",
                "2.9.4",
                "platform-natives-windows-64.jar"),
            native.ArchivePath);
        Assert.Empty(native.ExcludedPrefixes);
    }

    [Fact]
    public void Build_DuplicateLibraryArtifactPaths_AreDeduplicatedAndClientJarIsLast()
    {
        var root = TestRoot("dedupe");
        var duplicate = Info("com/example/dup/1.0/dup-1.0.jar");
        var metadata = CreateMetadata(
            [
                Library("com.example:dup:1.0", artifact: duplicate),
                Library("com.example:dup-copy:1.0", artifact: duplicate),
            ],
            minecraftArguments: "--username ${auth_player_name}");

        var plan = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64);

        var normalizedRoot = NormalizeRoot(root);
        Assert.Equal(
            [
                Path.Combine(normalizedRoot, "libraries", "com", "example", "dup", "1.0", "dup-1.0.jar"),
                Path.Combine(normalizedRoot, "versions", "1.21.4", "1.21.4.jar"),
            ],
            plan.ClasspathEntries);
    }

    [Fact]
    public void Build_WithLaunchSettings_AppendsMemoryAndCustomArgumentsAfterVersionArguments()
    {
        var root = TestRoot("launch-settings");
        var metadata = CreateMetadata(
            [],
            new VersionArguments(
                [new VersionArgument([], ["-Xmx1G", "-cp", "${classpath}"])],
                [
                    new VersionArgument([], ["--username", "${auth_player_name}"]),
                    new VersionArgument([], ["--gameDir", "${game_directory}"]),
                ]));
        var settings = new GameLaunchSettings(
            512,
            4096,
            "-XX:+UseG1GC -Dcustom.dir=\"${game_directory}\"",
            "--width 1280 --title \"Hello World\"");

        var plan = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64, settings);

        var normalizedRoot = NormalizeRoot(root);
        var nativesDirectory = Path.Combine(normalizedRoot, "versions", "1.21.4", "natives");
        var clientJar = Path.Combine(normalizedRoot, "versions", "1.21.4", "1.21.4.jar");
        Assert.Equal(
            [
                "-Xmx1G",
                "-cp",
                clientJar,
                "-Djava.library.path=" + nativesDirectory,
                "-Xms512M",
                "-Xmx4096M",
                "-XX:+UseG1GC",
                "-Dcustom.dir=" + normalizedRoot,
                "net.minecraft.client.main.Main",
                "--username",
                "Steve",
                "--gameDir",
                normalizedRoot,
                "--width",
                "1280",
                "--title",
                "Hello World",
            ],
            plan.Arguments);
    }

    [Fact]
    public void Build_WithDefaultLaunchSettings_AddsNoMemoryOrCustomArguments()
    {
        var root = TestRoot("default-settings");
        var metadata = CreateMetadata([], minecraftArguments: "--username ${auth_player_name}");

        var withoutSettings = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64);
        var withDefaultSettings = GameLaunchPlanBuilder.Build(
            metadata,
            OfflineAccount,
            JavaRuntime,
            root,
            WindowsX64,
            GameLaunchSettings.Default);

        Assert.Equal(withoutSettings.Arguments, withDefaultSettings.Arguments);
        Assert.DoesNotContain(
            withDefaultSettings.Arguments,
            static argument => argument.StartsWith("-Xms", StringComparison.Ordinal)
                || argument.StartsWith("-Xmx", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WithOnlyMaximumMemoryAndGameArguments_AddsOnlyConfiguredOptions()
    {
        var root = TestRoot("partial-settings");
        var metadata = CreateMetadata([], minecraftArguments: "--username ${auth_player_name}");
        var settings = new GameLaunchSettings(
            maximumMemoryMegabytes: 2048,
            extraGameArguments: "--demo --width 1280");

        var plan = GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, root, WindowsX64, settings);

        Assert.Contains("-Xmx2048M", plan.Arguments);
        Assert.DoesNotContain(
            plan.Arguments,
            static argument => argument.StartsWith("-Xms", StringComparison.Ordinal));
        Assert.Equal(["--demo", "--width", "1280"], plan.Arguments.TakeLast(3));
    }

    [Fact]
    public void Build_LaunchSettingsWithUnknownPlaceholder_ThrowsFormatException()
    {
        var metadata = CreateMetadata([], minecraftArguments: "--username ${auth_player_name}");
        var settings = new GameLaunchSettings(extraJvmArguments: "-Dfoo=${missing_setting_placeholder}");

        var exception = Assert.Throws<FormatException>(
            () => GameLaunchPlanBuilder.Build(
                metadata,
                OfflineAccount,
                JavaRuntime,
                TestRoot("settings-placeholder"),
                WindowsX64,
                settings));

        Assert.Contains("missing_setting_placeholder", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_UnknownPlaceholder_ThrowsFormatException()
    {
        var metadata = CreateMetadata(
            [],
            new VersionArguments(
                [],
                [new VersionArgument([], ["--foo", "${missing_placeholder}"])]));

        var ex = Assert.Throws<FormatException>(
            () => GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, TestRoot("placeholder"), WindowsX64));

        Assert.Contains("missing_placeholder", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_MissingGameArguments_ThrowsFormatException(bool argumentsWithoutGame)
    {
        var metadata = argumentsWithoutGame
            ? CreateMetadata([], new VersionArguments([new VersionArgument([], ["-Xmx1G"])], []))
            : CreateMetadata([], null);

        var ex = Assert.Throws<FormatException>(
            () => GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, TestRoot("noargs"), WindowsX64));

        Assert.Contains("缺少启动参数", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_MicrosoftAccountWithoutAccessToken_ThrowsInvalidOperationException()
    {
        var account = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token");
        var metadata = CreateMetadata(
            [],
            new VersionArguments([], [new VersionArgument([], ["--accessToken", "${auth_access_token}"])]));

        var ex = Assert.Throws<InvalidOperationException>(
            () => GameLaunchPlanBuilder.Build(metadata, account, JavaRuntime, TestRoot("notoken"), WindowsX64));

        Assert.Contains("访问令牌", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_BlankGameDirectory_ThrowsArgumentException()
    {
        var metadata = CreateMetadata([], minecraftArguments: "--username ${auth_player_name}");

        Assert.Throws<ArgumentException>(
            () => GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, "  ", WindowsX64));
    }

    [Fact]
    public void Build_UnsafeVersionId_ThrowsFormatException()
    {
        var metadata = CreateMetadata([], minecraftArguments: "--username ${auth_player_name}") with { Id = "../evil" };

        Assert.Throws<FormatException>(
            () => GameLaunchPlanBuilder.Build(metadata, OfflineAccount, JavaRuntime, TestRoot("evil"), WindowsX64));
    }

    private static PlayerProfile OfflineAccountProfile() =>
        new("5627dd98-e6be-3c21-b8a8-e92344183641", "Steve");

    private static string TestRoot(string leaf)
    {
        var root = Path.Combine(Path.GetTempPath(), $"ufook-launch-{leaf}");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }

    private static string NormalizeRoot(string root) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    private static LibraryRule AllowOs(string osName) =>
        new(RuleAction.Allow, new OsCondition(osName, null, null), null);

    private static DownloadInfo Info(string path) =>
        new(new Uri($"https://example.test/{path}"), HashA, 1, path);

    private static Library Library(
        string name,
        IReadOnlyList<LibraryRule>? rules = null,
        DownloadInfo? artifact = null,
        IReadOnlyDictionary<string, DownloadInfo>? classifiers = null,
        IReadOnlyDictionary<string, string>? natives = null,
        IReadOnlyList<string>? exclude = null) =>
        new(
            name,
            rules ?? [],
            new LibraryDownloads(artifact, classifiers ?? new Dictionary<string, DownloadInfo>()),
            natives ?? new Dictionary<string, string>(),
            exclude ?? []);

    private static VersionMetadata CreateMetadata(
        IReadOnlyList<Library> libraries,
        VersionArguments? arguments = null,
        string? minecraftArguments = null,
        VersionLogging? logging = null) => new(
            "1.21.4",
            "release",
            "net.minecraft.client.main.Main",
            "19",
            new AssetIndexInfo(
                "19",
                new Uri("https://example.test/assets/19.json"),
                HashA,
                10,
                null),
            new DownloadInfo(new Uri("https://example.test/client.jar"), HashB, 20, null),
            new JavaVersionInfo("java-runtime-delta", 21),
            libraries,
            arguments,
            minecraftArguments,
            logging);
}
