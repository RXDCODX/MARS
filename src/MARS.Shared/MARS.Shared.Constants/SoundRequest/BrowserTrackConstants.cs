namespace MARS.Shared.Constants.SoundRequest;

/// <summary>
/// Параметры недолговечного отчёта о треке, который играет в браузере.
/// </summary>
public static class BrowserTrackConstants
{
    public const string SourceYouTube = "youtube";
    public const string SourceYandexMusic = "yandex-music";
    public const string SourceSoundCloud = "soundcloud";

    public const int TtlSeconds = 30;
    public const int SweepIntervalMilliseconds = 1000;
    public const int MaxRequestBytes = 8 * 1024;
    public const int MaxTabIdLength = 64;
    public const int MaxTextLength = 512;
    public const int MaxUrlLength = 2048;
    public const double MaxDurationSeconds = 7 * 24 * 60 * 60;
    public const double MaxPositionSeconds = 7 * 24 * 60 * 60;
}
