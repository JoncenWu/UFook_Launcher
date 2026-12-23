using UFookLauncher.Core.Accounts;
using Xunit;

namespace UFookLauncher.Tests.Accounts;

public class OfflineAccountTests
{
    [Theory]
    [InlineData("Steve")]
    [InlineData("Notch")]
    [InlineData("abc")]
    [InlineData("Player_123")]
    [InlineData("A123456789012345")]
    public void IsValidUsername_ValidUsernames_ReturnsTrue(string username)
    {
        Assert.True(OfflineAccount.IsValidUsername(username));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopq")]
    [InlineData("bad-name")]
    [InlineData("bad name")]
    [InlineData("玩家123")]
    [InlineData("abc!")]
    public void IsValidUsername_InvalidUsernames_ReturnsFalse(string? username)
    {
        Assert.False(OfflineAccount.IsValidUsername(username));
    }

    [Theory]
    [InlineData("Steve", "5627dd98-e6be-3c21-b8a8-e92344183641")]
    [InlineData("Notch", "b50ad385-829d-3141-a216-7e7d7539ba7f")]
    public void ComputeOfflineUuid_MatchesJavaOfflineUuid(string username, string expected)
    {
        Assert.Equal(expected, OfflineAccount.ComputeOfflineUuid(username));
    }

    [Fact]
    public void ComputeOfflineUuid_IsDeterministicAndCaseSensitive()
    {
        Assert.Equal(
            OfflineAccount.ComputeOfflineUuid("Steve"),
            OfflineAccount.ComputeOfflineUuid("Steve"));
        Assert.NotEqual(
            OfflineAccount.ComputeOfflineUuid("Steve"),
            OfflineAccount.ComputeOfflineUuid("steve"));
    }

    [Fact]
    public void ComputeOfflineUuid_BlankUsername_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => OfflineAccount.ComputeOfflineUuid("   "));
    }

    [Fact]
    public void CreateProfile_ValidUsername_ReturnsProfileWithOfflineUuid()
    {
        var profile = OfflineAccount.CreateProfile("Steve");

        Assert.Equal("Steve", profile.Name);
        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", profile.Id);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("bad-name")]
    [InlineData("")]
    public void CreateProfile_InvalidUsername_ThrowsArgumentException(string username)
    {
        var ex = Assert.Throws<ArgumentException>(() => OfflineAccount.CreateProfile(username));

        Assert.Contains("3-16", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayerProfile_NormalizesCompactUppercaseUuid()
    {
        var profile = new PlayerProfile("5627DD98E6BE3C21B8A8E92344183641", "Steve");

        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", profile.Id);
    }

    [Theory]
    [InlineData("not-a-uuid", "Steve")]
    [InlineData("5627dd98-e6be-3c21-b8a8-e92344183641", "  ")]
    public void PlayerProfile_InvalidArguments_ThrowArgumentException(string id, string name)
    {
        Assert.Throws<ArgumentException>(() => new PlayerProfile(id, name));
    }
}
