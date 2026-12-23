using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UFookLauncher.Core.Accounts;

/// <summary>
/// 账户会话 JSON 协议（带版本号）的序列化与严格解析，不执行文件或网络访问。
/// </summary>
public static class AccountSessionJson
{
    /// <summary>当前会话 JSON 版本。</summary>
    public const int CurrentVersion = 1;

    /// <summary>将会话序列化为可持久化的 JSON 文本。</summary>
    /// <param name="session">账户会话。</param>
    /// <returns>带缩进的 JSON 文本。</returns>
    public static string Serialize(AccountSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var dto = new AccountSessionDto
        {
            Version = CurrentVersion,
            Kind = session.Kind == AccountKind.Microsoft ? "microsoft" : "offline",
            Profile = new PlayerProfileDto
            {
                Id = session.Profile.Id,
                Name = session.Profile.Name,
            },
            RefreshToken = session.RefreshToken,
            MinecraftAccessToken = session.MinecraftAccessToken,
            MinecraftAccessTokenExpiresAt = session.MinecraftAccessTokenExpiresAt?.ToString("O", CultureInfo.InvariantCulture),
        };

        return JsonSerializer.Serialize(dto, AccountSessionJsonContext.Default.AccountSessionDto);
    }

    /// <summary>解析账户会话 JSON 文本。</summary>
    /// <param name="json">JSON 文本。</param>
    /// <returns>解析得到的账户会话。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON、缺少必需字段、字段类型不符、版本不支持或违反会话不变量时抛出。
    /// </exception>
    public static AccountSession Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("账户会话内容为空。");
        }

        AccountSessionDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, AccountSessionJsonContext.Default.AccountSessionDto);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"账户会话不是有效的 JSON 或字段类型不匹配：{ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new FormatException("账户会话内容为空。");
        }

        if (dto.Version is null)
        {
            throw new FormatException("账户会话缺少 version 字段。");
        }

        if (dto.Version != CurrentVersion)
        {
            throw new FormatException(
                $"不支持的账户会话版本：{dto.Version}（当前仅支持 {CurrentVersion}）。");
        }

        var kind = ParseKind(dto.Kind);
        var profile = ParseProfile(dto.Profile);

        if (kind == AccountKind.Offline)
        {
            if (dto.RefreshToken is not null
                || dto.MinecraftAccessToken is not null
                || dto.MinecraftAccessTokenExpiresAt is not null)
            {
                throw new FormatException("离线账户会话不能包含令牌字段。");
            }

            return AccountSession.CreateOffline(profile);
        }

        if (string.IsNullOrWhiteSpace(dto.RefreshToken))
        {
            throw new FormatException("Microsoft 账户会话缺少 refreshToken 字段。");
        }

        if (dto.MinecraftAccessToken is null && dto.MinecraftAccessTokenExpiresAt is null)
        {
            return new AccountSession(AccountKind.Microsoft, profile, dto.RefreshToken);
        }

        if (dto.MinecraftAccessToken is null || dto.MinecraftAccessTokenExpiresAt is null)
        {
            throw new FormatException(
                "字段 minecraftAccessToken 与 minecraftAccessTokenExpiresAt 必须同时提供或同时省略。");
        }

        if (string.IsNullOrWhiteSpace(dto.MinecraftAccessToken))
        {
            throw new FormatException("字段 minecraftAccessToken 不能为空。");
        }

        if (!DateTimeOffset.TryParse(
                dto.MinecraftAccessTokenExpiresAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var expiresAt))
        {
            throw new FormatException(
                $"字段 minecraftAccessTokenExpiresAt 不是有效的时间：'{dto.MinecraftAccessTokenExpiresAt}'。");
        }

        return new AccountSession(
            AccountKind.Microsoft,
            profile,
            dto.RefreshToken,
            dto.MinecraftAccessToken,
            expiresAt);
    }

    private static AccountKind ParseKind(string? kind)
    {
        if (string.IsNullOrWhiteSpace(kind))
        {
            throw new FormatException("字段 kind 缺失或为空。");
        }

        return kind switch
        {
            "offline" => AccountKind.Offline,
            "microsoft" => AccountKind.Microsoft,
            _ => throw new FormatException($"未知的账户类型：'{kind}'。"),
        };
    }

    private static PlayerProfile ParseProfile(PlayerProfileDto? dto)
    {
        if (dto is null)
        {
            throw new FormatException("账户会话缺少 profile 字段。");
        }

        if (string.IsNullOrWhiteSpace(dto.Id))
        {
            throw new FormatException("字段 profile.id 缺失或为空。");
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new FormatException("字段 profile.name 缺失或为空。");
        }

        if (!Guid.TryParse(dto.Id, out var guid))
        {
            throw new FormatException($"字段 profile.id 不是有效的 UUID：'{dto.Id}'。");
        }

        return new PlayerProfile(guid.ToString("D"), dto.Name);
    }
}

internal sealed class AccountSessionDto
{
    [JsonPropertyName("version")]
    public int? Version { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("profile")]
    public PlayerProfileDto? Profile { get; set; }

    [JsonPropertyName("refreshToken")]
    public string? RefreshToken { get; set; }

    [JsonPropertyName("minecraftAccessToken")]
    public string? MinecraftAccessToken { get; set; }

    [JsonPropertyName("minecraftAccessTokenExpiresAt")]
    public string? MinecraftAccessTokenExpiresAt { get; set; }
}

internal sealed class PlayerProfileDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AccountSessionDto))]
internal partial class AccountSessionJsonContext : JsonSerializerContext
{
}
