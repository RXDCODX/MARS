namespace MARS.Discord.Application.Models;

/// <summary>Результат удаления проверочного сообщения через REST Discord API.</summary>
public sealed record DiscordProbeDeleteResult(
    bool Success,
    DiscordRestErrorKind ErrorKind,
    string? Error
)
{
    public static DiscordProbeDeleteResult Ok() => new(true, DiscordRestErrorKind.None, null);

    public static DiscordProbeDeleteResult Fail(DiscordRestErrorKind kind, string error) =>
        new(false, kind, error);
}
