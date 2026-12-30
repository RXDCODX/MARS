using static MARS.Shared.Constants.OBS.ObsConfigurationConstants;

namespace MARS.OBS.Application.Configuration;

public class ObsConfiguration
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 4455;
    public string Password { get; set; } = string.Empty;
    public string PauseSceneName { get; set; } = "Pause";
    public string PauseImageSourceName { get; set; } = "__pause_image__";
    public int ScreenshotQuality { get; set; } = 80;
    public string CdpBaseUrl { get; set; } = "http://localhost:9222";
    public string PauseImageHostDirectory { get; set; } = string.Empty;
    public int ReloadIntervalSeconds { get; set; } = 15;
    public int RetryCooldownSeconds { get; set; } = 60;
}
