using static MARS.Shared.Constants.Platform.YouTubeClientOptionsConstants;

namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Настройки HTTP-клиента сервиса <c>MARS.YouTube</c> (секция <c>YouTube</c>).
/// </summary>
public sealed class YouTubeClientOptions
{
    /// <summary>Базовый адрес сервиса внутри compose-сети.</summary>
    public string BaseUrl { get; set; } = "http://youtube:8080";

    /// <summary>
    /// Скачивание идёт потоком через сервис, поэтому таймаут заметно больше
    /// обычного REST-вызова.
    /// </summary>
    public int TimeoutMinutes { get; set; } = 30;

    /// <summary>Сколько плейлистов запрашивать в поиске, если лимит не задан вызывающим кодом.</summary>
    public int SearchLimit { get; set; } = 10;

    public TimeSpan Timeout => TimeSpan.FromMinutes(Math.Max(1, TimeoutMinutes));

    public int EffectiveSearchLimit => Math.Max(1, SearchLimit);
}
