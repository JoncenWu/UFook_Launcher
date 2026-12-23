using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class JavaRuntimeInstallServiceTests
{
    private static readonly PlatformInfo WindowsPlatform = new("windows", "x64");
    private static readonly PlatformInfo LinuxPlatform = new("linux", "x64");

    [Fact]
    public async Task EnsureInstalledAsync_ValidZip_InstallsRuntimeAndReportsProgress()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(
            ("jdk-21.0.13-jre/bin/java.exe", "fake-java"),
            ("jdk-21.0.13-jre/release", "JAVA_VERSION=21.0.13"));
        var release = CreateRelease(archive, "OpenJDK21U-jre_x64_windows_hotspot.zip");
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => release };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        Uri? requestedUri = null;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            });
        }));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);
        var reports = new List<JavaRuntimeInstallProgress>();

        var result = await service.EnsureInstalledAsync(21, temp.Root, new InlineProgress(reports.Add));

        var expectedExecutable = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java.exe");
        Assert.Equal(JavaRuntimeSource.Managed, result.Source);
        Assert.Equal(21, result.Version.Major);
        Assert.Equal(Path.GetFullPath(expectedExecutable), result.ExecutablePath);
        Assert.True(File.Exists(result.ExecutablePath));
        Assert.True(File.Exists(Path.Combine(temp.Root, "runtime", "java-21", "release")));
        Assert.Equal(release.ArchiveUrl, requestedUri);
        Assert.Equal(21, source.LastMajorVersion);
        Assert.Equal(WindowsPlatform, source.LastPlatform);
        Assert.Contains(result.ExecutablePath, probe.ProbedPaths);

        Assert.Equal(new JavaRuntimeInstallProgress(0, JavaRuntimeInstallStage.Checking), reports[0]);
        Assert.Contains(reports, static report => report.Stage == JavaRuntimeInstallStage.Resolving && report.Percent == 5);
        Assert.Contains(reports, static report => report.Stage == JavaRuntimeInstallStage.Downloading);
        Assert.Contains(reports, static report => report.Stage == JavaRuntimeInstallStage.Verifying && report.Percent == 85);
        Assert.Contains(reports, static report => report.Stage == JavaRuntimeInstallStage.Extracting && report.Percent == 90);
        Assert.Contains(reports, static report => report.Stage == JavaRuntimeInstallStage.Probing && report.Percent == 95);
        Assert.Equal(new JavaRuntimeInstallProgress(100, JavaRuntimeInstallStage.Completed), reports[^1]);
        Assert.Equal(["java-21"], Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime"))
            .Select(Path.GetFileName));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ExistingValidRuntime_ReusesWithoutSourceOrHttp()
    {
        using var temp = new TempWorkspace();
        var existingExecutable = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(existingExecutable)!);
        await File.WriteAllTextAsync(existingExecutable, "existing");
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => throw new InvalidOperationException("不应查询发行版") };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        var httpRequested = false;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((_, _) =>
        {
            httpRequested = true;
            throw new InvalidOperationException("不应发起 HTTP 请求");
        }));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);
        var reports = new List<JavaRuntimeInstallProgress>();

        var result = await service.EnsureInstalledAsync(21, temp.Root, new InlineProgress(reports.Add));

        Assert.Equal(JavaRuntimeSource.Managed, result.Source);
        Assert.Equal(Path.GetFullPath(existingExecutable), result.ExecutablePath);
        Assert.Equal("existing", await File.ReadAllTextAsync(existingExecutable));
        Assert.Equal(0, source.CallCount);
        Assert.False(httpRequested);
        Assert.Equal(new JavaRuntimeInstallProgress(100, JavaRuntimeInstallStage.Completed), Assert.Single(reports, report => report.Stage == JavaRuntimeInstallStage.Completed));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ExistingWrongMajor_ReinstallsRuntime()
    {
        using var temp = new TempWorkspace();
        var existingExecutable = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(existingExecutable)!);
        await File.WriteAllTextAsync(existingExecutable, "old");
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "new"));
        var release = CreateRelease(archive, "runtime.zip");
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => release };
        var probeCall = 0;
        var probe = new FakeJavaRuntimeProbe
        {
            Handler = _ => JavaVersion.Parse(++probeCall == 1 ? "17.0.9" : "21.0.13"),
        };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var result = await service.EnsureInstalledAsync(21, temp.Root);

        Assert.Equal(21, result.Version.Major);
        Assert.Equal(1, source.CallCount);
        Assert.Equal(2, probe.ProbedPaths.Count);
        Assert.Equal("new", await File.ReadAllTextAsync(existingExecutable));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ExistingBrokenExecutable_ReinstallsRuntime()
    {
        using var temp = new TempWorkspace();
        var existingExecutable = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(existingExecutable)!);
        await File.WriteAllTextAsync(existingExecutable, "broken");
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "new"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probeCall = 0;
        var probe = new FakeJavaRuntimeProbe
        {
            Handler = _ => ++probeCall == 1 ? null : JavaVersion.Parse("21.0.13"),
        };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var result = await service.EnsureInstalledAsync(21, temp.Root);

        Assert.Equal(21, result.Version.Major);
        Assert.Equal("new", await File.ReadAllTextAsync(existingExecutable));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ChecksumMismatch_ThrowsAndCleansUp()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "fake-java"));
        var release = CreateRelease(archive, "runtime.zip", new string('0', 64));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => release };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var exception = await Assert.ThrowsAsync<JavaRuntimeChecksumException>(
            () => service.EnsureInstalledAsync(21, temp.Root));

        Assert.Equal(release.ReleaseName, exception.ReleaseName);
        Assert.Equal(new string('0', 64), exception.ExpectedSha256);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(archive)), exception.ActualSha256);
        Assert.Empty(probe.ProbedPaths);
        Assert.Equal(["runtime"], Directory.GetFileSystemEntries(temp.Root).Select(Path.GetFileName));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
    }

    [Fact]
    public async Task EnsureInstalledAsync_HttpFailure_ThrowsAndLeavesNoTemporaryFiles()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "fake-java"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probe = new FakeJavaRuntimeProbe();
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.EnsureInstalledAsync(21, temp.Root));

        Assert.Equal(HttpStatusCode.InternalServerError, exception.StatusCode);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
        Assert.Empty(probe.ProbedPaths);
    }

    [Fact]
    public async Task EnsureInstalledAsync_NoRelease_ThrowsUnavailableAndDoesNotRequest()
    {
        using var temp = new TempWorkspace();
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => null };
        var probe = new FakeJavaRuntimeProbe();
        var httpRequested = false;
        using var httpClient = new HttpClient(new StubHttpMessageHandler((_, _) =>
        {
            httpRequested = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var exception = await Assert.ThrowsAsync<JavaRuntimeUnavailableException>(
            () => service.EnsureInstalledAsync(25, temp.Root));

        Assert.Equal(25, exception.MajorVersion);
        Assert.Equal("windows", exception.OsName);
        Assert.Equal("x64", exception.Architecture);
        Assert.Contains("Java 25", exception.Message, StringComparison.Ordinal);
        Assert.False(httpRequested);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "runtime", "java-25")));
    }

    [Fact]
    public async Task EnsureInstalledAsync_TarGz_ExtractsAndNormalizesTopDirectory()
    {
        using var temp = new TempWorkspace();
        var archive = CreateTarGzArchive(
            ("jdk-21.0.13-jre/bin/java", "fake-java"),
            ("jdk-21.0.13-jre/lib/modules", "modules"));
        var release = CreateRelease(archive, "OpenJDK21U-jre_x64_linux_hotspot.tar.gz", archiveKind: JavaArchiveKind.TarGz);
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => release };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, LinuxPlatform);

        var result = await service.EnsureInstalledAsync(21, temp.Root);

        var expectedExecutable = Path.Combine(temp.Root, "runtime", "java-21", "bin", "java");
        Assert.Equal(Path.GetFullPath(expectedExecutable), result.ExecutablePath);
        Assert.True(File.Exists(result.ExecutablePath));
        Assert.True(File.Exists(Path.Combine(temp.Root, "runtime", "java-21", "lib", "modules")));
        Assert.Equal(["java-21"], Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime"))
            .Select(Path.GetFileName));
    }

    [Fact]
    public async Task EnsureInstalledAsync_MacBundleLayout_LocatesNestedExecutable()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(
            ("jdk-21.0.13-jre/Contents/Home/bin/java", "fake-java"),
            ("jdk-21.0.13-jre/Contents/Home/release", "JAVA_VERSION=21.0.13"));
        var source = new FakeJavaRuntimeSource
        {
            Handler = (_, _) => CreateRelease(archive, "OpenJDK21U-jre_aarch64_mac_hotspot.zip"),
        };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, new PlatformInfo("osx", "arm64"));

        var result = await service.EnsureInstalledAsync(21, temp.Root);

        var expectedExecutable = Path.Combine(
            temp.Root,
            "runtime",
            "java-21",
            "Contents",
            "Home",
            "bin",
            "java");
        Assert.Equal(Path.GetFullPath(expectedExecutable), result.ExecutablePath);
        Assert.True(File.Exists(result.ExecutablePath));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ArchiveWithoutExecutable_ThrowsAndCleansUp()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("jdk-21.0.13-jre/README.txt", "no executable"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probe = new FakeJavaRuntimeProbe();
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => service.EnsureInstalledAsync(21, temp.Root));

        Assert.Contains("未找到", exception.Message, StringComparison.Ordinal);
        Assert.Empty(probe.ProbedPaths);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsureInstalledAsync_ProbeFailsOrMismatchesMajor_DeletesManagedDirectory(bool wrongMajor)
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "fake-java"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probe = new FakeJavaRuntimeProbe
        {
            Handler = _ => wrongMajor ? JavaVersion.Parse("17.0.9") : null,
        };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => service.EnsureInstalledAsync(21, temp.Root));

        Assert.Contains("Java 21", exception.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "runtime", "java-21")));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
    }

    [Fact]
    public async Task EnsureInstalledAsync_ArchiveWithTraversalEntry_ThrowsAndCleansUp()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("../escaped.txt", "evil"), ("jdk-21.0.13-jre/bin/java.exe", "fake-java"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probe = new FakeJavaRuntimeProbe { Handler = _ => JavaVersion.Parse("21.0.13") };
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archive),
            })));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);

        await Assert.ThrowsAnyAsync<IOException>(() => service.EnsureInstalledAsync(21, temp.Root));

        Assert.False(File.Exists(Path.Combine(temp.Root, "escaped.txt")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "runtime", "java-21")));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
        Assert.Empty(probe.ProbedPaths);
    }

    [Fact]
    public async Task EnsureInstalledAsync_CanceledDuringDownload_ThrowsAndCleansUp()
    {
        using var temp = new TempWorkspace();
        var archive = CreateZipArchive(("jdk-21.0.13-jre/bin/java.exe", "fake-java"));
        var source = new FakeJavaRuntimeSource { Handler = (_, _) => CreateRelease(archive, "runtime.zip") };
        var probe = new FakeJavaRuntimeProbe();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var httpClient = new HttpClient(new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        var service = new JavaRuntimeInstallService(httpClient, source, probe, WindowsPlatform);
        using var cts = new CancellationTokenSource();

        var installTask = service.EnsureInstalledAsync(21, temp.Root, cancellationToken: cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => installTask);
        Assert.True(cts.IsCancellationRequested);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(temp.Root, "runtime")));
        Assert.Empty(probe.ProbedPaths);
    }

    [Fact]
    public async Task EnsureInstalledAsync_InvalidArguments_Throw()
    {
        using var temp = new TempWorkspace();
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            static (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        var service = new JavaRuntimeInstallService(
            httpClient,
            new FakeJavaRuntimeSource(),
            new FakeJavaRuntimeProbe(),
            WindowsPlatform);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.EnsureInstalledAsync(0, temp.Root));
        await Assert.ThrowsAsync<ArgumentException>(() => service.EnsureInstalledAsync(21, "   "));
    }

    private static JavaRuntimeRelease CreateRelease(
        byte[] archive,
        string fileName,
        string? sha256 = null,
        JavaArchiveKind? archiveKind = null) =>
        new(
            21,
            "jdk-21.0.13.1+2",
            new Uri($"https://example.test/{fileName}"),
            sha256 ?? Convert.ToHexStringLower(SHA256.HashData(archive)),
            archive.LongLength,
            fileName,
            archiveKind ?? (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                ? JavaArchiveKind.Zip
                : JavaArchiveKind.TarGz));

    private static byte[] CreateZipArchive(params (string Path, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = archive.CreateEntry(path);
                using var entryStream = entry.Open();
                var bytes = Encoding.UTF8.GetBytes(content);
                entryStream.Write(bytes);
            }
        }

        return stream.ToArray();
    }

    private static byte[] CreateTarGzArchive(params (string Path, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var writer = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = new PaxTarEntry(TarEntryType.RegularFile, path)
                {
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)),
                };
                writer.WriteEntry(entry);
            }
        }

        return stream.ToArray();
    }

    private sealed class InlineProgress(Action<JavaRuntimeInstallProgress> report) : IProgress<JavaRuntimeInstallProgress>
    {
        public void Report(JavaRuntimeInstallProgress value) => report(value);
    }

    private sealed class FakeJavaRuntimeSource : IJavaRuntimeSource
    {
        public Func<int, PlatformInfo, JavaRuntimeRelease?> Handler { get; set; } =
            static (_, _) => null;

        public int CallCount { get; private set; }

        public int? LastMajorVersion { get; private set; }

        public PlatformInfo? LastPlatform { get; private set; }

        public Task<JavaRuntimeRelease?> FindLatestAsync(
            int majorVersion,
            PlatformInfo platform,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastMajorVersion = majorVersion;
            LastPlatform = platform;
            return Task.FromResult(Handler(majorVersion, platform));
        }
    }

    private sealed class FakeJavaRuntimeProbe : IJavaRuntimeProbe
    {
        public Func<string, JavaVersion?> Handler { get; set; } = static _ => null;

        public List<string> ProbedPaths { get; } = [];

        public Task<JavaVersion?> ProbeAsync(string executablePath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProbedPaths.Add(executablePath);
            return Task.FromResult(Handler(executablePath));
        }
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => sendAsync(request, cancellationToken);
    }

    private sealed class TempWorkspace : IDisposable
    {
        public TempWorkspace()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "ufook-java-install-tests-" + Guid.NewGuid().ToString("N"));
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
