namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Клиент узла Lavalink v4. Узел отправляет медиа в голосовой канал Discord,
/// бот передаёт ему voice-сессию и команды воспроизведения.
/// </summary>
/// <remarks>
/// В Lavalink v4 WebSocket используется только для приёма событий
/// (<c>ready</c>, <c>playerUpdate</c>, <c>event</c>, <c>stats</c>).
/// Управление плеером выполняется по REST:
/// <c>PATCH /v4/sessions/{sessionId}/players/{guildId}</c>.
/// </remarks>
public interface ILavalinkNodeClient
{
    /// <summary>
    /// WebSocket открыт и узел прислал <c>ready</c> с sessionId.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// sessionId текущей сессии узла; <c>null</c>, пока узел не прислал <c>ready</c>.
    /// Это идентификатор сессии Lavalink, а не голосовой сессии Discord.
    /// </summary>
    string? SessionId { get; }

    /// <summary>
    /// Узел прислал <c>ready</c> и готов принимать команды.
    /// </summary>
    /// <remarks>
    /// Событие срабатывает на каждый <c>ready</c>, включая переподключение.
    /// После переподключения <see cref="SessionId"/> другой, а плееры прошлой
    /// сессии узел потерял: подписчик должен пересоздать плеер и заново
    /// передать voice-сессию Discord.
    /// </remarks>
    event Action<string>? NodeReady;

    /// <summary>
    /// Трек на плеере гильдии закончился или был прерван (<c>TrackEndEvent</c>).
    /// </summary>
    event Action<LavalinkTrackEndEvent>? TrackEnded;

    /// <summary>
    /// Открывает соединение с узлом и ждёт сообщение <c>ready</c>.
    /// При обрыве соединение восстанавливается в фоне.
    /// </summary>
    /// <returns><c>true</c>, если узел готов принимать команды.</returns>
    Task<bool> ConnectAsync(string botUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Передаёт узлу voice-сессию Discord без channelId.
    /// </summary>
    /// <remarks>
    /// Lavalink 4.2+ (DAVE) требует channelId и отклонит такой запрос.
    /// Для актуального узла используйте перегрузку с <paramref name="channelId"/>.
    /// </remarks>
    Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Передаёт узлу voice-сессию Discord. <paramref name="channelId"/> обязателен
    /// для Lavalink 4.2+ с поддержкой DAVE.
    /// </summary>
    Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        ulong channelId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Загружает трек по URL или поисковому префиксу и возвращает encoded-строку.
    /// <c>null</c> — узел не нашёл трек, вернул playlist/search или ошибку.
    /// </summary>
    Task<string?> LoadTrackAsync(string url, CancellationToken cancellationToken = default);

    /// <summary>
    /// Запускает воспроизведение ранее загруженного трека.
    /// </summary>
    Task PlayAsync(
        ulong guildId,
        string encodedTrack,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Останавливает воспроизведение, не уничтожая плеер.
    /// </summary>
    Task StopAsync(ulong guildId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Уничтожает плеер и освобождает голосовое соединение узла.
    /// </summary>
    Task DestroyAsync(ulong guildId, CancellationToken cancellationToken = default);
}
