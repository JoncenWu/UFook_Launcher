using UFookLauncher.Core.Launch;
using UFookLauncher.Services;
using Xunit;

namespace UFookLauncher.Tests.Services;

public class GameLaunchServiceTests
{
    [Fact]
    public async Task LaunchAsync_MissingJavaExecutable_ThrowsFileNotFoundException()
    {
        using var temp = new TempDirectory();
        var plan = CreatePlan(
            Path.Combine(temp.Root, "missing-java.exe"),
            temp.Root,
            ["-version"]);

        var ex = await Assert.ThrowsAsync<FileNotFoundException>(
            () => new GameLaunchService().LaunchAsync(plan));

        Assert.Contains("找不到 Java 可执行文件", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchAsync_MissingRequiredGameFile_ThrowsFileNotFoundException()
    {
        using var temp = new TempDirectory();
        var fakeJava = Path.Combine(temp.Root, "java");
        await File.WriteAllTextAsync(fakeJava, "not-executed");
        var missingJar = Path.Combine(temp.Root, "libraries", "missing.jar");
        var plan = new GameLaunchPlan(
            fakeJava,
            temp.Root,
            Path.Combine(temp.Root, "natives"),
            Path.Combine(temp.Root, "assets", "indexes", "19.json"),
            null,
            [missingJar],
            ["-version"],
            []);

        var ex = await Assert.ThrowsAsync<FileNotFoundException>(
            () => new GameLaunchService().LaunchAsync(plan));

        Assert.Contains("缺少游戏文件", ex.Message, StringComparison.Ordinal);
        Assert.Contains(missingJar, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LaunchAsync_RealProcess_ForwardsStdoutAndStderrAndReturnsExitCode()
    {
        using var temp = new TempDirectory();
        var (executable, arguments) = ExitCommand(7, "out-line", "err-line");
        var plan = CreatePlan(executable, temp.Root, arguments);
        var logs = new List<string>();
        var progress = new CollectingProgress(logs.Add);

        var result = await new GameLaunchService().LaunchAsync(plan, progress);

        Assert.Equal(7, result.ExitCode);
        Assert.Contains(logs, line => line.Contains("out-line", StringComparison.Ordinal));
        Assert.Contains(logs, line => line.Contains("err-line", StringComparison.Ordinal));
        Assert.True(Directory.Exists(plan.NativesDirectory));
    }

    [Fact]
    public async Task LaunchAsync_CanceledToken_ThrowsBeforeStarting()
    {
        using var temp = new TempDirectory();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var plan = CreatePlan(Path.Combine(temp.Root, "missing-java.exe"), temp.Root, []);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GameLaunchService().LaunchAsync(plan, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task LaunchAsync_Cancel_KillsProcessAndThrowsOperationCanceledException()
    {
        using var temp = new TempDirectory();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (executable, arguments) = LongRunningCommand("started");
        var plan = CreatePlan(executable, temp.Root, arguments);
        using var cts = new CancellationTokenSource();
        var progress = new CollectingProgress(line =>
        {
            if (line.Contains("started", StringComparison.Ordinal))
            {
                started.TrySetResult();
            }
        });

        var launchTask = new GameLaunchService().LaunchAsync(plan, progress, cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => launchTask.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private static GameLaunchPlan CreatePlan(string executable, string workingDirectory, IReadOnlyList<string> arguments) =>
        new(
            executable,
            workingDirectory,
            Path.Combine(workingDirectory, "natives"),
            string.Empty,
            null,
            [],
            arguments,
            []);

    private static (string Executable, string[] Arguments) ExitCommand(int exitCode, string stdout, string stderr)
    {
        if (OperatingSystem.IsWindows())
        {
            var command = $"echo {stdout} & echo {stderr} 1>&2 & exit /b {exitCode}";
            return (Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", ["/d", "/c", command]);
        }

        var script = $"printf '{stdout}\\n'; printf '{stderr}\\n' >&2; exit {exitCode}";
        return ("/bin/sh", ["-c", script]);
    }

    private static (string Executable, string[] Arguments) LongRunningCommand(string marker)
    {
        if (OperatingSystem.IsWindows())
        {
            return (
                Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
                ["/d", "/c", $"echo {marker} & ping -n 30 127.0.0.1 >nul"]);
        }

        return ("/bin/sh", ["-c", $"echo {marker}; exec sleep 30"]);
    }

    private sealed class CollectingProgress(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Root = Path.Combine(Path.GetTempPath(), $"ufook-launch-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
