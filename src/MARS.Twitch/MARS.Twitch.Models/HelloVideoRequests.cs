namespace MARS.Twitch.Models;

/// <summary>Запрос на добавление зрителя в hello-video.</summary>
public sealed record HelloVideoCreateRequest
{
    public string TwitchId { get; init; } = string.Empty;

    public Guid MediaInfoId { get; init; }

    public bool IsEnabled { get; init; } = true;
}

/// <summary>Запрос на изменение привязки медиа и участия.</summary>
public sealed record HelloVideoUpdateRequest
{
    public Guid MediaInfoId { get; init; }

    public bool IsEnabled { get; init; } = true;
}

/// <summary>Ответ на ручной тест: идентификатор попытки для сопоставления.</summary>
public sealed record HelloVideoTestResult
{
    public Guid AttemptId { get; init; }
}
