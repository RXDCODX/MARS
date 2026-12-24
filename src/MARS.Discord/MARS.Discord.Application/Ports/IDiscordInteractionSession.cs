namespace MARS.Discord.Application.Ports;

/// <summary>
/// Отложенный ответ на interaction Discord. Токен interaction остаётся внутри
/// реализации этого интерфейса в MARS.Discord и не покидает процесс.
/// </summary>
public interface IDiscordInteractionSession
{
    Task DeferAsync(CancellationToken cancellationToken);

    Task EditOriginalResponseAsync(string text, CancellationToken cancellationToken);

    Task CreateFollowupFileAsync(
        Stream content,
        string fileName,
        string? caption,
        CancellationToken cancellationToken
    );
}
