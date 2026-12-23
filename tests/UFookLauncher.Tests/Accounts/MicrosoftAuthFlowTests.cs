using UFookLauncher.Core.Accounts;
using Xunit;

namespace UFookLauncher.Tests.Accounts;

public class MicrosoftAuthFlowTests
{
    private static readonly MicrosoftAuthOptions Options = new("test-client");

    [Fact]
    public async Task SignInAsync_PollsWithBackoffAndCompletesAllSteps()
    {
        var transport = new FakeTransport();
        transport.PollResults.Enqueue(MicrosoftTokenPollResult.Pending);
        transport.PollResults.Enqueue(MicrosoftTokenPollResult.SlowDown);
        transport.PollResults.Enqueue(new MicrosoftTokenPollResult(
            MicrosoftTokenPollStatus.Success,
            "ms-access",
            "refresh-token"));
        var delays = new List<TimeSpan>();
        var flow = new MicrosoftAuthFlow(transport, Options, (delay, _) =>
        {
            delays.Add(delay);
            return Task.CompletedTask;
        });
        DeviceCodeChallenge? notified = null;

        var session = await flow.SignInAsync(challenge => notified = challenge);

        Assert.Same(transport.DeviceCode, notified);
        Assert.Equal([TimeSpan.FromMilliseconds(2), TimeSpan.FromMilliseconds(5002)], delays);
        Assert.Equal(
            [
                "devicecode",
                "poll:device-code",
                "poll:device-code",
                "poll:device-code",
                "xbl:ms-access",
                "xsts:xbl-token",
                "mc:xsts-token:xsts-uhs",
                "profile:mc-access",
            ],
            transport.Calls);
        Assert.Equal(AccountKind.Microsoft, session.Kind);
        Assert.Equal("Notch", session.Profile.Name);
        Assert.Equal("069a79f4-44e9-4726-a5be-fca90e38aaf5", session.Profile.Id);
        Assert.Equal("refresh-token", session.RefreshToken);
        Assert.Equal("mc-access", session.MinecraftAccessToken);
        Assert.Equal(FakeTransport.ExpiresAt, session.MinecraftAccessTokenExpiresAt);
    }

    [Fact]
    public async Task SignInAsync_ZeroInterval_UsesFiveSecondDefault()
    {
        var transport = new FakeTransport
        {
            DeviceCode = CreateChallenge(interval: TimeSpan.Zero),
        };
        transport.PollResults.Enqueue(MicrosoftTokenPollResult.Pending);
        transport.PollResults.Enqueue(new MicrosoftTokenPollResult(
            MicrosoftTokenPollStatus.Success,
            "ms-access",
            "refresh-token"));
        var delays = new List<TimeSpan>();
        var flow = new MicrosoftAuthFlow(transport, Options, (delay, _) =>
        {
            delays.Add(delay);
            return Task.CompletedTask;
        });

        await flow.SignInAsync();

        Assert.Equal([TimeSpan.FromSeconds(5)], delays);
    }

    [Fact]
    public async Task SignInAsync_TransportError_PropagatesMicrosoftAuthException()
    {
        var transport = new FakeTransport
        {
            PollException = new MicrosoftAuthException(
                MicrosoftAuthErrorCodes.ExpiredToken,
                "设备码已过期。"),
        };
        var flow = new MicrosoftAuthFlow(transport, Options, static (_, _) => Task.CompletedTask);

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(() => flow.SignInAsync());

        Assert.Equal(MicrosoftAuthErrorCodes.ExpiredToken, ex.Code);
        Assert.Equal("设备码已过期。", ex.Message);
        Assert.DoesNotContain(transport.Calls, static call => call.Contains("xbl:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SignInAsync_SuccessWithoutRefreshToken_ThrowsInvalidResponse()
    {
        var transport = new FakeTransport();
        transport.PollResults.Enqueue(new MicrosoftTokenPollResult(
            MicrosoftTokenPollStatus.Success,
            "ms-access",
            null));
        var flow = new MicrosoftAuthFlow(transport, Options, static (_, _) => Task.CompletedTask);

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(() => flow.SignInAsync());

        Assert.Equal(MicrosoftAuthErrorCodes.InvalidResponse, ex.Code);
        Assert.DoesNotContain(transport.Calls, static call => call.Contains("xbl:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RequestDeviceCodeAsync_DelegatesToTransport()
    {
        var transport = new FakeTransport();
        var flow = new MicrosoftAuthFlow(transport, Options);

        var challenge = await flow.RequestDeviceCodeAsync();

        Assert.Same(transport.DeviceCode, challenge);
        Assert.Equal(["devicecode"], transport.Calls);
    }

    [Fact]
    public async Task RefreshAsync_UsesSavedRefreshTokenAndKeepsItWhenNotRotated()
    {
        var transport = new FakeTransport
        {
            RefreshResult = new MicrosoftTokenPollResult(
                MicrosoftTokenPollStatus.Success,
                "ms-access-2",
                null),
        };
        var flow = new MicrosoftAuthFlow(transport, Options, static (_, _) => Task.CompletedTask);
        var saved = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "old-refresh",
            "old-mc",
            FakeTransport.ExpiresAt.AddHours(-1));

        var refreshed = await flow.RefreshAsync(saved);

        Assert.Equal("old-refresh", refreshed.RefreshToken);
        Assert.Equal("mc-access", refreshed.MinecraftAccessToken);
        Assert.Equal(FakeTransport.ExpiresAt, refreshed.MinecraftAccessTokenExpiresAt);
        Assert.Equal(
            [
                "refresh:old-refresh",
                "xbl:ms-access-2",
                "xsts:xbl-token",
                "mc:xsts-token:xsts-uhs",
                "profile:mc-access",
            ],
            transport.Calls);
    }

    [Fact]
    public async Task RefreshAsync_RotatesRefreshTokenWhenReturned()
    {
        var transport = new FakeTransport
        {
            RefreshResult = new MicrosoftTokenPollResult(
                MicrosoftTokenPollStatus.Success,
                "ms-access-2",
                "new-refresh"),
        };
        var flow = new MicrosoftAuthFlow(transport, Options, static (_, _) => Task.CompletedTask);
        var saved = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "old-refresh");

        var refreshed = await flow.RefreshAsync(saved);

        Assert.Equal("new-refresh", refreshed.RefreshToken);
        Assert.Contains("refresh:old-refresh", transport.Calls);
    }

    [Fact]
    public async Task RefreshAsync_OfflineSession_ThrowsArgumentException()
    {
        var flow = new MicrosoftAuthFlow(new FakeTransport(), Options);
        var offline = AccountSession.CreateOffline(OfflineAccount.CreateProfile("Steve"));

        await Assert.ThrowsAsync<ArgumentException>(() => flow.RefreshAsync(offline));
    }

    [Fact]
    public async Task RefreshAsync_NonSuccessResult_ThrowsInvalidResponse()
    {
        var transport = new FakeTransport
        {
            RefreshResult = MicrosoftTokenPollResult.Pending,
        };
        var flow = new MicrosoftAuthFlow(transport, Options);
        var saved = new AccountSession(
            AccountKind.Microsoft,
            new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"),
            "old-refresh");

        var ex = await Assert.ThrowsAsync<MicrosoftAuthException>(() => flow.RefreshAsync(saved));

        Assert.Equal(MicrosoftAuthErrorCodes.InvalidResponse, ex.Code);
    }

    private static DeviceCodeChallenge CreateChallenge(TimeSpan interval) => new(
        "device-code",
        "ABCD-1234",
        new Uri("https://example.test/device"),
        TimeSpan.FromMinutes(15),
        interval);

    private sealed class FakeTransport : IMicrosoftAuthTransport
    {
        public static readonly DateTimeOffset ExpiresAt =
            new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);

        public DeviceCodeChallenge DeviceCode { get; set; } =
            CreateChallenge(TimeSpan.FromMilliseconds(2));

        public Queue<MicrosoftTokenPollResult> PollResults { get; } = new();

        public MicrosoftTokenPollResult RefreshResult { get; set; } =
            new(MicrosoftTokenPollStatus.Success, "ms-access", "refresh-token");

        public Exception? PollException { get; set; }

        public List<string> Calls { get; } = [];

        public Task<DeviceCodeChallenge> RequestDeviceCodeAsync(
            MicrosoftAuthOptions options,
            CancellationToken cancellationToken = default)
        {
            Calls.Add("devicecode");
            return Task.FromResult(DeviceCode);
        }

        public Task<MicrosoftTokenPollResult> PollTokenAsync(
            MicrosoftAuthOptions options,
            string deviceCode,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"poll:{deviceCode}");
            if (PollException is not null)
            {
                return Task.FromException<MicrosoftTokenPollResult>(PollException);
            }

            return Task.FromResult(PollResults.Dequeue());
        }

        public Task<MicrosoftTokenPollResult> RefreshTokenAsync(
            MicrosoftAuthOptions options,
            string refreshToken,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"refresh:{refreshToken}");
            return Task.FromResult(RefreshResult);
        }

        public Task<XboxLiveToken> AuthenticateXboxLiveAsync(
            string microsoftAccessToken,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"xbl:{microsoftAccessToken}");
            return Task.FromResult(new XboxLiveToken("xbl-token", "xbl-uhs"));
        }

        public Task<XboxXstsToken> AuthorizeXboxXstsAsync(
            string xboxLiveToken,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"xsts:{xboxLiveToken}");
            return Task.FromResult(new XboxXstsToken("xsts-token", "xsts-uhs"));
        }

        public Task<MinecraftAccessToken> LoginMinecraftAsync(
            string xstsToken,
            string userHash,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"mc:{xstsToken}:{userHash}");
            return Task.FromResult(new MinecraftAccessToken("mc-access", ExpiresAt));
        }

        public Task<PlayerProfile> GetMinecraftProfileAsync(
            string minecraftAccessToken,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"profile:{minecraftAccessToken}");
            return Task.FromResult(new PlayerProfile("069a79f4-44e9-4726-a5be-fca90e38aaf5", "Notch"));
        }
    }
}
