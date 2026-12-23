using UFookLauncher.Core.Minecraft;

namespace UFookLauncher.Core.Java;

/// <summary>Adoptium API 端点与平台参数映射。</summary>
public static class AdoptiumEndpoints
{
    /// <summary>Adoptium 最新资产查询地址前缀：<c>{前缀}/{major}/hotspot</c>。</summary>
    public const string LatestAssetsBaseUrl = "https://api.adoptium.net/v3/assets/latest";
}

/// <summary>将运行平台映射为 Adoptium API 的 <c>os</c> 与 <c>architecture</c> 查询参数。</summary>
public static class AdoptiumPlatform
{
    /// <summary>获取 Adoptium API 查询参数。</summary>
    /// <param name="platform">运行平台信息。</param>
    /// <returns>Adoptium 的 <c>os</c> 与 <c>architecture</c> 参数值。</returns>
    /// <exception cref="NotSupportedException">操作系统或架构不在支持范围内时抛出。</exception>
    public static (string Os, string Architecture) GetQueryParameters(PlatformInfo platform)
    {
        ArgumentNullException.ThrowIfNull(platform);

        var osName = platform.OsName.Trim().ToLowerInvariant();
        var os = osName switch
        {
            "windows" => "windows",
            "osx" => "mac",
            "linux" => "linux",
            _ => throw new NotSupportedException(
                $"当前操作系统 '{platform.OsName}' 不支持自动下载 Java 运行时。"),
        };

        var archName = platform.Arch.Trim().ToLowerInvariant();
        var architecture = archName switch
        {
            "x64" => "x64",
            "x86" => "x86",
            "arm64" => "aarch64",
            "arm32" => "arm",
            _ => throw new NotSupportedException(
                $"当前架构 '{platform.Arch}' 不支持自动下载 Java 运行时。"),
        };

        return (os, architecture);
    }
}
