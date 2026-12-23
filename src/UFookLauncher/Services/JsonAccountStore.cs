using System.Text;
using UFookLauncher.Core.Accounts;

namespace UFookLauncher.Services;

/// <summary>
/// 基于本地 JSON 文件的账户存储：临时文件写入后原子替换；
/// Unix 上权限设为仅当前用户可读写（<c>0600</c>），Windows 依赖用户配置目录 ACL。
/// </summary>
public sealed class JsonAccountStore : IAccountStore
{
    private const string DefaultDirectoryName = "UFookLauncher";
    private const string DefaultFileName = "account.json";

    private readonly string _filePath;

    /// <summary>创建基于指定路径的账户存储。</summary>
    /// <param name="filePath">账户会话文件路径。</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> 为空白时抛出。</exception>
    public JsonAccountStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("账户存储文件路径不能为空。", nameof(filePath));
        }

        _filePath = Path.GetFullPath(filePath);
    }

    /// <summary>账户会话文件的完整路径。</summary>
    public string FilePath => _filePath;

    /// <summary>创建使用当前用户默认应用数据目录的账户存储。</summary>
    /// <returns>默认账户存储。</returns>
    public static JsonAccountStore CreateDefault()
    {
        var baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return new JsonAccountStore(Path.Combine(baseDirectory, DefaultDirectoryName, DefaultFileName));
    }

    /// <inheritdoc />
    public async Task<AccountSession?> LoadAsync(CancellationToken cancellationToken = default)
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
            return AccountSessionJson.Parse(json);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(AccountSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        var json = AccountSessionJson.Serialize(session);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _filePath + ".tmp";
        try
        {
            await File.WriteAllTextAsync(tempPath, json, new UTF8Encoding(false), cancellationToken);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(tempPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    /// <inheritdoc />
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (File.Exists(_filePath))
            {
                File.Delete(_filePath);
            }
        }
        catch (FileNotFoundException)
        {
            // 并发清除导致的文件消失视为已清除。
        }
        catch (DirectoryNotFoundException)
        {
            // 目录不存在视为已清除。
        }

        return Task.CompletedTask;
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
