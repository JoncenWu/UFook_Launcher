using System.Text.Json;
using System.Text.Json.Serialization;

namespace UFookLauncher.Core.Configuration;

/// <summary>
/// 启动器配置 JSON 协议（带版本号）的序列化与严格解析，不执行文件或网络访问。
/// </summary>
public static class LauncherConfigJson
{
    /// <summary>当前配置 JSON 版本。</summary>
    public const int CurrentVersion = 1;

    /// <summary>将配置序列化为可持久化的 JSON 文本。</summary>
    /// <param name="config">启动器配置。</param>
    /// <returns>带缩进的 JSON 文本。</returns>
    public static string Serialize(LauncherConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var dto = new LauncherConfigDto
        {
            Version = CurrentVersion,
            GameDirectory = config.GameDirectory,
        };

        return JsonSerializer.Serialize(dto, LauncherConfigJsonContext.Default.LauncherConfigDto);
    }

    /// <summary>解析启动器配置 JSON 文本。</summary>
    /// <param name="json">JSON 文本。</param>
    /// <returns>解析得到的启动器配置。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON、缺少必需字段、字段类型不符、版本不支持或游戏目录不是绝对路径时抛出。
    /// </exception>
    public static LauncherConfig Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("启动器配置内容为空。");
        }

        LauncherConfigDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, LauncherConfigJsonContext.Default.LauncherConfigDto);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"启动器配置不是有效的 JSON 或字段类型不匹配：{ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new FormatException("启动器配置内容为空。");
        }

        if (dto.Version is null)
        {
            throw new FormatException("启动器配置缺少 version 字段。");
        }

        if (dto.Version != CurrentVersion)
        {
            throw new FormatException(
                $"不支持的启动器配置版本：{dto.Version}（当前仅支持 {CurrentVersion}）。");
        }

        if (string.IsNullOrWhiteSpace(dto.GameDirectory))
        {
            throw new FormatException("字段 gameDirectory 缺失或为空。");
        }

        if (!GameDirectoryPath.TryNormalize(dto.GameDirectory, out var gameDirectory, out var error))
        {
            throw new FormatException($"字段 gameDirectory 无效：{error}");
        }

        return new LauncherConfig(gameDirectory);
    }
}

internal sealed class LauncherConfigDto
{
    [JsonPropertyName("version")]
    public int? Version { get; set; }

    [JsonPropertyName("gameDirectory")]
    public string? GameDirectory { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(LauncherConfigDto))]
internal partial class LauncherConfigJsonContext : JsonSerializerContext
{
}
