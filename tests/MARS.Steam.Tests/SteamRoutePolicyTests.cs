using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests;

/// <summary>
/// Политика маршрута: голос в Discord решает канал, а неудачная проверка не
/// угадывает его.
/// </summary>
public sealed class SteamRoutePolicyTests
{
    [Fact]
    public void InVoiceGoesToDiscord()
    {
        var route = SteamRoutePolicy.Resolve(DiscordStreamer(), Target("user"), true);

        Assert.Equal(SteamRouteOutcome.Discord, route.Outcome);
        Assert.Equal("discord:channel-1", route.Destination);
    }

    [Fact]
    public void NotInVoiceFallsBackToTwitch()
    {
        var route = SteamRoutePolicy.Resolve(DiscordStreamer(), Target("user"), false);

        Assert.Equal(SteamRouteOutcome.Twitch, route.Outcome);
        Assert.Equal("twitch:streamer", route.Destination);
    }

    [Fact]
    public void UnavailableVoiceCheckSendsNothing()
    {
        var route = SteamRoutePolicy.Resolve(DiscordStreamer(), Target("user"), null);

        Assert.Equal(SteamRouteOutcome.VoiceCheckFailed, route.Outcome);
        Assert.False(route.CanSend);
    }

    [Fact]
    public void WithoutDiscordBindingVoiceIsNotChecked()
    {
        var streamer = DiscordStreamer();
        streamer.DiscordChannelId = null;

        Assert.False(SteamRoutePolicy.NeedsVoiceCheck(streamer, Target("user")));

        var route = SteamRoutePolicy.Resolve(streamer, Target("user"), null);

        Assert.Equal(SteamRouteOutcome.Twitch, route.Outcome);
    }

    [Fact]
    public void NoTwitchLoginAndNoDiscordMeansSkip()
    {
        var streamer = new SteamStreamer { TwitchLogin = string.Empty };

        var route = SteamRoutePolicy.Resolve(streamer, Target(null), null);

        Assert.Equal(SteamRouteOutcome.Skip, route.Outcome);
        Assert.Null(route.Destination);
    }

    [Theory]
    [InlineData("discord:channel-1", SteamRouteOutcome.Discord, "channel-1")]
    [InlineData("twitch:streamer", SteamRouteOutcome.Twitch, "streamer")]
    public void RecordedDestinationIsParsed(
        string destination,
        SteamRouteOutcome outcome,
        string value
    )
    {
        var route = SteamRoutePolicy.ParseDestination(destination);

        Assert.NotNull(route);
        Assert.Equal(outcome, route.Outcome);
        Assert.Equal(value, SteamRoutePolicy.Value(destination));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("telegram:chat")]
    [InlineData("discord:")]
    public void UnknownDestinationIsNotParsed(string? destination)
    {
        Assert.Null(SteamRoutePolicy.ParseDestination(destination));
    }

    private static SteamStreamer DiscordStreamer() =>
        new()
        {
            TwitchLogin = "streamer",
            DiscordGuildId = "guild-1",
            DiscordChannelId = "channel-1",
            IsEnabled = true,
        };

    private static SteamTarget Target(string? discordUserId) =>
        new() { SteamId64 = "76561197960287930", DiscordUserId = discordUserId };
}
