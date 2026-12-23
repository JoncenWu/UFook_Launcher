using System.Text;
using UFookLauncher.Core.Hashing;
using Xunit;

namespace UFookLauncher.Tests.Hashing;

public class Sha1HashTests
{
    [Fact]
    public void Compute_KnownVector_ReturnsLowercaseHex()
    {
        Assert.Equal(
            "a9993e364706816aba3e25717850c26c9cd0d89d",
            Sha1Hash.Compute(Encoding.ASCII.GetBytes("abc")));
    }

    [Fact]
    public void Compute_EmptyInput_ReturnsEmptyHash()
    {
        Assert.Equal(
            "da39a3ee5e6b4b0d3255bfef95601890afd80709",
            Sha1Hash.Compute(ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public async Task Compute_StreamAndAsync_ReturnSameHashAsBytes()
    {
        var data = Encoding.UTF8.GetBytes("UFook Launcher");

        var fromBytes = Sha1Hash.Compute(data);
        using var stream = new MemoryStream(data);
        var fromStream = Sha1Hash.Compute(stream);
        using var asyncStream = new MemoryStream(data);
        var fromAsyncStream = await Sha1Hash.ComputeAsync(asyncStream);

        Assert.Equal(fromBytes, fromStream);
        Assert.Equal(fromBytes, fromAsyncStream);
    }

    [Fact]
    public void Matches_IsCaseInsensitive()
    {
        const string lower = "a9993e364706816aba3e25717850c26c9cd0d89d";

        Assert.True(Sha1Hash.Matches(lower, lower.ToUpperInvariant()));
        Assert.False(Sha1Hash.Matches(lower, new string('0', 40)));
    }

    [Theory]
    [InlineData("a9993e364706816aba3e25717850c26c9cd0d89d", true)]
    [InlineData("A9993E364706816ABA3E25717850C26C9CD0D89D", true)]
    [InlineData("a9993e364706816aba3e25717850c26c9cd0d89", false)]
    [InlineData("a9993e364706816aba3e25717850c26c9cd0d89dz", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidHex_ChecksLengthAndHexDigits(string? sha1, bool expected)
    {
        Assert.Equal(expected, Sha1Hash.IsValidHex(sha1));
    }
}
