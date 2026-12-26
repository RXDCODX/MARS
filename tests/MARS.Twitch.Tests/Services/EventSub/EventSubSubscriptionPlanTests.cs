using MARS.Twitch.Infrastructure.Services.EventSub;

namespace MARS.Twitch.Tests.Services.EventSub;

/// <summary>
/// Обязательный набор подписок EventSub. Периодический контроль должен
/// замечать потерю любой из них, а не только полное отсутствие активных
/// подписок, поэтому проверяется и отсутствующий тип, отключённый, и устаревшая
/// версия.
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
                    ? (e.Type, e.Version, status)
                    : e
            );

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(new[] { "channel.channel_points_custom_reward_redemption.add" }, missing);
    }

    [Theory]
    [InlineData("channel.prediction.begin")]
    [InlineData("channel.prediction.progress")]
    [InlineData("channel.prediction.lock")]
    [InlineData("channel.prediction.end")]
    public void MissingPredictionSubscriptionIsReported(string missingType)
    {
        var existing = EnabledAll().Where(e => e.Type != missingType);

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(new[] { missingType }, missing);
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
            .Select(e => e.Type == "stream.online" ? ("STREAM.ONLINE", "1", "ENABLED") : e);

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Empty(missing);
    }

    [Fact]
    public void StaleVersionIsReportedAsMissing()
    {
        // channel.follow сейчас версии 2: включённая подписка версии 1 не
        // считается живой, иначе Twitch молча не доставляет новые поля события.
        var existing = EnabledAll()
            .Select(e => e.Type == "channel.follow" ? (e.Type, "1", e.Status) : e);

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(new[] { "channel.follow" }, missing);
    }

    [Fact]
    public void DuplicateEntriesDoNotDuplicateTheResult()
    {
        var existing = new[]
        {
            ("stream.online", "1", "disabled"),
            ("stream.online", "1", "disabled"),
        };

        var missing = EventSubSubscriptionPlan.FindMissing(existing);

        Assert.Equal(1, missing.Count(t => t == "stream.online"));
    }

    // Явный список, а не Required: тест должен упасть, если каталог потеряет тип.
    private static readonly (string Type, string Version)[] RequiredSubscriptions =
    [
        ("channel.raid", "1"),
        ("stream.online", "1"),
        ("stream.offline", "1"),
        ("channel.channel_points_custom_reward_redemption.add", "1"),
        ("channel.moderator.add", "1"),
        ("channel.vip.add", "1"),
        ("channel.follow", "2"),
        ("channel.prediction.begin", "1"),
        ("channel.prediction.progress", "1"),
        ("channel.prediction.lock", "1"),
        ("channel.prediction.end", "1"),
    ];

    private static (string Type, string Version, string Status)[] EnabledAll() =>
        RequiredSubscriptions.Select(s => (s.Type, s.Version, "enabled")).ToArray();
}
