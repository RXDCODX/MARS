using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Собирает статус бинаря и настроек для REST-эндпоинта.
/// </summary>
public sealed class YtDlpStatusSource(
    IYtDlpBinaryManager binaryManager,
    IOptions<YouTubeOptions> options
) : IYouTubeStatusSource
{
    public YouTubeStatusSnapshot GetStatus()
    {
        var binary = binaryManager.GetStatus();
        var settings = options.Value;

        return new YouTubeStatusSnapshot(
            binary.Version,
            settings.UpdateChannel,
            binary.LastUpdateCheckUtc,
            binary.LastUpdatedUtc,
            settings.HasProxy,
            settings.HasCookies
        );
    }
}
