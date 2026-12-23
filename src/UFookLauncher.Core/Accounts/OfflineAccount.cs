using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace UFookLauncher.Core.Accounts;

/// <summary>
/// 离线账户规则：用户名合法性校验与 Java 兼容的离线 UUID 派生。
/// </summary>
public static class OfflineAccount
{
    /// <summary>用户名最小长度。</summary>
    public const int MinUsernameLength = 3;

    /// <summary>用户名最大长度。</summary>
    public const int MaxUsernameLength = 16;

    private const string OfflineUuidPrefix = "OfflinePlayer:";

    /// <summary>判断用户名是否为合法的 Minecraft 离线用户名（3–16 位字母、数字或下划线）。</summary>
    /// <param name="username">待校验的用户名。</param>
    /// <returns>合法时返回 <see langword="true"/>。</returns>
    public static bool IsValidUsername([NotNullWhen(true)] string? username)
    {
        if (username is null
            || username.Length < MinUsernameLength
            || username.Length > MaxUsernameLength)
        {
            return false;
        }

        foreach (var character in username)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 按 Java <c>UUID.nameUUIDFromBytes("OfflinePlayer:" + username)</c> 的规则派生离线 UUID：
    /// UTF-8 编码后取 MD5，写入版本 3 与 RFC 4122 变体位。
    /// </summary>
    /// <param name="username">离线用户名。</param>
    /// <returns>带连字符的小写 UUID。</returns>
    /// <exception cref="ArgumentException"><paramref name="username"/> 为空白时抛出。</exception>
    public static string ComputeOfflineUuid(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new ArgumentException("用户名不能为空。", nameof(username));
        }

        var hash = MD5.HashData(Encoding.UTF8.GetBytes(OfflineUuidPrefix + username));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);

        var hex = Convert.ToHexStringLower(hash);
        return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
    }

    /// <summary>校验离线用户名并创建对应的玩家档案。</summary>
    /// <param name="username">离线用户名。</param>
    /// <returns>带离线 UUID 的玩家档案。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="username"/> 为 <see langword="null"/> 时抛出。</exception>
    /// <exception cref="ArgumentException"><paramref name="username"/> 不满足离线用户名规则时抛出。</exception>
    public static PlayerProfile CreateProfile(string username)
    {
        ArgumentNullException.ThrowIfNull(username);
        if (!IsValidUsername(username))
        {
            throw new ArgumentException(
                $"离线用户名必须为 {MinUsernameLength}-{MaxUsernameLength} 位字母、数字或下划线。",
                nameof(username));
        }

        return new PlayerProfile(ComputeOfflineUuid(username), username);
    }
}
