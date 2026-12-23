using UFookLauncher.Core.Java;

namespace UFookLauncher.Services;

/// <summary>本机 Java 候选可执行文件的发现抽象（便于测试注入）。</summary>
public interface IJavaRuntimeCandidateProvider
{
    /// <summary>收集候选 Java 可执行文件路径及来源。</summary>
    /// <param name="gameDirectory">游戏目录；提供时同时扫描其托管 <c>runtime/</c> 目录。</param>
    /// <returns>按优先级排列的候选列表。</returns>
    IReadOnlyList<JavaRuntimeCandidate> GetCandidates(string? gameDirectory);
}
