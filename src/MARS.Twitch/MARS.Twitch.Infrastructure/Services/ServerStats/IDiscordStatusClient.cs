namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Клиент статуса Discord для панели. Недоступность сервиса — штатный
/// <c>null</c>: панель показывает «неизвестно», а не падает.
/// </summary>
public interface IDiscordStatusClient
{
    Task<DiscordStatus?> GetStatusAsync(CancellationToken cancellationToken = default);
}
