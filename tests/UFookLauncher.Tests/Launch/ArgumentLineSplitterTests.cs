using UFookLauncher.Core.Launch;
using Xunit;

namespace UFookLauncher.Tests.Launch;

public class ArgumentLineSplitterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t  ")]
    public void Split_NullOrWhitespace_ReturnsEmpty(string? commandLine)
    {
        Assert.Empty(ArgumentLineSplitter.Split(commandLine));
    }

    [Fact]
    public void Split_SplitsByWhitespace_PreservingOrder()
    {
        var result = ArgumentLineSplitter.Split(" -Xmx2G   -XX:+UseG1GC\t--demo ");

        Assert.Equal(["-Xmx2G", "-XX:+UseG1GC", "--demo"], result);
    }

    [Fact]
    public void Split_DoubleQuotedSegments_KeepWhitespaceAndJoinAdjacentText()
    {
        var result = ArgumentLineSplitter.Split(
            "-Dpath=\"C:\\Program Files\\Java\" \"--title=Hello World\" plain");

        Assert.Equal(
            ["-Dpath=C:\\Program Files\\Java", "--title=Hello World", "plain"],
            result);
    }

    [Fact]
    public void Split_SingleQuotedSegments_KeepWhitespace()
    {
        var result = ArgumentLineSplitter.Split("--title 'Hello World' -x");

        Assert.Equal(["--title", "Hello World", "-x"], result);
    }

    [Fact]
    public void Split_AdjacentQuotedAndPlainSegments_ConcatenateIntoSingleArgument()
    {
        var result = ArgumentLineSplitter.Split("prefix\"a b\"suffix 'c d'e");

        Assert.Equal(["prefixa bsuffix", "c de"], result);
    }

    [Fact]
    public void Split_Backslash_IsAlwaysLiteral()
    {
        var result = ArgumentLineSplitter.Split("-Ddir=C:\\Users\\Steve\\game --flag \"a\\b\"");

        Assert.Equal(["-Ddir=C:\\Users\\Steve\\game", "--flag", "a\\b"], result);
    }

    [Fact]
    public void Split_EmptyAndWhitespaceQuotedArguments_ArePreserved()
    {
        var result = ArgumentLineSplitter.Split("--empty \"\" --blank \"   \" end");

        Assert.Equal(["--empty", string.Empty, "--blank", "   ", "end"], result);
    }

    [Theory]
    [InlineData("-Dname=\"unterminated", '"')]
    [InlineData("--title 'unterminated", '\'')]
    [InlineData("\"", '"')]
    [InlineData("a 'b \"c\"", '\'')]
    public void Split_UnterminatedQuote_ThrowsFormatException(string commandLine, char quote)
    {
        var exception = Assert.Throws<FormatException>(() => ArgumentLineSplitter.Split(commandLine));

        Assert.Contains("未闭合", exception.Message, StringComparison.Ordinal);
        Assert.Contains(quote.ToString(), exception.Message, StringComparison.Ordinal);
    }
}
