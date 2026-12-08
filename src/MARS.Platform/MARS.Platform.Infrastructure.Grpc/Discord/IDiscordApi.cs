using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Platform.Infrastructure.Grpc.Discord;

public interface IDiscordApi
{
    Task SendMessageAsync(
        string channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    Task SendFileAsync(
        ProtoDiscord.DiscordFileSendRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Отправляет озвученный TTS WAV в голосовой канал Discord.
    /// </summary>
    /// <remarks>
    /// Возврат означает только приём запроса: сервер подтверждает постановку в
    /// очередь и сам решает, играть ли аудио при текущей маршрутизации.
    /// </remarks>
    Task PlaySpeechAsync(byte[] wav, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Спрашивает, может ли Discord сейчас воспроизводить речь.
    /// </summary>
    Task<bool> GetSpeechRoutingEnabledAsync(CancellationToken cancellationToken = default);
}
