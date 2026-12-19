namespace MARS.SoundRequest.Application.Configuration;

public class SoundRequestConfiguration
{
    public const string SectionName = "SoundRequest";

    public string[] EnabledPlatforms { get; set; } = ["YouTube", "SoundCloud", "YandexMusic"];
}
