using System.Text.Json;
using System.Text.Json.Serialization;

namespace UFookLauncher.Core.Java;

/// <summary>Adoptium 最新资产清单 JSON 的解析器（纯函数）。</summary>
public static class AdoptiumJavaRuntimeParser
{
    /// <summary>解析 Adoptium 资产数组 JSON。</summary>
    /// <param name="json">资产数组 JSON 文本。</param>
    /// <returns>解析得到的发行版列表；空数组返回空列表。</returns>
    /// <exception cref="FormatException">
    /// 内容为空、不是有效 JSON、根节点不是数组、缺少必需字段或字段值无效时抛出。
    /// </exception>
    public static IReadOnlyList<JavaRuntimeRelease> ParseAssets(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("Java 运行时清单内容为空。");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Java 运行时清单不是有效的 JSON：{ex.Message}", ex);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Java 运行时清单根节点必须为数组。");
            }

            var releases = new List<JavaRuntimeRelease>();
            var index = 0;
            foreach (var element in document.RootElement.EnumerateArray())
            {
                AdoptiumAssetDto? asset;
                try
                {
                    asset = element.Deserialize(AdoptiumJavaRuntimeJsonContext.Default.AdoptiumAssetDto);
                }
                catch (JsonException ex)
                {
                    throw new FormatException(
                        $"Java 运行时清单第 {index} 项字段类型不匹配：{ex.Message}",
                        ex);
                }

                if (asset is null)
                {
                    throw new FormatException($"Java 运行时清单第 {index} 项为空。");
                }

                releases.Add(ParseAsset(asset, index));
                index++;
            }

            return releases;
        }
    }

    private static JavaRuntimeRelease ParseAsset(AdoptiumAssetDto asset, int index)
    {
        var major = asset.Version?.Major;
        if (major is null or <= 0)
        {
            throw new FormatException($"字段 [{index}].version.major 缺失或无效。");
        }

        if (string.IsNullOrWhiteSpace(asset.ReleaseName))
        {
            throw new FormatException($"字段 [{index}].release_name 缺失或为空。");
        }

        var package = asset.Binary?.Package;
        if (package is null)
        {
            throw new FormatException($"字段 [{index}].binary.package 缺失。");
        }

        if (string.IsNullOrWhiteSpace(package.Name)
            || package.Name.Contains('/')
            || package.Name.Contains('\\')
            || package.Name.Contains(':')
            || package.Name is "." or "..")
        {
            throw new FormatException($"字段 [{index}].binary.package.name 缺失或不是安全的文件名。");
        }

        JavaArchiveKind archiveKind;
        if (package.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            archiveKind = JavaArchiveKind.Zip;
        }
        else if (package.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
        {
            archiveKind = JavaArchiveKind.TarGz;
        }
        else
        {
            throw new FormatException(
                $"字段 [{index}].binary.package.name 的归档类型不受支持：'{package.Name}'。");
        }

        if (string.IsNullOrWhiteSpace(package.Link)
            || !Uri.TryCreate(package.Link, UriKind.Absolute, out var archiveUrl)
            || (archiveUrl.Scheme != Uri.UriSchemeHttp && archiveUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new FormatException($"字段 [{index}].binary.package.link 不是有效的 HTTP(S) 地址。");
        }

        if (package.Checksum is not { Length: 64 })
        {
            throw new FormatException($"字段 [{index}].binary.package.checksum 必须为 64 位十六进制 SHA-256。");
        }

        foreach (var c in package.Checksum)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                throw new FormatException($"字段 [{index}].binary.package.checksum 必须为 64 位十六进制 SHA-256。");
            }
        }

        if (package.Size is null or <= 0)
        {
            throw new FormatException($"字段 [{index}].binary.package.size 缺失或无效。");
        }

        return new JavaRuntimeRelease(
            major.Value,
            asset.ReleaseName,
            archiveUrl,
            package.Checksum,
            package.Size.Value,
            package.Name,
            archiveKind);
    }
}

internal sealed class AdoptiumAssetDto
{
    [JsonPropertyName("release_name")]
    public string? ReleaseName { get; set; }

    [JsonPropertyName("version")]
    public AdoptiumVersionDto? Version { get; set; }

    [JsonPropertyName("binary")]
    public AdoptiumBinaryDto? Binary { get; set; }
}

internal sealed class AdoptiumVersionDto
{
    [JsonPropertyName("major")]
    public int? Major { get; set; }
}

internal sealed class AdoptiumBinaryDto
{
    [JsonPropertyName("package")]
    public AdoptiumPackageDto? Package { get; set; }
}

internal sealed class AdoptiumPackageDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("link")]
    public string? Link { get; set; }

    [JsonPropertyName("checksum")]
    public string? Checksum { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(AdoptiumAssetDto))]
internal partial class AdoptiumJavaRuntimeJsonContext : JsonSerializerContext
{
}
