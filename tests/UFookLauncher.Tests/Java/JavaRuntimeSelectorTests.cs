using UFookLauncher.Core.Java;
using UFookLauncher.Core.Minecraft;
using Xunit;

namespace UFookLauncher.Tests.Java;

public class JavaRuntimeSelectorTests
{
    [Fact]
    public void Select_ExactMajor_PrefersHighestVersion()
    {
        var runtimes = new[]
        {
            CreateRuntime("C:/java/17/bin/java.exe", "17.0.9", JavaRuntimeSource.System),
            CreateRuntime("C:/java/21-old/bin/java.exe", "21.0.2", JavaRuntimeSource.System),
            CreateRuntime("C:/java/21-new/bin/java.exe", "21.0.13", JavaRuntimeSource.System),
            CreateRuntime("C:/java/8/bin/java.exe", "1.8.0_392", JavaRuntimeSource.System),
        };

        var selected = JavaRuntimeSelector.Select(21, runtimes);

        Assert.NotNull(selected);
        Assert.EndsWith("21-new/bin/java.exe", selected.ExecutablePath, StringComparison.Ordinal);
    }

    [Fact]
    public void Select_SameVersion_PrefersManagedRuntime()
    {
        var runtimes = new[]
        {
            CreateRuntime("C:/system/bin/java.exe", "21.0.13", JavaRuntimeSource.System),
            CreateRuntime("C:/game/runtime/java-21/bin/java.exe", "21.0.13", JavaRuntimeSource.Managed),
        };

        var selected = JavaRuntimeSelector.Select(21, runtimes);

        Assert.NotNull(selected);
        Assert.Equal(JavaRuntimeSource.Managed, selected.Source);
        Assert.EndsWith("runtime/java-21/bin/java.exe", selected.ExecutablePath, StringComparison.Ordinal);
    }

    [Fact]
    public void Select_NoExactMajor_ReturnsNull()
    {
        var runtimes = new[]
        {
            CreateRuntime("C:/java/17/bin/java.exe", "17.0.9", JavaRuntimeSource.System),
            CreateRuntime("C:/java/25/bin/java.exe", "25.0.4", JavaRuntimeSource.System),
        };

        Assert.Null(JavaRuntimeSelector.Select(21, runtimes));
    }

    [Fact]
    public void Select_EmptyList_ReturnsNull()
    {
        Assert.Null(JavaRuntimeSelector.Select(21, []));
    }

    [Fact]
    public void Select_InvalidMajorVersion_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JavaRuntimeSelector.Select(0, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => JavaRuntimeSelector.Select(-1, []));
    }

    [Fact]
    public void GetRequiredMajorVersion_WithJavaVersion_ReturnsMetadataMajor()
    {
        var metadata = CreateMetadata(new JavaVersionInfo("java-runtime-delta", 21));

        Assert.Equal(21, JavaRuntimeSelector.GetRequiredMajorVersion(metadata));
    }

    [Fact]
    public void GetRequiredMajorVersion_WithoutJavaVersion_DefaultsToJava8()
    {
        var metadata = CreateMetadata(null);

        Assert.Equal(8, JavaRuntimeSelector.GetRequiredMajorVersion(metadata));
        Assert.Equal(8, JavaRuntimeSelector.DefaultMajorVersion);
    }

    private static JavaRuntimeInfo CreateRuntime(string path, string version, JavaRuntimeSource source) =>
        new(path, JavaVersion.Parse(version), source);

    private static VersionMetadata CreateMetadata(JavaVersionInfo? javaVersion) =>
        new(
            "1.21.4",
            "release",
            "net.minecraft.client.main.Main",
            "19",
            new AssetIndexInfo(
                "19",
                new Uri("https://example.test/index.json"),
                new string('a', 40),
                10,
                null),
            new DownloadInfo(
                new Uri("https://example.test/client.jar"),
                new string('b', 40),
                20,
                null),
            javaVersion,
            []);
}
