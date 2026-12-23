using System.Text.Json;
using System.Text.Json.Serialization;
using UFookLauncher.Core.Hashing;

namespace UFookLauncher.Core.Minecraft;

/// <summary>
/// 解析 Minecraft 版本详情 JSON 的纯函数入口。
/// 不执行网络、文件或环境访问，便于离线测试。
/// </summary>
public static class VersionMetadataParser
{
    /// <summary>解析版本详情 JSON 文本。</summary>
    /// <param name="json">版本详情 JSON 文本。</param>
    /// <returns>解析得到的版本详情。</returns>
    /// <exception cref="FormatException">
    /// 文本为空、不是有效 JSON，或缺失必需字段、字段格式不合法时抛出，消息包含字段路径。
    /// </exception>
    public static VersionMetadata Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("版本详情内容为空。");
        }

        VersionMetadataDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, VersionMetadataJsonContext.Default.VersionMetadataDto);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"版本详情不是有效的 JSON 或字段类型不匹配：{ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new FormatException("版本详情内容为空。");
        }

        var id = RequireNonEmpty(dto.Id, "id");
        var type = RequireNonEmpty(dto.Type, "type");
        var mainClass = RequireNonEmpty(dto.MainClass, "mainClass");
        var assets = RequireNonEmpty(dto.Assets, "assets");

        var assetIndex = ParseAssetIndex(dto.AssetIndex);

        var downloads = dto.Downloads ?? throw new FormatException("版本详情缺少 downloads 字段。");
        var client = ParseDownloadInfo(downloads.Client, "downloads.client", requirePath: false)
            ?? throw new FormatException("版本详情缺少 downloads.client 字段。");

        var javaVersion = ParseJavaVersion(dto.JavaVersion);
        var arguments = ParseArguments(dto.Arguments);
        var minecraftArguments = dto.MinecraftArguments is null
            ? null
            : RequireNonEmpty(dto.MinecraftArguments, "minecraftArguments");
        var logging = ParseLogging(dto.Logging);

        if (dto.Libraries is null)
        {
            throw new FormatException("版本详情缺少 libraries 字段。");
        }

        var libraries = new List<Library>(dto.Libraries.Count);
        for (var i = 0; i < dto.Libraries.Count; i++)
        {
            libraries.Add(ParseLibrary(dto.Libraries[i], i));
        }

        return new VersionMetadata(
            id,
            type,
            mainClass,
            assets,
            assetIndex,
            client,
            javaVersion,
            libraries,
            arguments,
            minecraftArguments,
            logging);
    }

    private static VersionArguments? ParseArguments(ArgumentsDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        return new VersionArguments(
            ParseArgumentList(dto.Jvm, "arguments.jvm"),
            ParseArgumentList(dto.Game, "arguments.game"));
    }

    private static IReadOnlyList<VersionArgument> ParseArgumentList(List<JsonElement>? dtos, string prefix)
    {
        if (dtos is null)
        {
            return Array.Empty<VersionArgument>();
        }

        var result = new List<VersionArgument>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            var field = $"{prefix}[{i}]";
            var element = dtos[i];
            if (element.ValueKind == JsonValueKind.String)
            {
                var text = element.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new FormatException($"字段 {field} 不能为空字符串。");
                }

                result.Add(new VersionArgument(Array.Empty<LibraryRule>(), [text]));
                continue;
            }

            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"字段 {field} 必须为字符串或包含 rules 与 value 的对象。");
            }

            ArgumentObjectDto? entry;
            try
            {
                entry = JsonSerializer.Deserialize(
                    element.GetRawText(),
                    VersionMetadataJsonContext.Default.ArgumentObjectDto);
            }
            catch (JsonException ex)
            {
                throw new FormatException($"{field} 不是有效的参数对象：{ex.Message}", ex);
            }

            if (entry is null)
            {
                throw new FormatException($"{field} 不能为 null。");
            }

            var rules = ParseRules(entry.Rules, field);
            var values = ParseArgumentValues(entry.Value, $"{field}.value");
            result.Add(new VersionArgument(rules, values));
        }

        return result;
    }

    private static IReadOnlyList<string> ParseArgumentValues(JsonElement value, string field)
    {
        if (value.ValueKind == JsonValueKind.Undefined)
        {
            throw new FormatException($"字段 {field} 缺失。");
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var single = value.GetString();
            if (string.IsNullOrWhiteSpace(single))
            {
                throw new FormatException($"字段 {field} 不能为空字符串。");
            }

            return [single];
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"字段 {field} 必须为字符串或字符串数组。");
        }

        var values = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"字段 {field} 的元素必须为字符串。");
            }

            var text = item.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new FormatException($"字段 {field} 的元素不能为空字符串。");
            }

            values.Add(text);
        }

        if (values.Count == 0)
        {
            throw new FormatException($"字段 {field} 不能为空数组。");
        }

        return values;
    }

    private static VersionLogging? ParseLogging(LoggingDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        var clientDto = dto.Client ?? throw new FormatException("版本详情缺少 logging.client 字段。");
        var argument = RequireNonEmpty(clientDto.Argument, "logging.client.argument");
        var fileDto = clientDto.File ?? throw new FormatException("版本详情缺少 logging.client.file 字段。");
        var id = VersionPaths.ValidateSegment(
            RequireNonEmpty(fileDto.Id, "logging.client.file.id"),
            "logging.client.file.id");
        var url = ParseHttpUri(fileDto.Url, "logging.client.file.url");
        var sha1 = ParseSha1(fileDto.Sha1, "logging.client.file.sha1");
        var size = ParseSize(fileDto.Size, "logging.client.file.size");
        return new VersionLogging(new LoggingClientConfig(argument, new LoggingConfigFile(id, url, sha1, size)));
    }

    private static AssetIndexInfo ParseAssetIndex(AssetIndexDto? dto)
    {
        if (dto is null)
        {
            throw new FormatException("版本详情缺少 assetIndex 字段。");
        }

        var id = VersionPaths.ValidateSegment(
            RequireNonEmpty(dto.Id, "assetIndex.id"),
            "assetIndex.id");
        var url = ParseHttpUri(dto.Url, "assetIndex.url");
        var sha1 = ParseSha1(dto.Sha1, "assetIndex.sha1");
        var size = ParseSize(dto.Size, "assetIndex.size");

        long? totalSize = null;
        if (dto.TotalSize is { } declaredTotalSize)
        {
            if (declaredTotalSize < 0)
            {
                throw new FormatException($"字段 assetIndex.totalSize 不能为负数：{declaredTotalSize}。");
            }

            totalSize = declaredTotalSize;
        }

        return new AssetIndexInfo(id, url, sha1, size, totalSize);
    }

    private static DownloadInfo? ParseDownloadInfo(DownloadInfoDto? dto, string field, bool requirePath)
    {
        if (dto is null)
        {
            return null;
        }

        var url = ParseHttpUri(dto.Url, $"{field}.url");
        var sha1 = ParseSha1(dto.Sha1, $"{field}.sha1");
        var size = ParseSize(dto.Size, $"{field}.size");

        string? path = null;
        if (requirePath)
        {
            path = VersionPaths.ValidateRelativePath(dto.Path, $"{field}.path");
        }

        return new DownloadInfo(url, sha1, size, path);
    }

    private static JavaVersionInfo? ParseJavaVersion(JavaVersionDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        var component = RequireNonEmpty(dto.Component, "javaVersion.component");
        if (dto.MajorVersion is not { } majorVersion)
        {
            throw new FormatException("字段 javaVersion.majorVersion 缺失。");
        }

        if (majorVersion <= 0)
        {
            throw new FormatException($"字段 javaVersion.majorVersion 必须大于 0：{majorVersion}。");
        }

        return new JavaVersionInfo(component, majorVersion);
    }

    private static Library ParseLibrary(LibraryDto? dto, int index)
    {
        var prefix = $"libraries[{index}]";
        if (dto is null)
        {
            throw new FormatException($"{prefix} 不能为 null。");
        }

        var name = RequireNonEmpty(dto.Name, $"{prefix}.name");
        var rules = ParseRules(dto.Rules, prefix);
        var downloads = ParseLibraryDownloads(dto.Downloads, prefix);
        var natives = ParseNatives(dto.Natives, prefix);
        var extractExclude = ParseExtract(dto.Extract, prefix);

        return new Library(name, rules, downloads, natives, extractExclude);
    }

    private static IReadOnlyList<LibraryRule> ParseRules(List<RuleDto?>? dtos, string prefix)
    {
        if (dtos is null)
        {
            return Array.Empty<LibraryRule>();
        }

        var rules = new List<LibraryRule>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            var field = $"{prefix}.rules[{i}]";
            var dto = dtos[i] ?? throw new FormatException($"{field} 不能为 null。");
            var actionText = RequireNonEmpty(dto.Action, $"{field}.action");

            RuleAction action;
            if (string.Equals(actionText, "allow", StringComparison.OrdinalIgnoreCase))
            {
                action = RuleAction.Allow;
            }
            else if (string.Equals(actionText, "deny", StringComparison.OrdinalIgnoreCase)
                || string.Equals(actionText, "disallow", StringComparison.OrdinalIgnoreCase))
            {
                // 早期版本的版本 JSON 使用 disallow 表示拒绝。
                action = RuleAction.Deny;
            }
            else
            {
                throw new FormatException($"{field}.action 不是受支持的值：'{actionText}'。");
            }

            OsCondition? os = null;
            if (dto.Os is { } osDto)
            {
                var osName = osDto.Name is null ? null : RequireNonEmpty(osDto.Name, $"{field}.os.name");
                var osVersion = osDto.Version is null ? null : RequireNonEmpty(osDto.Version, $"{field}.os.version");
                var osArch = osDto.Arch is null ? null : RequireNonEmpty(osDto.Arch, $"{field}.os.arch");
                os = new OsCondition(osName, osVersion, osArch);
            }

            IReadOnlyDictionary<string, bool>? features = null;
            if (dto.Features is { } featuresDto)
            {
                var copy = new Dictionary<string, bool>(featuresDto.Count, StringComparer.Ordinal);
                foreach (var (key, value) in featuresDto)
                {
                    if (string.IsNullOrWhiteSpace(key))
                    {
                        throw new FormatException($"{field}.features 包含空的条件名。");
                    }

                    copy[key] = value;
                }

                features = copy;
            }

            rules.Add(new LibraryRule(action, os, features));
        }

        return rules;
    }

    private static LibraryDownloads ParseLibraryDownloads(LibraryDownloadsDto? dto, string prefix)
    {
        if (dto is null)
        {
            return new LibraryDownloads(null, new Dictionary<string, DownloadInfo>(StringComparer.Ordinal));
        }

        var artifact = ParseDownloadInfo(dto.Artifact, $"{prefix}.downloads.artifact", requirePath: true);
        var classifiers = new Dictionary<string, DownloadInfo>(StringComparer.Ordinal);
        if (dto.Classifiers is not null)
        {
            foreach (var (classifier, classifierDto) in dto.Classifiers)
            {
                var field = $"{prefix}.downloads.classifiers.{classifier}";
                if (string.IsNullOrWhiteSpace(classifier))
                {
                    throw new FormatException($"{prefix}.downloads.classifiers 包含空的分类器名。");
                }

                var download = ParseDownloadInfo(classifierDto, field, requirePath: true)
                    ?? throw new FormatException($"{field} 不能为 null。");
                classifiers[classifier] = download;
            }
        }

        return new LibraryDownloads(artifact, classifiers);
    }

    private static IReadOnlyDictionary<string, string> ParseNatives(
        Dictionary<string, string?>? dtos,
        string prefix)
    {
        var natives = new Dictionary<string, string>(StringComparer.Ordinal);
        if (dtos is null)
        {
            return natives;
        }

        foreach (var (osName, classifier) in dtos)
        {
            var field = $"{prefix}.natives.{osName}";
            if (string.IsNullOrWhiteSpace(osName))
            {
                throw new FormatException($"{prefix}.natives 包含空的操作系统名。");
            }

            natives[osName] = RequireNonEmpty(classifier, field);
        }

        return natives;
    }

    private static IReadOnlyList<string> ParseExtract(ExtractDto? dto, string prefix)
    {
        if (dto?.Exclude is null)
        {
            return Array.Empty<string>();
        }

        var exclude = new List<string>(dto.Exclude.Count);
        for (var i = 0; i < dto.Exclude.Count; i++)
        {
            exclude.Add(RequireNonEmpty(dto.Exclude[i], $"{prefix}.extract.exclude[{i}]"));
        }

        return exclude;
    }

    private static Uri ParseHttpUri(string? text, string field)
    {
        var value = RequireNonEmpty(text, field);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new FormatException($"字段 {field} 不是有效的 HTTP(S) 绝对地址：'{value}'。");
        }

        return uri;
    }

    private static string ParseSha1(string? text, string field)
    {
        var value = RequireNonEmpty(text, field);
        if (!Sha1Hash.IsValidHex(value))
        {
            throw new FormatException($"字段 {field} 不是有效的 SHA-1 十六进制值（40 位）：'{value}'。");
        }

        return value;
    }

    private static long ParseSize(long? value, string field)
    {
        if (value is not { } size)
        {
            throw new FormatException($"字段 {field} 缺失。");
        }

        if (size < 0)
        {
            throw new FormatException($"字段 {field} 不能为负数：{size}。");
        }

        return size;
    }

    private static string RequireNonEmpty(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"字段 {field} 缺失或为空。");
        }

        return value;
    }
}

internal sealed class VersionMetadataDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("mainClass")]
    public string? MainClass { get; set; }

    [JsonPropertyName("assets")]
    public string? Assets { get; set; }

    [JsonPropertyName("assetIndex")]
    public AssetIndexDto? AssetIndex { get; set; }

    [JsonPropertyName("downloads")]
    public VersionDownloadsDto? Downloads { get; set; }

    [JsonPropertyName("javaVersion")]
    public JavaVersionDto? JavaVersion { get; set; }

    [JsonPropertyName("libraries")]
    public List<LibraryDto?>? Libraries { get; set; }

    [JsonPropertyName("arguments")]
    public ArgumentsDto? Arguments { get; set; }

    [JsonPropertyName("minecraftArguments")]
    public string? MinecraftArguments { get; set; }

    [JsonPropertyName("logging")]
    public LoggingDto? Logging { get; set; }
}

internal sealed class ArgumentsDto
{
    [JsonPropertyName("game")]
    public List<JsonElement>? Game { get; set; }

    [JsonPropertyName("jvm")]
    public List<JsonElement>? Jvm { get; set; }
}

internal sealed class ArgumentObjectDto
{
    [JsonPropertyName("rules")]
    public List<RuleDto?>? Rules { get; set; }

    [JsonPropertyName("value")]
    public JsonElement Value { get; set; }
}

internal sealed class LoggingDto
{
    [JsonPropertyName("client")]
    public LoggingClientDto? Client { get; set; }
}

internal sealed class LoggingClientDto
{
    [JsonPropertyName("argument")]
    public string? Argument { get; set; }

    [JsonPropertyName("file")]
    public LoggingFileDto? File { get; set; }
}

internal sealed class LoggingFileDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("sha1")]
    public string? Sha1 { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

internal sealed class AssetIndexDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("sha1")]
    public string? Sha1 { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }

    [JsonPropertyName("totalSize")]
    public long? TotalSize { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

internal sealed class VersionDownloadsDto
{
    [JsonPropertyName("client")]
    public DownloadInfoDto? Client { get; set; }
}

internal sealed class DownloadInfoDto
{
    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("sha1")]
    public string? Sha1 { get; set; }

    [JsonPropertyName("size")]
    public long? Size { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

internal sealed class JavaVersionDto
{
    [JsonPropertyName("component")]
    public string? Component { get; set; }

    [JsonPropertyName("majorVersion")]
    public int? MajorVersion { get; set; }
}

internal sealed class LibraryDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("rules")]
    public List<RuleDto?>? Rules { get; set; }

    [JsonPropertyName("downloads")]
    public LibraryDownloadsDto? Downloads { get; set; }

    [JsonPropertyName("natives")]
    public Dictionary<string, string?>? Natives { get; set; }

    [JsonPropertyName("extract")]
    public ExtractDto? Extract { get; set; }
}

internal sealed class RuleDto
{
    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("os")]
    public OsDto? Os { get; set; }

    [JsonPropertyName("features")]
    public Dictionary<string, bool>? Features { get; set; }
}

internal sealed class OsDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }

    [JsonPropertyName("arch")]
    public string? Arch { get; set; }
}

internal sealed class LibraryDownloadsDto
{
    [JsonPropertyName("artifact")]
    public DownloadInfoDto? Artifact { get; set; }

    [JsonPropertyName("classifiers")]
    public Dictionary<string, DownloadInfoDto?>? Classifiers { get; set; }
}

internal sealed class ExtractDto
{
    [JsonPropertyName("exclude")]
    public List<string?>? Exclude { get; set; }
}

[JsonSerializable(typeof(VersionMetadataDto))]
[JsonSerializable(typeof(ArgumentObjectDto))]
internal partial class VersionMetadataJsonContext : JsonSerializerContext
{
}
