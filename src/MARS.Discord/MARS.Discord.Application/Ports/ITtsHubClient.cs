using MARS.Discord.Application.Models;
using MARS.Shared.Contracts.TTS;

namespace MARS.Discord.Application.Ports;

/// <summary>
/// Клиент SignalR-хаба TTS. Пока соединение открыто, TTS считает Discord
/// слушателем и синтезирует речь; аудио приходит теми же событиями, что и в
/// браузерный плеер.
/// </summary>
public interface ITtsHubClient
{
    /// <summary>Соединение с хабом установлено.</summary>
    bool IsConnected { get; }

    /// <summary>
    /// Готовая фраза из хаба: WAV и его длительность. Lavalink скачивает WAV
    /// по URL, поэтому релей сохраняет его в буфере и передаёт узлу ссылку.
    /// </summary>
    event Action<TtsAudioReadyMessage>? AudioReceived;

    /// <summary>Общий mute/stop в плеере TTS: нужно немедленно замолчать.</summary>
    event Action? Stopped;

    /// <summary>Изменилось состояние общего плеера. Громкость пока не применяется.</summary>
    event Action<bool>? StateChanged;

    /// <summary>
    /// Соединение восстановлено после обрыва. Состояние плеера за время обрыва
    /// могло измениться, поэтому его нужно запросить заново.
    /// </summary>
    event Action? Reconnected;

    /// <summary>
    /// Устанавливает соединение. Возвращает <c>true</c>, если соединение было
    /// открыто этим вызовом: тогда вызывающий должен запросить состояние,
    /// потому что прошлые широковещательные события он пропустил.
    /// </summary>
    Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Закрывает соединение. Повторный вызов безопасен.</summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Текущее состояние плеера. <c>null</c> — хаб недоступен; вызывающий
    /// сохраняет последнее известное состояние.
    /// </summary>
    Task<TtsPlaybackState?> GetStateAsync(CancellationToken cancellationToken = default);
}
