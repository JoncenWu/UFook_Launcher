namespace UFookLauncher.Core.Accounts;

/// <summary>玩家档案：规范化的 UUID 与玩家名称。</summary>
public sealed record PlayerProfile
{
    /// <summary>创建玩家档案并规范化 UUID。</summary>
    /// <param name="id">UUID 文本（接受 32 位十六进制或带连字符格式）。</param>
    /// <param name="name">玩家名称，不能为空白。</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="id"/> 不是有效 UUID，或 <paramref name="name"/> 为空白时抛出。
    /// </exception>
    public PlayerProfile(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("档案 ID 不能为空。", nameof(id));
        }

        if (!Guid.TryParse(id, out var guid))
        {
            throw new ArgumentException($"档案 ID 不是有效的 UUID：'{id}'。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("档案名称不能为空。", nameof(name));
        }

        Id = guid.ToString("D");
        Name = name;
    }

    /// <summary>规范化后的 UUID（小写、带连字符的标准格式）。</summary>
    public string Id { get; }

    /// <summary>玩家名称。</summary>
    public string Name { get; }
}
