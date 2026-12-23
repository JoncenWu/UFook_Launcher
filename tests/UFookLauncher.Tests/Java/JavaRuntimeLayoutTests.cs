using UFookLauncher.Core.Java;
using UFookLauncher.Core.Paths;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class JavaRuntimeLayoutTests
{
    [Fact]
    public void ManagedRuntimeRelativeDirectory_UsesMajorVersion()
    {
        Assert.Equal("runtime/java-21", JavaRuntimeLayout.ManagedRuntimeRelativeDirectory(21));
        Assert.Equal("runtime/java-8", JavaRuntimeLayout.ManagedRuntimeRelativeDirectory(8));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ManagedRuntimeRelativeDirectory_InvalidMajor_Throws(int majorVersion)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => JavaRuntimeLayout.ManagedRuntimeRelativeDirectory(majorVersion));
    }

    [Fact]
    public void GetJavaExecutableFileName_MatchesPlatform()
    {
        Assert.Equal("java.exe", JavaRuntimeLayout.GetJavaExecutableFileName(OperatingSystemKind.Windows));
        Assert.Equal("java", JavaRuntimeLayout.GetJavaExecutableFileName(OperatingSystemKind.MacOS));
        Assert.Equal("java", JavaRuntimeLayout.GetJavaExecutableFileName(OperatingSystemKind.Linux));
    }

    [Fact]
    public void GetManagedExecutableRelativePaths_IncludesStandardAndMacBundleLayouts()
    {
        var windowsPaths = JavaRuntimeLayout.GetManagedExecutableRelativePaths(OperatingSystemKind.Windows);
        var unixPaths = JavaRuntimeLayout.GetManagedExecutableRelativePaths(OperatingSystemKind.Linux);

        Assert.Equal(["bin/java.exe", "Contents/Home/bin/java.exe"], windowsPaths);
        Assert.Equal(["bin/java", "Contents/Home/bin/java"], unixPaths);
    }
}
