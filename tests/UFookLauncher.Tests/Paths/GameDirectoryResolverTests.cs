using UFookLauncher.Core.Paths;
using Xunit;

namespace UFookLauncher.Tests.Paths;

public class GameDirectoryResolverTests
{
    [Fact]
    public void Resolve_Windows_UsesAppDataDirectory()
    {
        var result = GameDirectoryResolver.Resolve(
            OperatingSystemKind.Windows,
            homeDirectory: Path.Combine("C:", "Users", "player"),
            appDataDirectory: Path.Combine("C:", "Users", "player", "AppData", "Roaming"));

        Assert.Equal(
            Path.Combine("C:", "Users", "player", "AppData", "Roaming", ".minecraft"),
            result);
    }

    [Fact]
    public void Resolve_MacOS_UsesApplicationSupportDirectory()
    {
        var result = GameDirectoryResolver.Resolve(
            OperatingSystemKind.MacOS,
            homeDirectory: Path.Combine("/", "Users", "player"));

        Assert.Equal(
            Path.Combine("/", "Users", "player", "Library", "Application Support", "minecraft"),
            result);
    }

    [Fact]
    public void Resolve_Linux_UsesHiddenMinecraftDirectory()
    {
        var result = GameDirectoryResolver.Resolve(
            OperatingSystemKind.Linux,
            homeDirectory: Path.Combine("/", "home", "player"));

        Assert.Equal(Path.Combine("/", "home", "player", ".minecraft"), result);
    }

    [Fact]
    public void Resolve_WindowsWithoutAppData_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => GameDirectoryResolver.Resolve(
            OperatingSystemKind.Windows,
            homeDirectory: Path.Combine("C:", "Users", "player")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_EmptyHomeDirectory_ThrowsArgumentException(string homeDirectory)
    {
        Assert.Throws<ArgumentException>(() => GameDirectoryResolver.Resolve(
            OperatingSystemKind.Linux,
            homeDirectory));
    }

    [Fact]
    public void ResolveForCurrentUser_ReturnsPathEndingWithMinecraftFolder()
    {
        var result = GameDirectoryResolver.ResolveForCurrentUser();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.True(
            result.EndsWith(".minecraft", StringComparison.OrdinalIgnoreCase) ||
            result.EndsWith("minecraft", StringComparison.OrdinalIgnoreCase),
            $"意外的游戏目录：{result}");
    }
}
