namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// DTO for hello video alert data.
/// </summary>
public class HelloVideoAlertDto
{
    /// <summary>
    /// Идентификатор попытки. Он же корреляция подтверждения: MARS.Alerts
    /// вернёт его в итоговом событии, и строка зрителя сопоставится с показом.
    /// </summary>
    public Guid AttemptId { get; init; }

    public required string TwitchId { get; init; }
    public required string DisplayName { get; init; }
    public required string Message { get; init; }
    public string? ChatColor { get; init; }
    public Guid MediaInfoId { get; init; }
}
