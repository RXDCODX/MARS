using MARS.Discord.Application.Models;

namespace MARS.Discord.Tests.Models;

/// <summary>
/// Строковое представление voice-сессии не должно раскрывать token и endpoint:
/// запись может случайно попасть в журнал.
/// </summary>
public sealed class DiscordVoiceSessionTests
{
    [Fact]
    public void ToStringOmitsTokenAndEndpoint()
    {
        var session = new DiscordVoiceSession(
            7,
            99,
            "session-1",
            "secret-token",
            "secret-endpoint"
        );

        var text = session.ToString();

        Assert.Contains("GuildId = 7", text, StringComparison.Ordinal);
        Assert.Contains("ChannelId = 99", text, StringComparison.Ordinal);
        Assert.Contains("SessionId = session-1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-endpoint", text, StringComparison.Ordinal);
    }
}
