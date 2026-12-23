using UFookLauncher.Core.Configuration;
using Xunit;

namespace UFookLauncher.Tests.Configuration;

public class GameDirectoryPathTests
{
    [Fact]
    public void TryNormalize_AbsolutePath_TrimsWhitespaceAndTrailingSeparator()
    {
        var expected = CreateAbsolutePath("ufook-game");
        var input = $"  {expected}{Path.DirectorySeparatorChar}  ";

        var succeeded = GameDirectoryPath.TryNormalize(input, out var normalized, out var error);

        Assert.True(succeeded);
        Assert.Equal(expected, normalized);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void TryNormalize_PathWithParentSegment_ResolvesToNormalizedAbsolutePath()
    {
        var expected = CreateAbsolutePath("ufook-target");
        var input = Path.Combine(Path.GetTempPath(), "ufook-source", "..", "ufook-target");

        var succeeded = GameDirectoryPath.TryNormalize(input, out var normalized, out var error);

        Assert.True(succeeded);
        Assert.Equal(expected, normalized);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void TryNormalize_RootPath_PreservesRootSeparator()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        var succeeded = GameDirectoryPath.TryNormalize(root, out var normalized, out var error);

        Assert.True(succeeded);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)), normalized);
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalize_EmptyInput_FailsWithEmptyMessage(string? input)
    {
        var succeeded = GameDirectoryPath.TryNormalize(input, out var normalized, out var error);

        Assert.False(succeeded);
        Assert.Equal(string.Empty, normalized);
        Assert.Contains("不能为空", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryNormalize_RelativePath_FailsWithAbsolutePathMessage()
    {
        var succeeded = GameDirectoryPath.TryNormalize(
            Path.Combine("relative", "game"),
            out var normalized,
            out var error);

        Assert.False(succeeded);
        Assert.Equal(string.Empty, normalized);
        Assert.Contains("绝对路径", error, StringComparison.Ordinal);
        Assert.Contains(Path.Combine("relative", "game"), error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryNormalize_ContainsNullCharacter_FailsWithInvalidCharacterMessage()
    {
        var input = CreateAbsolutePath("ufook-game") + "\0tail";

        var succeeded = GameDirectoryPath.TryNormalize(input, out var normalized, out var error);

        Assert.False(succeeded);
        Assert.Equal(string.Empty, normalized);
        Assert.Contains("非法字符", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_ValidPath_ReturnsNormalizedPath()
    {
        var expected = CreateAbsolutePath("ufook-game");

        var actual = GameDirectoryPath.Normalize($" {expected}{Path.DirectorySeparatorChar} ");

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Normalize_InvalidPath_ThrowsFormatExceptionWithSameError()
    {
        var exception = Assert.Throws<FormatException>(() => GameDirectoryPath.Normalize("relative/game"));

        Assert.Contains("绝对路径", exception.Message, StringComparison.Ordinal);
    }

    private static string CreateAbsolutePath(string leaf)
    {
        var path = Path.Combine(Path.GetTempPath(), leaf);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
