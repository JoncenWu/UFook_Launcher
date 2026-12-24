using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Services;

/// <summary>
/// 按 <c>versions/{id}/{id}.json</c> 与 <c>versions/{id}/{id}.jar</c> 是否同时存在扫描已安装版本号。
/// 仅读取目录与文件元数据，不解析 JSON、不校验哈希；不可读目录安全降级为空集。
/// </summary>
public sealed class InstalledVersionScanner : IInstalledVersionScanner
{
    /// <inheritdoc />
    public IReadOnlySet<string> FindInstalledVersionIds(string gameDirectory)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(gameDirectory))
        {
            return result;
        }

        var versionsDirectory = Path.Combine(gameDirectory, "versions");
        if (!Directory.Exists(versionsDirectory))
        {
            return result;
        }

        string[] versionDirectories;
        try
        {
            versionDirectories = Directory.GetDirectories(versionsDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result;
        }

        foreach (var versionDirectory in versionDirectories)
        {
            var versionId = Path.GetFileName(versionDirectory);
            if (string.IsNullOrEmpty(versionId))
            {
                continue;
            }

            string jsonRelativePath;
            string jarRelativePath;
            try
            {
                jsonRelativePath = VersionPaths.VersionJson(versionId);
                jarRelativePath = VersionPaths.ClientJar(versionId);
            }
            catch (FormatException)
            {
                continue;
            }

            if (File.Exists(Path.Combine(gameDirectory, jsonRelativePath))
                && File.Exists(Path.Combine(gameDirectory, jarRelativePath)))
            {
                result.Add(versionId);
            }
        }

        return result;
    }
}
