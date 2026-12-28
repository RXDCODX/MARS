namespace MARS.Discord.Application.Models;

/// <summary>Результат отправки проверочного сообщения через REST Discord API.</summary>
public sealed record DiscordProbeSendResult(
    bool Success,
    ulong MessageId,
    DiscordRestErrorKind ErrorKind,
    string? Error
)
{
    public static DiscordProbeSendResult Ok(ulong messageId) =>
        new(true, messageId, DiscordRestErrorKind.None, null);

    public static DiscordProbeSendResult Fail(DiscordRestErrorKind kind, string error) =>
        new(false, 0, kind, error);
}
