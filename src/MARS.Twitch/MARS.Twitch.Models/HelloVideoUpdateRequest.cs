namespace MARS.Twitch.Models;

/// <summary>Запрос на изменение привязки медиа и участия.</summary>
public sealed record HelloVideoUpdateRequest
{
    public Guid MediaInfoId { get; init; }

    public bool IsEnabled { get; init; } = true;
}
