using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Tests;

public class YouTubeOptionsTests
{
    [Fact]
    public void DefaultsMatchContainerLayout()
    {
        var options = new YouTubeOptions();

        Assert.Equal("/app/yt-dlp", options.BinaryDirectory);
        Assert.Equal("/tmp/mars-ytdlp", options.WorkDirectory);
        Assert.Equal("stable", options.UpdateChannel);
        Assert.Equal(6, options.UpdateIntervalHours);
        Assert.Equal(6, options.CookieVerificationIntervalHours);
        Assert.Equal(TimeSpan.FromHours(6), options.CookieVerificationInterval);
        Assert.Equal(2, options.MaxConcurrentDownloads);
        Assert.Equal(2, options.MetadataMaxConcurrency);
        Assert.Equal(2, options.EffectiveMetadataMaxConcurrency);
        Assert.Equal(60, options.MetadataTimeoutSeconds);
        Assert.Equal(15, options.DownloadTimeoutMinutes);
        Assert.Equal(Path.Combine("/app/yt-dlp", "versions"), options.VersionsDirectory);
        Assert.Equal(Path.Combine("/app/yt-dlp", "yt-dlp-plugins"), options.PluginsDirectory);
        Assert.Equal(Path.Combine("/app/yt-dlp", "current"), options.CurrentBinaryPath);
        Assert.Equal("/run/cookies", options.CookiesDirectory);
        Assert.Equal(TimeSpan.FromSeconds(45), options.CookieProbeTimeout);
        Assert.Equal(2, options.EffectiveCookieProbeMaxConcurrency);
        Assert.True(options.HasCookieProbeYouTubeUrl);
        Assert.True(options.HasCookieProbeYandexMusicUrl);
        Assert.Equal(TimeSpan.FromSeconds(60), options.MetadataTimeout);
        Assert.Equal(TimeSpan.FromMinutes(15), options.DownloadTimeout);
        Assert.Equal(TimeSpan.FromHours(6), options.UpdateInterval);
        Assert.False(options.HasProxy);
        Assert.False(options.HasCookies);
        Assert.Equal(
            "https://files.pythonhosted.org/packages/9e/af/1edff75471add8103d32a6634eeebe8ec3e3028b88960ab77444d9e43583/yt_dlp_yandex_music-2026.9.24-py3-none-any.whl",
            options.YandexMusicPluginUrl
        );
        Assert.True(options.HasYandexMusicPluginUrl);
    }

    [Fact]
    public void EmptyOrNegativeNumbersFallBackToUsableValues()
    {
        var options = new YouTubeOptions
        {
            MetadataTimeoutSeconds = 0,
            DownloadTimeoutMinutes = -1,
            UpdateIntervalHours = 0,
            CookieVerificationIntervalHours = 0,
            MaxConcurrentDownloads = 0,
            MetadataMaxConcurrency = 0,
        };

        Assert.Equal(TimeSpan.FromSeconds(1), options.MetadataTimeout);
        Assert.Equal(TimeSpan.FromMinutes(1), options.DownloadTimeout);
        Assert.Equal(TimeSpan.FromHours(1), options.UpdateInterval);
        Assert.Equal(TimeSpan.FromHours(1), options.CookieVerificationInterval);
        Assert.Equal(1, options.EffectiveMaxConcurrentDownloads);
        Assert.Equal(1, options.EffectiveMetadataMaxConcurrency);
    }

    [Fact]
    public void ConnectionFlagsFollowConfiguredValues()
    {
        var options = new YouTubeOptions
        {
            ProxyUrl = " http://proxy ",
            CookiesFile = " /cookies.txt ",
            YandexMusicPluginUrl = " https://plugins.example/yandex.whl ",
        };

        Assert.True(options.HasProxy);
        Assert.True(options.HasCookies);
        Assert.True(options.HasYandexMusicPluginUrl);
    }

    [Fact]
    public void EmptyYandexMusicPluginUrlDisablesFlag()
    {
        var options = new YouTubeOptions { YandexMusicPluginUrl = " " };

        Assert.False(options.HasYandexMusicPluginUrl);
    }
}
