using UFookLauncher.Core.Accounts;
using Xunit;

namespace UFookLauncher.Tests.Accounts;

public class AccountSessionJsonTests
{
    private const string OfflineJson = """
        {
          "version": 1,
          "kind": "offline",
          "profile": {
            "id": "5627dd98-e6be-3c21-b8a8-e92344183641",
            "name": "Steve"
          }
        }
        """;

    private const string MicrosoftJson = """
        {
          "version": 1,
          "kind": "microsoft",
          "profile": {
            "id": "069a79f4-44e9-4726-a5be-fca90e38aaf5",
            "name": "Notch"
          },
          "refreshToken": "refresh-token",
          "minecraftAccessToken": "mc-token",
          "minecraftAccessTokenExpiresAt": "2026-12-24T00:00:00.0000000+00:00"
        }
        """;

    [Fact]
    public void SerializeAndParse_OfflineSession_RoundTrips()
    {
        var session = AccountSession.CreateOffline(new PlayerProfile(
            "5627dd98-e6be-3c21-b8a8-e92344183641",
            "Steve"));

        var json = AccountSessionJson.Serialize(session);
        var parsed = AccountSessionJson.Parse(json);

        Assert.Contains("\"version\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"offline\"", json, StringComparison.Ordinal);
        Assert.Equal(AccountKind.Offline, parsed.Kind);
        Assert.Equal(session.Profile, parsed.Profile);
        Assert.Null(parsed.RefreshToken);
        Assert.Null(parsed.MinecraftAccessToken);
        Assert.Null(parsed.MinecraftAccessTokenExpiresAt);
    }

    [Fact]
    public void SerializeAndParse_MicrosoftSessionWithTokens_RoundTrips()
    {
        var expiresAt = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        var session = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "refresh-token",
            "mc-token",
            expiresAt);

        var json = AccountSessionJson.Serialize(session);
        var parsed = AccountSessionJson.Parse(json);

        Assert.Contains("\"kind\": \"microsoft\"", json, StringComparison.Ordinal);
        Assert.Equal(AccountKind.Microsoft, parsed.Kind);
        Assert.Equal(session.Profile, parsed.Profile);
        Assert.Equal("refresh-token", parsed.RefreshToken);
        Assert.Equal("mc-token", parsed.MinecraftAccessToken);
        Assert.Equal(expiresAt, parsed.MinecraftAccessTokenExpiresAt);
    }

    [Fact]
    public void Parse_MicrosoftSessionWithoutMinecraftToken_Succeeds()
    {
        var json = MicrosoftJson
            .Replace("""
                ,
                  "minecraftAccessToken": "mc-token",
                  "minecraftAccessTokenExpiresAt": "2026-12-24T00:00:00.0000000+00:00"
                """, string.Empty, StringComparison.Ordinal);

        var parsed = AccountSessionJson.Parse(json);

        Assert.Equal(AccountKind.Microsoft, parsed.Kind);
        Assert.Null(parsed.MinecraftAccessToken);
        Assert.Null(parsed.MinecraftAccessTokenExpiresAt);
    }

    [Fact]
    public void Parse_OfflineJson_NormalizesCompactUuid()
    {
        var json = OfflineJson.Replace(
            "5627dd98-e6be-3c21-b8a8-e92344183641",
            "5627DD98E6BE3C21B8A8E92344183641",
            StringComparison.Ordinal);

        var parsed = AccountSessionJson.Parse(json);

        Assert.Equal("5627dd98-e6be-3c21-b8a8-e92344183641", parsed.Profile.Id);
    }

    public static TheoryData<string> InvalidJsonCases() =>
    [
        OfflineJson.Replace("\"version\": 1,", string.Empty, StringComparison.Ordinal),
        OfflineJson.Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal),
        OfflineJson.Replace("\"kind\": \"offline\"", "\"kind\": \"unknown\"", StringComparison.Ordinal),
        OfflineJson.Replace("\"kind\": \"offline\",", string.Empty, StringComparison.Ordinal),
        OfflineJson.Replace(
            ",\n  \"profile\": {\n    \"id\": \"5627dd98-e6be-3c21-b8a8-e92344183641\",\n    \"name\": \"Steve\"\n  }",
            string.Empty,
            StringComparison.Ordinal),
        OfflineJson.Replace("5627dd98-e6be-3c21-b8a8-e92344183641", "not-a-uuid", StringComparison.Ordinal),
        OfflineJson.Replace("\"name\": \"Steve\"", "\"name\": \"  \"", StringComparison.Ordinal),
        OfflineJson.Replace("\"kind\": \"offline\",", "\"kind\": \"offline\",\n  \"refreshToken\": \"leak\",", StringComparison.Ordinal),
        MicrosoftJson.Replace("\"refreshToken\": \"refresh-token\",", string.Empty, StringComparison.Ordinal),
        MicrosoftJson.Replace(
            ",\n  \"minecraftAccessTokenExpiresAt\": \"2026-12-24T00:00:00.0000000+00:00\"",
            string.Empty,
            StringComparison.Ordinal),
        MicrosoftJson.Replace(
            ",\n  \"minecraftAccessToken\": \"mc-token\"",
            string.Empty,
            StringComparison.Ordinal),
        MicrosoftJson.Replace("\"mc-token\"", "\"\"", StringComparison.Ordinal),
        MicrosoftJson.Replace(
            "2026-12-24T00:00:00.0000000+00:00",
            "not-a-time",
            StringComparison.Ordinal),
        "[]",
    ];

    [Theory]
    [MemberData(nameof(InvalidJsonCases))]
    public void Parse_InvalidContent_ThrowsFormatException(string json)
    {
        Assert.Throws<FormatException>(() => AccountSessionJson.Parse(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ not json")]
    public void Parse_MalformedOrEmpty_ThrowsFormatException(string json)
    {
        Assert.Throws<FormatException>(() => AccountSessionJson.Parse(json));
    }
}
