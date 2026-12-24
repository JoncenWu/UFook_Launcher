namespace UFookLauncher.Core.Minecraft;

/// <summary>扫描本地游戏目录中已安装版本号的抽象。</summary>
public interface IInstalledVersionScanner
{
    /// <summary>返回游戏目录 <c>versions/{id}</c> 下已具备版本详情 JSON 与客户端 JAR 的版本号集合。</summary>
    /// <param name="gameDirectory">游戏根目录。</param>
    /// <returns>已安装版本号集合；目录不存在或不可读时为空集。</returns>
    IReadOnlySet<string> FindInstalledVersionIds(string gameDirectory);
}
