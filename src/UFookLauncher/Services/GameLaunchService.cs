using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using UFookLauncher.Core.Launch;

namespace UFookLauncher.Services;

/// <summary>
/// 准备原生库并启动 Minecraft Java 进程：校验必需文件存在、重定向 stdout / stderr 转发日志，
/// 等待进程退出并返回退出码；取消时终止整个进程树。
/// </summary>
public sealed class GameLaunchService : IGameLauncher
{
    private readonly NativeLibraryExtractor _nativeLibraryExtractor;

    /// <summary>创建游戏启动服务。</summary>
    /// <param name="nativeLibraryExtractor">原生库解压器；为 <see langword="null"/> 时使用默认实现。</param>
    public GameLaunchService(NativeLibraryExtractor? nativeLibraryExtractor = null)
    {
        _nativeLibraryExtractor = nativeLibraryExtractor ?? new NativeLibraryExtractor();
    }

    /// <inheritdoc />
    public async Task<GameLaunchResult> LaunchAsync(
        GameLaunchPlan plan,
        IProgress<string>? logProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(plan.JavaExecutablePath))
        {
            throw new FileNotFoundException(
                $"找不到 Java 可执行文件：{plan.JavaExecutablePath}。请重新检测并匹配 Java 运行时。",
                plan.JavaExecutablePath);
        }

        foreach (var requiredFile in EnumerateRequiredFiles(plan))
        {
            if (!File.Exists(requiredFile))
            {
                throw new FileNotFoundException(
                    $"缺少游戏文件：{requiredFile}。请先点击“下载并校验版本”。",
                    requiredFile);
            }
        }

        Directory.CreateDirectory(plan.WorkingDirectory);
        _nativeLibraryExtractor.Extract(plan.NativesDirectory, plan.NativeArchives);

        var startInfo = new ProcessStartInfo
        {
            FileName = plan.JavaExecutablePath,
            WorkingDirectory = plan.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in plan.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("无法启动 Java 游戏进程。");
            }
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException($"无法启动游戏进程：{ex.Message}", ex);
        }

        var logGate = new object();
        var stdoutTask = PumpAsync(process.StandardOutput, logProgress, logGate);
        var stderrTask = PumpAsync(process.StandardError, logProgress, logGate);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            await Task.WhenAll(stdoutTask, stderrTask);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryKillProcessTree(process);
            await WaitForExitQuietlyAsync(process);
            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (Exception)
            {
                // 终止进程后读取任务可能被中断，忽略清理异常并继续传播取消。
            }

            throw;
        }

        return new GameLaunchResult(process.ExitCode);
    }

    private static IEnumerable<string> EnumerateRequiredFiles(GameLaunchPlan plan)
    {
        foreach (var path in plan.ClasspathEntries)
        {
            yield return path;
        }

        if (!string.IsNullOrWhiteSpace(plan.AssetIndexPath))
        {
            yield return plan.AssetIndexPath;
        }

        if (plan.LogConfigPath is { Length: > 0 } logConfigPath)
        {
            yield return logConfigPath;
        }

        foreach (var archive in plan.NativeArchives)
        {
            yield return archive.ArchivePath;
        }
    }

    private static async Task PumpAsync(StreamReader reader, IProgress<string>? logProgress, object logGate)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (logProgress is null)
            {
                continue;
            }

            lock (logGate)
            {
                logProgress.Report(line);
            }
        }
    }

    private static void TryKillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // 进程可能已退出。
        }
        catch (Win32Exception)
        {
            // 无权终止时等待进程自然退出。
        }
    }

    private static async Task WaitForExitQuietlyAsync(Process process)
    {
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            // 已经尽力终止进程，不再阻塞取消流程。
        }
        catch (InvalidOperationException)
        {
            // 进程已退出。
        }
    }
}
