namespace MARS.Twitch.Models;

/// <summary>Ответ на ручной тест: идентификатор попытки для сопоставления.</summary>
public sealed record HelloVideoTestResult
{
    public Guid AttemptId { get; init; }
}
