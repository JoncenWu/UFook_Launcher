using System.Security.Cryptography;

namespace UFookLauncher.Core.Hashing;

/// <summary>SHA-1 哈希计算与比较工具。</summary>
public static class Sha1Hash
{
    /// <summary>SHA-1 十六进制字符串的长度。</summary>
    public const int HexLength = 40;

    /// <summary>计算字节序列的 SHA-1，返回小写十六进制字符串。</summary>
    /// <param name="data">待计算的数据。</param>
    public static string Compute(ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(SHA1.HashData(data));

    /// <summary>计算流中剩余内容的 SHA-1，返回小写十六进制字符串。</summary>
    /// <param name="stream">可读流；从当前位置读取到末尾。</param>
    public static string Compute(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Convert.ToHexStringLower(SHA1.HashData(stream));
    }

    /// <summary>异步计算流中剩余内容的 SHA-1，返回小写十六进制字符串。</summary>
    /// <param name="stream">可读流；从当前位置读取到末尾。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public static async ValueTask<string> ComputeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var hash = await SHA1.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>忽略大小写比较两个 SHA-1 十六进制字符串是否相等。</summary>
    /// <param name="expected">期望的哈希。</param>
    /// <param name="actual">实际的哈希。</param>
    public static bool Matches(string expected, string actual) =>
        string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);

    /// <summary>判断字符串是否为 40 位十六进制 SHA-1 摘要。</summary>
    /// <param name="sha1">待检查的字符串。</param>
    public static bool IsValidHex(string? sha1)
    {
        if (sha1 is not { Length: HexLength })
        {
            return false;
        }

        foreach (var c in sha1)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }
}
