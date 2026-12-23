using static MARS.Shared.Constants.SoundRequest.SoundRequestConfigurationConstants;

namespace MARS.SoundRequest.Application.Configuration;

public class SoundRequestConfiguration
{
    public string[] EnabledPlatforms { get; set; } =
    ["YouTube", "SoundCloud", "YandexMusic", "Spotify"];
}
