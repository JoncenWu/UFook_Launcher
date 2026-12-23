using UFookLauncher.Core.Java;

namespace UFookLauncher.Services;

/// <summary>依次探测候选可执行文件并返回可用 Java 运行时列表。</summary>
public sealed class SystemJavaRuntimeDetector : IJavaRuntimeDetector
{
    private readonly IJavaRuntimeProbe _probe;
    private readonly IJavaRuntimeCandidateProvider _candidateProvider;

    /// <summary>创建检测器。</summary>
    /// <param name="probe">Java 版本探测实现。</param>
    /// <param name="candidateProvider">候选可执行文件提供者。</param>
    public SystemJavaRuntimeDetector(
        IJavaRuntimeProbe probe,
        IJavaRuntimeCandidateProvider candidateProvider)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(candidateProvider);
        _probe = probe;
        _candidateProvider = candidateProvider;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JavaRuntimeInfo>> DetectAsync(
        string? gameDirectory = null,
        CancellationToken cancellationToken = default)
    {
        var runtimes = new List<JavaRuntimeInfo>();
        foreach (var candidate in _candidateProvider.GetCandidates(gameDirectory))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var version = await _probe.ProbeAsync(candidate.ExecutablePath, cancellationToken).ConfigureAwait(false);
            if (version is null)
            {
                continue;
            }

            runtimes.Add(new JavaRuntimeInfo(candidate.ExecutablePath, version, candidate.Source));
        }

        return runtimes;
    }
}
