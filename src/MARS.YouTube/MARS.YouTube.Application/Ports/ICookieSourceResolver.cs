using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Быстрый неблокирующий выбор файла cookies для очередного запуска yt-dlp.
/// </summary>
public interface ICookieSourceResolver
{
    CookieSourceResolution Resolve();
}
