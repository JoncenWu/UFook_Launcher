using UFookLauncher.Core.Java;

namespace UFookLauncher.ViewModels;

/// <summary>Java 运行时检测结果列表的展示项。</summary>
/// <param name="Runtime">探测得到的运行时信息。</param>
public sealed record JavaRuntimeItem(JavaRuntimeInfo Runtime)
{
    /// <summary>概览文本：版本与来源。</summary>
    public string Summary => $"Java {Runtime.Version.DisplayVersion}（{GetSourceText(Runtime.Source)}）";

    /// <summary>Java 可执行文件路径。</summary>
    public string ExecutablePath => Runtime.ExecutablePath;

    /// <summary>运行时来源的中文名称。</summary>
    /// <param name="source">运行时来源。</param>
    public static string GetSourceText(JavaRuntimeSource source) =>
        source == JavaRuntimeSource.Managed ? "启动器管理" : "系统";
}
