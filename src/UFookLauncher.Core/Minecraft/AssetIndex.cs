using System.Text.Json;
using System.Text.Json.Serialization;

namespace UFookLauncher.Core.Minecraft;

/// <summary>资源索引中的单个资源对象。</summary>
/// <param name="Hash">资源内容的 SHA-1 十六进制摘要（40 位小写）。</param>
/// <param name="Size">资源内容的字节数。</param>
public sealed record AssetObject(string Hash, long Size);

/// <summary>资源索引模型（<c>assets/indexes/{id}.json</c>）。</summary>
/// <param name="Objects">资源名到资源对象的映射，保持 JSON 中的原始顺序。</param>
/// <param name="Virtual">是否需要在旧版虚拟资源目录 <c>assets/virtual/{id}/</c> 下生成副本。</param>
/// <param name="MapToResources">是否需要把资源映射到游戏目录的 <c>resources/</c> 下。</param>
public sealed record AssetIndex(
    IReadOnlyDictionary<string, AssetObject> Objects,
    bool Virtual = false,
    bool MapToResources = false);

/// <summary>
/// 解析 Minecraft 资源索引 JSON 的纯函数入口。
/// 不执行网络、文件或环境访问，便于离线测试。
/// </summary>
public static class AssetIndexParser
{
    /// <summary>解析资源索引 JSON 文本。</summary>
    /// <param name="json">资源索引 JSON 文本。</param>
    /// <returns>解析得到的资源索引。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON，或缺失 / 非法字段（资源名不安全、哈希格式错误、大小为负等）时抛出。
    /// </exception>
    public static AssetIndex Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("资源索引内容为空。");
        }

        AssetIndexContentDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, AssetIndexContentJsonContext.Default.AssetIndexContentDto);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"资源索引不是有效的 JSON 或字段类型不匹配：{ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new FormatException("资源索引内容为空。");
        }

        if (dto.Objects is null)
        {
            throw new FormatException("资源索引缺少 objects 字段。");
        }

        var objects = new Dictionary<string, AssetObject>(dto.Objects.Count, StringComparer.Ordinal);
        foreach (var (name, objectDto) in dto.Objects)
        {
            var field = $"objects['{name}']";
            var safeName = VersionPaths.ValidateRelativePath(name, field);
            if (objectDto is null)
            {
                throw new FormatException($"字段 {field} 不能为 null。");
            }

            var hash = VersionPaths.ValidateAssetHash(objectDto.Hash, $"{field}.hash");
            var size = objectDto.Size ?? throw new FormatException($"字段 {field}.size 缺失。");
            if (size < 0)
            {
                throw new FormatException($"字段 {field}.size 不能为负数：{size}。");
            }

            objects[safeName] = new AssetObject(hash, size);
        }

        return new AssetIndex(objects, dto.Virtual ?? false, dto.MapToResources ?? false);
    }
}

internal sealed class AssetIndexContentDto
{
    [JsonPropertyName("objects")]
    public Dictionary<string, AssetObjectEntryDto?>? Objects { get; set; }

    [JsonPropertyName("virtual")]
    public bool? Virtual { get; set; }

    [JsonPropertyName("map_to_resources")]
    public bool? MapToResources { get; set; }
}

internal sealed class AssetObjectEntryDto
{
    [JsonPropertyName("hash")]
    public string? Hash { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }
}

[JsonSerializable(typeof(AssetIndexContentDto))]
internal partial class AssetIndexContentJsonContext : JsonSerializerContext
{
}
