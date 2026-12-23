using System.Text;
using UFookLauncher.Core.Configuration;

namespace UFookLauncher.Services;

/// <summary>
/// 基于本地 JSON 文件的启动器配置存储：临时文件写入后原子替换；
/// 文件缺失或内容损坏时视为无配置，由调用方回退默认游戏目录。
/// </summary>
public sealed class JsonConfigStore : IConfigStore
{
    private const string DefaultDirectoryName = "UFookLauncher";
    private const string DefaultFileName = "config.json";

    private readonly string _filePath;

    /// <summary>创建基于指定路径的配置存储。</summary>
    /// <param name="filePath">配置文件路径。</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> 为空白时抛出。</exception>
    public JsonConfigStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("配置存储文件路径不能为空。", nameof(filePath));
        }

        _filePath = Path.GetFullPath(filePath);
    }

    /// <summary>配置文件的完整路径。</summary>
    public string FilePath => _filePath;

    /// <summary>创建使用当前用户默认应用数据目录的配置存储。</summary>
    /// <returns>默认配置存储。</returns>
    public static JsonConfigStore CreateDefault()
    {
        var baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return new JsonConfigStore(Path.Combine(baseDirectory, DefaultDirectoryName, DefaultFileName));
    }

    /// <inheritdoc />
    public async Task<LauncherConfig?> LoadAsync(CancellationToken cancellationToken = default)
    {
        string json;
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            json = await File.ReadAllTextAsync(_filePath, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        try
        {
            return LauncherConfigJson.Parse(json);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(LauncherConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        var json = LauncherConfigJson.Serialize(config);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _filePath + ".tmp";
        try
        {
            await File.WriteAllTextAsync(tempPath, json, new UTF8Encoding(false), cancellationToken);
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // 清理失败不覆盖原始异常。
        }
        catch (UnauthorizedAccessException)
        {
            // 清理失败不覆盖原始异常。
        }
    }
}
