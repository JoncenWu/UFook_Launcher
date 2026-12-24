using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.ViewModels;

/// <summary>版本列表中的一条可观察列表项：封装清单条目并展示类型标签、发布日期与已安装标记。</summary>
public sealed partial class VersionListItem : ObservableObject
{
    /// <summary>创建版本列表项。</summary>
    /// <param name="entry">版本清单条目。</param>
    public VersionListItem(VersionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
    }

    /// <summary>对应的版本清单条目。</summary>
    public VersionEntry Entry { get; }

    /// <summary>版本号。</summary>
    public string Id => Entry.Id;

    /// <summary>版本类型的中文标签。</summary>
    public string TypeLabel => VersionListFilter.GetTypeLabel(Entry.Type);

    /// <summary>按 UTC 日期展示的发布时间（<c>yyyy-MM-dd</c>）。</summary>
    public string ReleaseDateText =>
        Entry.ReleaseTime.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>类型与发布日期组成的副标题文本。</summary>
    public string SummaryText => $"{TypeLabel} · {ReleaseDateText}";

    /// <summary>当前游戏目录中是否已具备该版本的版本详情 JSON 与客户端 JAR。</summary>
    [ObservableProperty]
    public partial bool IsInstalled { get; set; }
}
