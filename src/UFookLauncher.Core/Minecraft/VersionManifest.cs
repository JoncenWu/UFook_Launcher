namespace UFookLauncher.Core.Minecraft;

/// <summary>Minecraft 版本清单（对应 Mojang 的 <c>version_manifest_v2.json</c>）。</summary>
/// <param name="Latest">最新正式版与快照的版本号。</param>
/// <param name="Versions">全部版本条目，保持清单原始顺序（通常按发布时间倒序）。</param>
public sealed record VersionManifest(VersionManifestLatest Latest, IReadOnlyList<VersionEntry> Versions);

/// <summary>版本清单中的 <c>latest</c> 信息。</summary>
/// <param name="Release">最新正式版的版本号。</param>
/// <param name="Snapshot">最新快照的版本号。</param>
public sealed record VersionManifestLatest(string Release, string Snapshot);

/// <summary>版本清单中的一个版本条目。</summary>
/// <param name="Id">版本号，如 <c>1.21.4</c> 或快照标识 <c>25w02a</c>。</param>
/// <param name="Type">版本类型原文，如 <c>release</c>、<c>snapshot</c>；未知取值按原样保留。</param>
/// <param name="Url">该版本详情 JSON 的地址。</param>
/// <param name="ReleaseTime">该版本的发布时间。</param>
/// <param name="Time">清单条目的更新时间。</param>
/// <param name="Sha1">该版本详情 JSON 的 SHA-1 校验值。</param>
public sealed record VersionEntry(
    string Id,
    string Type,
    Uri Url,
    DateTimeOffset ReleaseTime,
    DateTimeOffset Time,
    string Sha1);
