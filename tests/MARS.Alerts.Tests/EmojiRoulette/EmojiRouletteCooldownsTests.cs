using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Персональный кулдаун Эмодзи-рулетки: считается от начала предыдущей игры
/// зрителя, не задевает других и перезапускается новой игрой.
/// </summary>
public class EmojiRouletteCooldownsTests
{
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public void UnknownUserIsReady()
    {
        var cooldowns = new EmojiRouletteCooldowns(_time);

        Assert.True(cooldowns.IsReady("42"));
        Assert.Equal(TimeSpan.Zero, cooldowns.Remaining("42"));
    }

    [Fact]
    public void UserIsBlockedUntilFiveMinutesPass()
    {
        var cooldowns = new EmojiRouletteCooldowns(_time);

        cooldowns.MarkStarted("42");

        Assert.False(cooldowns.IsReady("42"));
        Assert.Equal(TimeSpan.FromMinutes(5), cooldowns.Remaining("42"));

        _time.Advance(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));
        Assert.False(cooldowns.IsReady("42"));

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(cooldowns.IsReady("42"));
    }

    [Fact]
    public void CooldownIsPerUser()
    {
        var cooldowns = new EmojiRouletteCooldowns(_time);

        cooldowns.MarkStarted("42");

        Assert.False(cooldowns.IsReady("42"));
        Assert.True(cooldowns.IsReady("43"));
    }

    [Fact]
    public void RepeatedStartRestartsCooldown()
    {
        var cooldowns = new EmojiRouletteCooldowns(_time);

        cooldowns.MarkStarted("42");
        _time.Advance(TimeSpan.FromMinutes(4));
        cooldowns.MarkStarted("42");
        _time.Advance(TimeSpan.FromMinutes(4));

        Assert.False(cooldowns.IsReady("42"));
    }
}
