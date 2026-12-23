using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class AdoptiumPlatformTests
{
    [Theory]
    [InlineData("windows", "x64", "windows", "x64")]
    [InlineData("windows", "x86", "windows", "x86")]
    [InlineData("windows", "arm64", "windows", "aarch64")]
    [InlineData("osx", "arm64", "mac", "aarch64")]
    [InlineData("osx", "x64", "mac", "x64")]
    [InlineData("linux", "x64", "linux", "x64")]
    [InlineData("linux", "arm32", "linux", "arm")]
    public void GetQueryParameters_SupportedPlatform_MapsToAdoptiumParameters(
        string osName,
        string arch,
        string expectedOs,
        string expectedArchitecture)
    {
        var platform = new PlatformInfo(osName, arch);

        var (os, architecture) = AdoptiumPlatform.GetQueryParameters(platform);

        Assert.Equal(expectedOs, os);
        Assert.Equal(expectedArchitecture, architecture);
    }

    [Theory]
    [InlineData("unknown", "x64")]
    [InlineData("windows", "mips")]
    [InlineData("freebsd", "x64")]
    public void GetQueryParameters_UnsupportedPlatform_ThrowsNotSupportedException(string osName, string arch)
    {
        var platform = new PlatformInfo(osName, arch);

        Assert.Throws<NotSupportedException>(() => AdoptiumPlatform.GetQueryParameters(platform));
    }
}
