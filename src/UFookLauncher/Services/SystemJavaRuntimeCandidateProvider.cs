using UFookLauncher.Core.Java;
using UFookLauncher.Core.Paths;

namespace UFookLauncher.Services;

/// <summary>
/// 按固定优先级收集本机 Java 可执行文件候选：游戏目录下托管运行时、<c>JAVA_HOME</c>、
/// <c>PATH</c> 各目录，以及各平台常见安装目录。仅返回实际存在的文件并去重。
/// </summary>
public sealed class SystemJavaRuntimeCandidateProvider : IJavaRuntimeCandidateProvider
{
    private static readonly string[] WindowsVendors =
        ["Java", "Eclipse Adoptium", "Microsoft", "Zulu", "BellSoft"];

    private readonly OperatingSystemKind? _osOverride;
    private readonly Func<string, string?> _getEnvironmentVariable;
    private readonly bool _includeCommonDirectories;

    /// <summary>创建候选提供者。</summary>
    /// <param name="os">目标操作系统；为 <see langword="null"/> 时使用当前运行环境。</param>
    /// <param name="getEnvironmentVariable">环境变量读取函数；为 <see langword="null"/> 时使用进程环境。</param>
    /// <param name="includeCommonDirectories">是否扫描各平台常见安装目录。</param>
    public SystemJavaRuntimeCandidateProvider(
        OperatingSystemKind? os = null,
        Func<string, string?>? getEnvironmentVariable = null,
        bool includeCommonDirectories = true)
    {
        _osOverride = os;
        _getEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;
        _includeCommonDirectories = includeCommonDirectories;
    }

    /// <inheritdoc />
    public IReadOnlyList<JavaRuntimeCandidate> GetCandidates(string? gameDirectory)
    {
        var os = _osOverride ?? DetectCurrentOperatingSystem();
        if (os is null)
        {
            return [];
        }

        var operatingSystem = os.Value;
        var executableName = JavaRuntimeLayout.GetJavaExecutableFileName(operatingSystem);
        var managedRelativePaths = JavaRuntimeLayout.GetManagedExecutableRelativePaths(operatingSystem);
        var candidates = new List<JavaRuntimeCandidate>();
        var seen = new HashSet<string>(
            operatingSystem == OperatingSystemKind.Windows
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal);

        void Add(string? path, JavaRuntimeSource source)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return;
            }

            if (!File.Exists(fullPath))
            {
                return;
            }

            if (seen.Add(fullPath))
            {
                candidates.Add(new JavaRuntimeCandidate(fullPath, source));
            }
        }

        AddManagedCandidates(gameDirectory, managedRelativePaths, executableName, Add);

        var javaHome = _getEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
        {
            var home = javaHome.Trim().Trim('"');
            if (home.Length > 0)
            {
                Add(Path.Combine(home, "bin", executableName), JavaRuntimeSource.System);
            }
        }

        var pathVariable = _getEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathVariable))
        {
            foreach (var rawEntry in pathVariable.Split(
                         Path.PathSeparator,
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var entry = rawEntry.Trim('"');
                if (entry.Length > 0)
                {
                    Add(Path.Combine(entry, executableName), JavaRuntimeSource.System);
                }
            }
        }

        if (_includeCommonDirectories)
        {
            switch (operatingSystem)
            {
                case OperatingSystemKind.Windows:
                    AddWindowsCandidates(Add, executableName);
                    break;
                case OperatingSystemKind.MacOS:
                    AddMacCandidates(Add, executableName);
                    break;
                case OperatingSystemKind.Linux:
                    AddLinuxCandidates(Add, executableName);
                    break;
            }
        }

        return candidates;
    }

    private void AddManagedCandidates(
        string? gameDirectory,
        IReadOnlyList<string> managedRelativePaths,
        string executableName,
        Action<string?, JavaRuntimeSource> add)
    {
        if (string.IsNullOrWhiteSpace(gameDirectory))
        {
            return;
        }

        string runtimeRoot;
        try
        {
            runtimeRoot = Path.Combine(Path.GetFullPath(gameDirectory), JavaRuntimeLayout.RuntimeFolderName);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return;
        }

        foreach (var directory in TryEnumerateDirectories(runtimeRoot))
        {
            var found = false;
            foreach (var relativePath in managedRelativePaths)
            {
                var candidatePath = Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidatePath))
                {
                    add(candidatePath, JavaRuntimeSource.Managed);
                    found = true;
                }
            }

            if (!found)
            {
                add(TryFindJavaExecutable(directory, executableName), JavaRuntimeSource.Managed);
            }
        }
    }

    private static string? TryFindJavaExecutable(string directory, string executableName)
    {
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
            };
            foreach (var path in Directory.EnumerateFiles(directory, executableName, options))
            {
                return path;
            }
        }
        catch (IOException)
        {
            // 不可访问的托管目录忽略。
        }
        catch (UnauthorizedAccessException)
        {
            // 不可访问的托管目录忽略。
        }

        return null;
    }

    private void AddWindowsCandidates(Action<string?, JavaRuntimeSource> add, string executableName)
    {
        AddWindowsVendorRoots(_getEnvironmentVariable("ProgramFiles"), add, executableName);
        AddWindowsVendorRoots(_getEnvironmentVariable("ProgramFiles(x86)"), add, executableName);

        var localAppData = _getEnvironmentVariable("LOCALAPPDATA");
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            var programs = Path.Combine(localAppData.Trim().Trim('"'), "Programs");
            AddWindowsVendorRoots(programs, add, executableName);
        }
    }

    private static void AddWindowsVendorRoots(
        string? root,
        Action<string?, JavaRuntimeSource> add,
        string executableName)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }

        var baseDirectory = root.Trim().Trim('"');
        if (baseDirectory.Length == 0)
        {
            return;
        }

        foreach (var vendor in WindowsVendors)
        {
            foreach (var distribution in TryEnumerateDirectories(Path.Combine(baseDirectory, vendor)))
            {
                add(Path.Combine(distribution, "bin", executableName), JavaRuntimeSource.System);
            }
        }
    }

    private static void AddMacCandidates(Action<string?, JavaRuntimeSource> add, string executableName)
    {
        foreach (var directory in TryEnumerateDirectories("/Library/Java/JavaVirtualMachines"))
        {
            add(
                Path.Combine(directory, "Contents", "Home", "bin", executableName),
                JavaRuntimeSource.System);
        }

        add(Path.Combine("/usr", "bin", executableName), JavaRuntimeSource.System);
    }

    private static void AddLinuxCandidates(Action<string?, JavaRuntimeSource> add, string executableName)
    {
        foreach (var directory in TryEnumerateDirectories("/usr/lib/jvm"))
        {
            add(Path.Combine(directory, "bin", executableName), JavaRuntimeSource.System);
        }

        add(Path.Combine("/usr", "bin", executableName), JavaRuntimeSource.System);
    }

    private static IReadOnlyList<string> TryEnumerateDirectories(string path)
    {
        try
        {
            return Directory.Exists(path)
                ? Directory.GetDirectories(path)
                : [];
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static OperatingSystemKind? DetectCurrentOperatingSystem()
    {
        if (OperatingSystem.IsWindows())
        {
            return OperatingSystemKind.Windows;
        }

        if (OperatingSystem.IsMacOS())
        {
            return OperatingSystemKind.MacOS;
        }

        if (OperatingSystem.IsLinux())
        {
            return OperatingSystemKind.Linux;
        }

        return null;
    }
}
