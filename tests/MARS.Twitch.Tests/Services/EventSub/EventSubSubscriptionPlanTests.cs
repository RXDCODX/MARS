using MARS.Twitch.Infrastructure.Services.EventSub;

namespace MARS.Twitch.Tests.Services.EventSub;

/// <summary>
/// Обязательный набор подписок EventSub. Периодический контроль должен
/// замечать потерю любой из них, а не только полное отсутствие активных
/// подписок, поэтому проверяется и отсутствующий тип, и отключённый.
/// </summary>
public class EventSubSubscriptionPlanTests
{
    [Fact]
    public void MissingTypeIsReportedWhenAbsent()
    {
        var existing = EnabledAll().Where(e => e.Type != "channel.follow");

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(new[] { "channel.follow" }, missing);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("websocket_disconnected")]
    public void TypeWithInactiveStatusIsReported(string status)
    {
        var existing = EnabledAll()
            .Select(e =>
                e.Type == "channel.channel_points_custom_reward_redemption.add"
                    ? (e.Type, status)
                    : e
            );

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(new[] { "channel.channel_points_custom_reward_redemption.add" }, missing);
    }

    [Fact]
    public void NothingIsMissingWhenAllRequiredTypesAreEnabled()
    {
        var missing = EventSubSubscriptionPlan.FindMissing(EnabledAll());

        Assert.Empty(missing);
    }

    [Fact]
    public void TypeAndStatusAreComparedCaseInsensitively()
    {
        var existing = EnabledAll()
            .Select(e => e.Type == "stream.online" ? ("STREAM.ONLINE", "ENABLED") : e);

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Empty(missing);
    }

    [Fact]
    public void DuplicateEntriesDoNotDuplicateTheResult()
    {
        var existing = new[] { ("stream.online", "disabled"), ("stream.online", "disabled") };

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(1, missing.Count(t => t == "stream.online"));
    }

    // Явный список, а не Required: тест должен упасть, если каталог потеряет тип.
    private static readonly string[] RequiredTypes =
    [
        "channel.raid",
        "stream.online",
        "stream.offline",
        "channel.channel_points_custom_reward_redemption.add",
        "channel.moderator.add",
        "channel.vip.add",
        "channel.follow",
    ];

    private static (string Type, string Status)[] EnabledAll() =>
        RequiredTypes.Select(t => (t, "enabled")).ToArray();
}
