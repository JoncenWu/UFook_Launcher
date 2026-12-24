using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.ViewModels;

/// <summary>版本类型筛选下拉框的一个选项。</summary>
/// <param name="Selection">对应的类型筛选范围。</param>
/// <param name="Label">下拉框显示文本。</param>
public sealed record VersionTypeOption(VersionTypeSelection Selection, string Label)
{
    /// <summary>仅正式版（默认选项）。</summary>
    public static VersionTypeOption Release { get; } = new(VersionTypeSelection.Release, "正式版");

    /// <summary>仅快照。</summary>
    public static VersionTypeOption Snapshot { get; } = new(VersionTypeSelection.Snapshot, "快照");

    /// <summary>仅旧版 Beta。</summary>
    public static VersionTypeOption OldBeta { get; } = new(VersionTypeSelection.OldBeta, "旧版 Beta");

    /// <summary>仅旧版 Alpha。</summary>
    public static VersionTypeOption OldAlpha { get; } = new(VersionTypeSelection.OldAlpha, "旧版 Alpha");

    /// <summary>全部类型。</summary>
    public static VersionTypeOption All { get; } = new(VersionTypeSelection.All, "全部");

    /// <summary>下拉框按顺序提供的全部选项。</summary>
    public static IReadOnlyList<VersionTypeOption> Options { get; } = [Release, Snapshot, OldBeta, OldAlpha, All];
}
