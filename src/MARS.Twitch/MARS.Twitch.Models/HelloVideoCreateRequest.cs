namespace MARS.Twitch.Models;

/// <summary>Запрос на добавление зрителя в hello-video.</summary>
public sealed record HelloVideoCreateRequest
{
    public string TwitchId { get; init; } = string.Empty;

    public Guid MediaInfoId { get; init; }

    public bool IsEnabled { get; init; } = true;
}
