using MARS.YouTube.Application.Models;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Источник состояния yt-dlp для статусного эндпоинта.
/// </summary>
public interface IYouTubeStatusSource
{
    YouTubeStatusSnapshot GetStatus();
}
