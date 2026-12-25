using System.Text.RegularExpressions;
using UFookLauncher.Core.Accounts;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Core.Launch;

/// <summary>按版本详情、账户与 Java 运行时组装游戏启动计划的纯函数入口。</summary>
public static partial class GameLaunchPlanBuilder
{
    /// <summary>组装启动计划。</summary>
    /// <param name="metadata">版本详情。</param>
    /// <param name="account">当前账户会话。</param>
    /// <param name="javaRuntime">选定的 Java 运行时。</param>
    /// <param name="gameDirectory">游戏目录绝对路径。</param>
    /// <param name="platform">目标平台信息（用于规则求值与类路径分隔符）。</param>
    /// <param name="launchSettings">
    /// 可选的用户启动设置：内存参数（`-Xms` / `-Xmx`）与追加在版本 JVM / 游戏参数之后的自定义参数
    /// （支持与版本参数相同的占位符）；为 <see langword="null"/> 时不添加。
    /// </param>
    /// <returns>启动计划。</returns>
    /// <exception cref="ArgumentException">游戏目录为空时抛出。</exception>
    /// <exception cref="FormatException">
    /// 版本号、库路径或参数模板无效，包含未知占位符，或缺少启动参数时抛出。
    /// </exception>
    /// <exception cref="InvalidOperationException">Microsoft 账户缺少 Minecraft 访问令牌时抛出。</exception>
    public static GameLaunchPlan Build(
        VersionMetadata metadata,
        AccountSession account,
        JavaRuntimeInfo javaRuntime,
        string gameDirectory,
        PlatformInfo platform,
        GameLaunchSettings? launchSettings = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(javaRuntime);
        ArgumentNullException.ThrowIfNull(platform);
        if (string.IsNullOrWhiteSpace(gameDirectory))
        {
            throw new ArgumentException("游戏目录不能为空。", nameof(gameDirectory));
        }

        if (string.IsNullOrWhiteSpace(javaRuntime.ExecutablePath))
        {
            throw new ArgumentException("Java 可执行文件路径不能为空。", nameof(javaRuntime));
        }

        if (string.IsNullOrWhiteSpace(metadata.MainClass))
        {
            throw new FormatException("字段 mainClass 缺失或为空。");
        }

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDirectory));
        var separatorChar = Path.DirectorySeparatorChar;
        string ToFullPath(string relativePath) =>
            Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', separatorChar)));

        var versionDirectory = "versions/" + VersionPaths.ValidateSegment(metadata.Id, nameof(metadata.Id));
        var nativesDirectory = ToFullPath(versionDirectory + "/natives");
        var assetIndexPath = ToFullPath(VersionPaths.AssetIndex(metadata.AssetIndex.Id));
        var logConfigPath = metadata.Logging is null
            ? null
            : ToFullPath(VersionPaths.LogConfig(metadata.Logging.Client.File.Id));

        var classpathEntries = new List<string>();
        var seenClasspathPaths = new HashSet<string>(StringComparer.Ordinal);
        var nativeArchives = new List<NativeArchive>();
        var seenNativePaths = new HashSet<string>(StringComparer.Ordinal);

        void AddClasspath(string relativePath)
        {
            if (seenClasspathPaths.Add(relativePath))
            {
                classpathEntries.Add(ToFullPath(relativePath));
            }
        }

        foreach (var library in metadata.Libraries)
        {
            if (!RuleEvaluator.IsAllowed(library.Rules, platform))
            {
                continue;
            }

            if (library.Downloads.Artifact is { } artifact)
            {
                AddClasspath(VersionPaths.Library(RequireArtifactPath(artifact, library.Name)));
            }

            if (DownloadPlanBuilder.TryResolveNative(library, platform, out var native))
            {
                var relativePath = VersionPaths.Library(RequireArtifactPath(native, library.Name));
                if (seenNativePaths.Add(relativePath))
                {
                    nativeArchives.Add(new NativeArchive(ToFullPath(relativePath), library.ExtractExclude));
                }
            }
        }

        AddClasspath(VersionPaths.ClientJar(metadata.Id));

        var classpathSeparator = string.Equals(platform.OsName, "windows", StringComparison.OrdinalIgnoreCase)
            ? ";"
            : ":";
        var classpath = string.Join(classpathSeparator, classpathEntries);

        var placeholders = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["auth_player_name"] = account.Profile.Name,
            ["auth_uuid"] = account.Profile.Id.Replace("-", string.Empty, StringComparison.Ordinal),
            ["auth_access_token"] = ResolveAccessToken(account),
            ["user_type"] = account.Kind == AccountKind.Offline ? "legacy" : "msa",
            ["user_properties"] = "{}",
            ["auth_xuid"] = "0",
            ["clientid"] = "0",
            ["version_name"] = metadata.Id,
            ["version_type"] = metadata.Type,
            ["game_directory"] = root,
            ["assets_root"] = Path.Combine(root, "assets"),
            ["assets_index_name"] = metadata.AssetIndex.Id,
            ["library_directory"] = Path.Combine(root, "libraries"),
            ["natives_directory"] = nativesDirectory,
            ["launcher_name"] = LauncherInfo.Name,
            ["launcher_version"] = LauncherInfo.Version,
            ["classpath"] = classpath,
            ["classpath_separator"] = classpathSeparator,
            ["path"] = logConfigPath ?? string.Empty,
        };

        var jvmArguments = new List<string>();
        if (metadata.Logging is { Client.Argument: var loggingArgument } && logConfigPath is not null)
        {
            jvmArguments.Add(Substitute(loggingArgument, placeholders));
        }

        var evaluatedJvm = EvaluateArguments(metadata.Arguments?.Jvm, platform, placeholders);
        if (evaluatedJvm.Count > 0)
        {
            jvmArguments.AddRange(evaluatedJvm);
            if (!evaluatedJvm.Any(static argument =>
                    argument.StartsWith("-Djava.library.path=", StringComparison.Ordinal)))
            {
                jvmArguments.Add($"-Djava.library.path={nativesDirectory}");
            }

            if (!evaluatedJvm.Any(argument => string.Equals(argument, classpath, StringComparison.Ordinal)))
            {
                jvmArguments.Add("-cp");
                jvmArguments.Add(classpath);
            }
        }
        else
        {
            jvmArguments.Add($"-Djava.library.path={nativesDirectory}");
            jvmArguments.Add("-cp");
            jvmArguments.Add(classpath);
        }

        if (launchSettings is not null)
        {
            if (launchSettings.MinimumMemoryMegabytes is { } minimumMemory)
            {
                jvmArguments.Add($"-Xms{minimumMemory}M");
            }

            if (launchSettings.MaximumMemoryMegabytes is { } maximumMemory)
            {
                jvmArguments.Add($"-Xmx{maximumMemory}M");
            }

            foreach (var argument in ArgumentLineSplitter.Split(launchSettings.ExtraJvmArguments))
            {
                jvmArguments.Add(Substitute(argument, placeholders));
            }
        }

        var gameArguments = new List<string>();
        if (metadata.Arguments is { Game.Count: > 0 })
        {
            gameArguments.AddRange(EvaluateArguments(metadata.Arguments.Game, platform, placeholders));
        }
        else if (!string.IsNullOrWhiteSpace(metadata.MinecraftArguments))
        {
            foreach (var token in metadata.MinecraftArguments.Split(
                         (char[]?)null,
                         StringSplitOptions.RemoveEmptyEntries))
            {
                gameArguments.Add(Substitute(token, placeholders));
            }
        }
        else
        {
            throw new FormatException("版本详情缺少启动参数（arguments.game 或 minecraftArguments）。");
        }

        if (launchSettings is not null)
        {
            foreach (var argument in ArgumentLineSplitter.Split(launchSettings.ExtraGameArguments))
            {
                gameArguments.Add(Substitute(argument, placeholders));
            }
        }

        var arguments = new List<string>(jvmArguments.Count + 1 + gameArguments.Count);
        arguments.AddRange(jvmArguments);
        arguments.Add(metadata.MainClass);
        arguments.AddRange(gameArguments);

        return new GameLaunchPlan(
            javaRuntime.ExecutablePath,
            root,
            nativesDirectory,
            assetIndexPath,
            logConfigPath,
            classpathEntries,
            arguments,
            nativeArchives);
    }

    private static string ResolveAccessToken(AccountSession account)
    {
        if (account.Kind == AccountKind.Offline)
        {
            return "0";
        }

        if (string.IsNullOrWhiteSpace(account.MinecraftAccessToken))
        {
            throw new InvalidOperationException(
                "Microsoft 账户缺少 Minecraft 访问令牌，请重新登录或等待令牌刷新后重试。");
        }

        return account.MinecraftAccessToken;
    }

    private static List<string> EvaluateArguments(
        IReadOnlyList<VersionArgument>? arguments,
        PlatformInfo platform,
        IReadOnlyDictionary<string, string> placeholders)
    {
        var result = new List<string>();
        if (arguments is null)
        {
            return result;
        }

        foreach (var argument in arguments)
        {
            if (!RuleEvaluator.IsAllowed(argument.Rules, platform))
            {
                continue;
            }

            foreach (var value in argument.Values)
            {
                result.Add(Substitute(value, placeholders));
            }
        }

        return result;
    }

    private static string Substitute(string template, IReadOnlyDictionary<string, string> placeholders) =>
        PlaceholderPattern().Replace(template, match =>
        {
            var name = match.Groups[1].Value;
            if (!placeholders.TryGetValue(name, out var value))
            {
                throw new FormatException($"启动参数包含未知占位符：'${{{name}}}'。");
            }

            return value;
        });

    private static string RequireArtifactPath(DownloadInfo download, string libraryName) =>
        download.Path ?? throw new FormatException($"库 {libraryName} 的下载项缺少路径。");

    [GeneratedRegex(@"\$\{([^}]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderPattern();
}
