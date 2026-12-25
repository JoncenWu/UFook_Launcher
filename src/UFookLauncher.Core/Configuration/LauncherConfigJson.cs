using System.Text.Json;
using System.Text.Json.Serialization;
using UFookLauncher.Core.Launch;

namespace UFookLauncher.Core.Configuration;

/// <summary>
/// 启动器配置 JSON 协议（带版本号）的序列化与严格解析，不执行文件或网络访问。
/// 当前写入版本 2（游戏目录与启动设置）；解析兼容版本 1（仅游戏目录，启动设置取默认值）。
/// </summary>
public static class LauncherConfigJson
{
    /// <summary>当前配置 JSON 版本。</summary>
    public const int CurrentVersion = 2;

    /// <summary>仍兼容读取的历史配置 JSON 版本。</summary>
    public const int LegacyVersion = 1;

    /// <summary>将配置序列化为可持久化的 JSON 文本。</summary>
    /// <param name="config">启动器配置。</param>
    /// <returns>带缩进的 JSON 文本；未设置的启动设置字段省略。</returns>
    public static string Serialize(LauncherConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var settings = config.LaunchSettings;
        var dto = new LauncherConfigDto
        {
            Version = CurrentVersion,
            GameDirectory = config.GameDirectory,
            MinimumMemoryMegabytes = settings.MinimumMemoryMegabytes,
            MaximumMemoryMegabytes = settings.MaximumMemoryMegabytes,
            ExtraJvmArguments = settings.ExtraJvmArguments.Length == 0 ? null : settings.ExtraJvmArguments,
            ExtraGameArguments = settings.ExtraGameArguments.Length == 0 ? null : settings.ExtraGameArguments,
        };

        return JsonSerializer.Serialize(dto, LauncherConfigJsonContext.Default.LauncherConfigDto);
    }

    /// <summary>解析启动器配置 JSON 文本。</summary>
    /// <param name="json">JSON 文本。</param>
    /// <returns>解析得到的启动器配置。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON、缺少必需字段、字段类型不符、版本不支持、游戏目录不是绝对路径
    /// 或启动设置无效时抛出。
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

        var version = dto.Version.Value;
        if (version is not (LegacyVersion or CurrentVersion))
        {
            throw new FormatException(
                $"不支持的启动器配置版本：{version}（支持 {LegacyVersion} 和 {CurrentVersion}）。");
        }

        if (string.IsNullOrWhiteSpace(dto.GameDirectory))
        {
            throw new FormatException("字段 gameDirectory 缺失或为空。");
        }

        if (!GameDirectoryPath.TryNormalize(dto.GameDirectory, out var gameDirectory, out var error))
        {
            throw new FormatException($"字段 gameDirectory 无效：{error}");
        }

        if (version == LegacyVersion)
        {
            return new LauncherConfig(gameDirectory);
        }

        GameLaunchSettings launchSettings;
        try
        {
            launchSettings = new GameLaunchSettings(
                dto.MinimumMemoryMegabytes,
                dto.MaximumMemoryMegabytes,
                dto.ExtraJvmArguments,
                dto.ExtraGameArguments);
        }
        catch (ArgumentException ex)
        {
            throw new FormatException($"启动设置无效：{ex.Message}", ex);
        }

        return new LauncherConfig(gameDirectory, launchSettings);
    }
}

internal sealed class LauncherConfigDto
{
    [JsonPropertyName("version")]
    public int? Version { get; set; }

    [JsonPropertyName("gameDirectory")]
    public string? GameDirectory { get; set; }

    [JsonPropertyName("minimumMemoryMegabytes")]
    public int? MinimumMemoryMegabytes { get; set; }

    [JsonPropertyName("maximumMemoryMegabytes")]
    public int? MaximumMemoryMegabytes { get; set; }

    [JsonPropertyName("extraJvmArguments")]
    public string? ExtraJvmArguments { get; set; }

    [JsonPropertyName("extraGameArguments")]
    public string? ExtraGameArguments { get; set; }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LauncherConfigDto))]
internal partial class LauncherConfigJsonContext : JsonSerializerContext
{
}
