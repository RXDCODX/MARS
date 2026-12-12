namespace MARS.Twitch.Models;

/// <summary>
/// Строка админской таблицы hello-video: зритель, привязанное медиа и
/// состояние последней попытки показа.
/// </summary>
public sealed record HelloVideoUserDto
{
    public Guid Id { get; init; }

    public required string TwitchId { get; init; }

    public string? UserLogin { get; init; }

    public string? DisplayName { get; init; }

    public string? ProfileImageUrl { get; init; }

    public string? ChatColor { get; init; }

    public required Guid MediaInfoId { get; init; }

    public bool IsEnabled { get; init; }

    public DateTime LastTimeNotif { get; init; }

    public DateTime? LastAttemptAt { get; init; }

    public string? LastAttemptStatus { get; init; }

    public string? LastAttemptError { get; init; }

    public int ConsecutiveFailures { get; init; }

    public DateTime? CooldownUntil { get; init; }
}
