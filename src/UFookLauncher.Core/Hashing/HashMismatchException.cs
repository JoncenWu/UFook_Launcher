namespace UFookLauncher.Core.Hashing;

/// <summary>文件内容与期望的 SHA-1 不一致时抛出的异常。</summary>
public sealed class HashMismatchException : Exception
{
    /// <summary>创建校验失败异常。</summary>
    /// <param name="relativePath">校验失败文件相对于游戏目录的路径。</param>
    /// <param name="expectedSha1">期望的 SHA-1 摘要。</param>
    /// <param name="actualSha1">实际计算得到的 SHA-1 摘要。</param>
    public HashMismatchException(string relativePath, string expectedSha1, string actualSha1)
        : base($"文件 {relativePath} 的 SHA-1 校验失败（期望 {expectedSha1}，实际 {actualSha1}）。")
    {
        RelativePath = relativePath;
        ExpectedSha1 = expectedSha1;
        ActualSha1 = actualSha1;
    }

    /// <summary>校验失败文件相对于游戏目录的路径。</summary>
    public string RelativePath { get; }

    /// <summary>期望的 SHA-1 摘要。</summary>
    public string ExpectedSha1 { get; }

    /// <summary>实际计算得到的 SHA-1 摘要。</summary>
    public string ActualSha1 { get; }
}
