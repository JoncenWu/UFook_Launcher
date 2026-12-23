using UFookLauncher.Core.Java;
using UFookLauncher.Core.Paths;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class SystemJavaRuntimeDetectorTests
{
    [Fact]
    public void CandidateProvider_ScansManagedRuntimeUnderGameDirectory()
    {
        using var temp = new TempWorkspace();
        var executablePath = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java");
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        File.WriteAllText(executablePath, string.Empty);
        var provider = new SystemJavaRuntimeCandidateProvider(
            OperatingSystemKind.Linux,
            static _ => null,
            includeCommonDirectories: false);

        var candidates = provider.GetCandidates(temp.Root);

        var candidate = Assert.Single(candidates);
        Assert.Equal(Path.GetFullPath(executablePath), candidate.ExecutablePath);
        Assert.Equal(JavaRuntimeSource.Managed, candidate.Source);
    }

    [Fact]
    public void CandidateProvider_ScansMacBundleLayoutInManagedRuntime()
    {
        using var temp = new TempWorkspace();
        var executablePath = Path.Combine(
            temp.Root,
            "runtime",
            "java-17",
            "Contents",
            "Home",
            "bin",
            "java");
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        File.WriteAllText(executablePath, string.Empty);
        var provider = new SystemJavaRuntimeCandidateProvider(
            OperatingSystemKind.MacOS,
            static _ => null,
            includeCommonDirectories: false);

        var candidates = provider.GetCandidates(temp.Root);

        var candidate = Assert.Single(candidates);
        Assert.Equal(Path.GetFullPath(executablePath), candidate.ExecutablePath);
        Assert.Equal(JavaRuntimeSource.Managed, candidate.Source);
    }

    [Fact]
    public void CandidateProvider_OrdersManagedThenJavaHomeThenDeduplicatedPath()
    {
        using var temp = new TempWorkspace();
        var managed = CreateFile(temp.Root, "runtime", "java-21", "bin", "java");
        var javaHome = CreateFile(temp.Root, "jdk-home", "bin", "java");
        var pathOne = CreateFile(temp.Root, "path-one", "java");
        var pathTwo = CreateFile(temp.Root, "path-two", "java");
        var missing = Path.Combine(temp.Root, "missing");
        var environment = new Dictionary<string, string?>
        {
            ["JAVA_HOME"] = Path.GetDirectoryName(Path.GetDirectoryName(javaHome))!,
            ["PATH"] = string.Join(
                Path.PathSeparator,
                Path.GetDirectoryName(pathOne)!,
                $"\"{Path.GetDirectoryName(pathOne)!}\"",
                missing,
                $" \"{Path.GetDirectoryName(pathTwo)!}\" "),
        };
        var provider = new SystemJavaRuntimeCandidateProvider(
            OperatingSystemKind.Linux,
            key => environment.GetValueOrDefault(key),
            includeCommonDirectories: false);

        var candidates = provider.GetCandidates(temp.Root);

        Assert.Equal(
            [
                (Path.GetFullPath(managed), JavaRuntimeSource.Managed),
                (Path.GetFullPath(javaHome), JavaRuntimeSource.System),
                (Path.GetFullPath(pathOne), JavaRuntimeSource.System),
                (Path.GetFullPath(pathTwo), JavaRuntimeSource.System),
            ],
            candidates.Select(static candidate => (candidate.ExecutablePath, candidate.Source)));
    }

    [Fact]
    public void CandidateProvider_MissingFilesAndMissingGameDirectory_ReturnsEmpty()
    {
        using var temp = new TempWorkspace();
        var environment = new Dictionary<string, string?>
        {
            ["JAVA_HOME"] = Path.Combine(temp.Root, "missing-home"),
            ["PATH"] = Path.Combine(temp.Root, "missing-bin"),
        };
        var provider = new SystemJavaRuntimeCandidateProvider(
            OperatingSystemKind.Linux,
            key => environment.GetValueOrDefault(key),
            includeCommonDirectories: false);

        Assert.Empty(provider.GetCandidates(Path.Combine(temp.Root, "missing-game")));
        Assert.Empty(provider.GetCandidates(null));
    }

    [Fact]
    public async Task DetectAsync_ProbesCandidatesAndKeepsAvailableRuntimes()
    {
        var candidates = new JavaRuntimeCandidateProviderStub(
        [
            new JavaRuntimeCandidate("/java/17/bin/java", JavaRuntimeSource.System),
            new JavaRuntimeCandidate("/java/broken/bin/java", JavaRuntimeSource.System),
            new JavaRuntimeCandidate("/game/runtime/java-21/bin/java", JavaRuntimeSource.Managed),
        ]);
        var probe = new JavaRuntimeProbeStub(path => path switch
        {
            "/java/17/bin/java" => JavaVersion.Parse("17.0.9"),
            "/game/runtime/java-21/bin/java" => JavaVersion.Parse("21.0.13"),
            _ => null,
        });
        var detector = new SystemJavaRuntimeDetector(probe, candidates);

        var runtimes = await detector.DetectAsync("/game");

        Assert.Equal("/game", candidates.LastGameDirectory);
        Assert.Equal(["/java/17/bin/java", "/java/broken/bin/java", "/game/runtime/java-21/bin/java"], probe.ProbedPaths);
        Assert.Equal(2, runtimes.Count);
        Assert.Equal("17.0.9", runtimes[0].Version.DisplayVersion);
        Assert.Equal(JavaRuntimeSource.System, runtimes[0].Source);
        Assert.Equal("21.0.13", runtimes[1].Version.DisplayVersion);
        Assert.Equal(JavaRuntimeSource.Managed, runtimes[1].Source);
    }

    [Fact]
    public async Task DetectAsync_Canceled_ThrowsWithoutProbing()
    {
        var candidates = new JavaRuntimeCandidateProviderStub(
            [new JavaRuntimeCandidate("/java/17/bin/java", JavaRuntimeSource.System)]);
        var probe = new JavaRuntimeProbeStub(static _ => JavaVersion.Parse("17.0.9"));
        var detector = new SystemJavaRuntimeDetector(probe, candidates);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => detector.DetectAsync(null, cts.Token));

        Assert.Empty(probe.ProbedPaths);
    }

    [Fact]
    public async Task ProcessProbe_MissingExecutable_ReturnsNull()
    {
        var probe = new ProcessJavaRuntimeProbe();

        var result = await probe.ProbeAsync(Path.Combine(Path.GetTempPath(), "ufook-missing-java", "java"));

        Assert.Null(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ProcessProbe_InvalidTimeout_ThrowsArgumentOutOfRangeException(int milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ProcessJavaRuntimeProbe(TimeSpan.FromMilliseconds(milliseconds)));
    }

    private static string CreateFile(string root, params string[] segments)
    {
        var path = Path.Combine([root, .. segments]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    private sealed class JavaRuntimeCandidateProviderStub(IReadOnlyList<JavaRuntimeCandidate> candidates)
        : IJavaRuntimeCandidateProvider
    {
        public string? LastGameDirectory { get; private set; }

        public IReadOnlyList<JavaRuntimeCandidate> GetCandidates(string? gameDirectory)
        {
            LastGameDirectory = gameDirectory;
            return candidates;
        }
    }

    private sealed class JavaRuntimeProbeStub(Func<string, JavaVersion?> handler) : IJavaRuntimeProbe
    {
        public List<string> ProbedPaths { get; } = [];

        public Task<JavaVersion?> ProbeAsync(string executablePath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProbedPaths.Add(executablePath);
            return Task.FromResult(handler(executablePath));
        }
    }

    private sealed class TempWorkspace : IDisposable
    {
        public TempWorkspace()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "ufook-java-detect-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }
            }
            catch (IOException)
            {
                // 清理失败不影响测试结果。
            }
            catch (UnauthorizedAccessException)
            {
                // 清理失败不影响测试结果。
            }
        }
    }
}
