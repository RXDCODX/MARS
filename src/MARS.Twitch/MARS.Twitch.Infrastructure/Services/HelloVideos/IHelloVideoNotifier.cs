namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// Interface for sending hello video alerts.
/// Abstracts the delivery of hello video alerts to the OBS source.
/// </summary>
public interface IHelloVideoNotifier
{
    /// <summary>
    /// Публикует запрос показа.
    /// </summary>
    /// <returns>
    /// <see langword="false"/>, если запрос не ушёл: нет идентификатора медиа
    /// или само медиа не найдено в MARS.MediaStorage.
    /// </returns>
    Task<bool> SendAlertAsync(HelloVideoAlertDto alert);
}
