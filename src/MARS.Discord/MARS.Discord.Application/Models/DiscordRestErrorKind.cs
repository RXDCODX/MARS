namespace MARS.Discord.Application.Models;

/// <summary>Классификация ошибок REST Discord API для проверки техканала.</summary>
public enum DiscordRestErrorKind
{
    None,
    Unauthorized,
    ChannelAccessDenied,
    Network,
    ServerError,
    Unknown,
}
