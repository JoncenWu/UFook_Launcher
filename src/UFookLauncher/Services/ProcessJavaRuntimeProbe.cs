using System.ComponentModel;
using System.Diagnostics;
using UFookLauncher.Core.Java;

namespace UFookLauncher.Services;

/// <summary>通过启动 <c>java -version</c> 进程探测 Java 版本。</summary>
public sealed class ProcessJavaRuntimeProbe : IJavaRuntimeProbe
{
    /// <summary>默认探测超时时间。</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _timeout;

    /// <summary>创建探测器。</summary>
    /// <param name="timeout">单次探测超时；为 <see langword="null"/> 时使用 5 秒。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> 不为正数时抛出。</exception>
    public ProcessJavaRuntimeProbe(TimeSpan? timeout = null)
    {
        _timeout = timeout ?? DefaultTimeout;
        if (_timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), _timeout, "探测超时必须大于 0。");
        }
    }

    /// <inheritdoc />
    public async Task<JavaVersion?> ProbeAsync(
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return null;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-version");

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return null;
            }
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            return JavaVersionOutputParser.TryParse($"{stdout}\n{stderr}", out var version) ? version : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw;
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            return null;
        }
    }

    private static void TryKill(Process process)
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
            // 进程已退出。
        }
        catch (Win32Exception)
        {
            // 进程已退出或无法终止。
        }
        catch (NotSupportedException)
        {
            // 平台不支持终止进程树。
        }
    }
}
