using static MARS.Shared.Constants.Platform.ServiceEndpointsConstants;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;

public class ServiceEndpoints
{
    public string TwitchCore { get; set; } = "http://twitch-core:8080";
    public string WaifuGacha { get; set; } = "http://waifu-gacha:8080";
    public string Shikimori { get; set; } = "http://shikimori:8080";
    public string Settings { get; set; } = "http://settings:8080";
    public string Telegram { get; set; } = "http://telegram:8080";
    public string Discord { get; set; } = "http://discord:8080";
    public string Commands { get; set; } = "http://commands:8080";
    public string SoundRequest { get; set; } = "http://sound-request:8080";
    public string TTS { get; set; } = "http://tts:8080";
    public string OBS { get; set; } = "http://obs:8080";
    public string Alerts { get; set; } = "http://alerts:8080";
    public string Scoreboard { get; set; } = "http://scoreboard:8080";
    public string MediaStorage { get; set; } = "http://media-storage:8080";
    public string Admin { get; set; } = "http://admin:8080";
    public string Steam { get; set; } = "http://steam:8080";
    public string Tekken { get; set; } = "http://tekken:8080";
}
