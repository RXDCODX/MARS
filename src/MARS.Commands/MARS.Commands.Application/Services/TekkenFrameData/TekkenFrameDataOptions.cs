using static MARS.Shared.Constants.Commands.TekkenFrameDataOptionsConstants;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Настройки получения и обновления фреймдаты Tekken 8 из Okizeme.
/// </summary>
public sealed class TekkenFrameDataOptions
{
    public string BaseUrl { get; set; } = "https://okizeme.gg";
    public TimeSpan SitemapRefreshInterval { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan CharacterRefreshInterval { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan RetryInterval { get; set; } = TimeSpan.FromMinutes(5);
}
