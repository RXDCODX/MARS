using MARS.TTS.Application.Ports;

namespace MARS.TTS.Application.Services;

/// <summary>
/// Сводит двух независимых получателей TTS в один ответ.
/// </summary>
/// <remarks>
/// Счётчик хаба локальный и дешёвый, поэтому проверяется первым. Состояние
/// Discord живёт в другом сервисе и спрашивается только когда браузерных
/// плееров нет — иначе каждое сообщение чата стоило бы лишнего gRPC-вызова.
/// </remarks>
public sealed class TtsPlaybackAvailability(
    ITtsHubPresence hubPresence,
    ITtsDiscordRelay discordRelay
) : ITtsPlaybackAvailability
{
    public bool HasBrowserPlayers => hubPresence.ConnectedClients > 0;

    public Task<bool> HasListenersAsync(CancellationToken cancellationToken = default) =>
        HasBrowserPlayers ? Task.FromResult(true) : discordRelay.IsActiveAsync(cancellationToken);
}
