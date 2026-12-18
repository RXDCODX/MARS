namespace MARS.Twitch.Infrastructure.Services;

/// <summary>
/// Сигнализирует фоновым службам, что Twitch-токен появился или обновился.
/// </summary>
public interface ITokenAvailabilityNotifier
{
    event Action? TokenAvailable;
}
