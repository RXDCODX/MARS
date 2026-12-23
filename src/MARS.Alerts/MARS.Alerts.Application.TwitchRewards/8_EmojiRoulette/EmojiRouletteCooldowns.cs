namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Персональный кулдаун Эмодзи-рулетки: следующая игра зрителя возможна только
/// через <see cref="Cooldown"/> после начала его предыдущей.
/// </summary>
public sealed class EmojiRouletteCooldowns(TimeProvider timeProvider)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, DateTimeOffset> _lastStart = new(StringComparer.Ordinal);

    /// <summary>Длительность кулдауна между играми одного зрителя.</summary>
    public TimeSpan Cooldown { get; } = TimeSpan.FromMinutes(5);

    /// <summary>Отмечает начало игры зрителя: с этого момента считается кулдаун.</summary>
    public void MarkStarted(string userId)
    {
        lock (_lock)
        {
            _lastStart[userId] = timeProvider.GetUtcNow();
        }
    }

    /// <summary>
    /// Сколько осталось ждать зрителю. <see cref="TimeSpan.Zero"/> означает, что
    /// играть можно: зритель либо ещё не играл, либо кулдаун истёк.
    /// </summary>
    public TimeSpan Remaining(string userId)
    {
        lock (_lock)
        {
            if (!_lastStart.TryGetValue(userId, out var started))
            {
                return TimeSpan.Zero;
            }

            var remaining = started + Cooldown - timeProvider.GetUtcNow();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    /// <summary>Зритель не на кулдауне.</summary>
    public bool IsReady(string userId) => Remaining(userId) <= TimeSpan.Zero;
}
