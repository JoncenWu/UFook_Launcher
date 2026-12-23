using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UFookLauncher.Core.Minecraft;

/// <summary>
/// 解析 Minecraft 版本清单（<c>version_manifest_v2.json</c>）的纯函数入口。
/// 不执行网络、文件或环境访问，便于离线测试。
/// </summary>
public static class VersionManifestParser
{
    /// <summary>解析版本清单 JSON 文本。</summary>
    /// <param name="json">版本清单 JSON 文本。</param>
    /// <returns>解析得到的版本清单。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON，或缺失必需字段、字段格式不合法时抛出。
    /// </exception>
    public static VersionManifest Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("版本清单内容为空。");
        }

        VersionManifestDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, VersionManifestJsonContext.Default.VersionManifestDto);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"版本清单不是有效的 JSON 或字段类型不匹配：{ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new FormatException("版本清单内容为空。");
        }

        var latestDto = dto.Latest ?? throw new FormatException("版本清单缺少 latest 字段。");
        var latest = new VersionManifestLatest(
            RequireNonEmpty(latestDto.Release, "latest.release"),
            RequireNonEmpty(latestDto.Snapshot, "latest.snapshot"));

        if (dto.Versions is null)
        {
            throw new FormatException("版本清单缺少 versions 字段。");
        }

        var versions = new List<VersionEntry>(dto.Versions.Count);
        for (var i = 0; i < dto.Versions.Count; i++)
        {
            var item = dto.Versions[i] ?? throw new FormatException(MissingItemMessage(i));
            versions.Add(ParseEntry(item, i));
        }

        return new VersionManifest(latest, versions);
    }

    private static VersionEntry ParseEntry(VersionEntryDto dto, int index)
    {
        var id = RequireNonEmpty(dto.Id, $"versions[{index}].id");
        var type = RequireNonEmpty(dto.Type, $"versions[{index}].type");

        var urlText = RequireNonEmpty(dto.Url, $"versions[{index}].url");
        if (!Uri.TryCreate(urlText, UriKind.Absolute, out var url))
        {
            throw new FormatException($"versions[{index}].url 不是有效的绝对地址：'{urlText}'。");
        }

        var releaseTime = ParseTimestamp(dto.ReleaseTime, $"versions[{index}].releaseTime");
        var time = ParseTimestamp(dto.Time, $"versions[{index}].time");
        var sha1 = RequireNonEmpty(dto.Sha1, $"versions[{index}].sha1");

        return new VersionEntry(id, type, url, releaseTime, time, sha1);
    }

    private static DateTimeOffset ParseTimestamp(string? text, string field)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            throw new FormatException($"字段 {field} 不是有效的时间：'{text}'。");
        }

        return value;
    }

    private static string RequireNonEmpty(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        return value;
    }

    private static string MissingItemMessage(int index) => $"versions[{index}] 不能为 null。";
}

internal sealed class VersionManifestDto
{
    [JsonPropertyName("latest")]
    public VersionManifestLatestDto? Latest { get; set; }

    [JsonPropertyName("versions")]
    public List<VersionEntryDto?>? Versions { get; set; }
}

internal sealed class VersionManifestLatestDto
{
    [JsonPropertyName("release")]
    public string? Release { get; set; }

    [JsonPropertyName("snapshot")]
    public string? Snapshot { get; set; }
}

internal sealed class VersionEntryDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("releaseTime")]
    public string? ReleaseTime { get; set; }

    [JsonPropertyName("time")]
    public string? Time { get; set; }

    [JsonPropertyName("sha1")]
    public string? Sha1 { get; set; }
}

[JsonSerializable(typeof(VersionManifestDto))]
internal partial class VersionManifestJsonContext : JsonSerializerContext
{
}
