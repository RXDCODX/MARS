using System.Diagnostics.CodeAnalysis;
using System.IO;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.Gateway;

public interface IDiscordGatewayService
{
    bool IsConnected { get; }
    DiscordClient? Client { get; }

    /// <summary>
    /// Поколение подключения: увеличивается при каждом успешном подключении,
    /// переподключении и смене сессии, чтобы устаревшие сигналы пробы не
    /// применялись к уже другому соединению.
    /// </summary>
    long ConnectionGeneration { get; }

    /// <summary>
    /// Голосовой канал, в котором сейчас находится пользователь, или
    /// <c>null</c>, если он не в голосе или состояние ещё не пришло.
    /// </summary>
    ulong? GetUserVoiceChannelId(ulong userId);

    /// <summary>Гильдия, которой принадлежит канал, или <c>null</c>.</summary>
    ulong? GetGuildIdWithChannel(ulong channelId);

    /// <summary>
    /// Просит Discord отключить бота от голосового канала гильдии.
    /// </summary>
    /// <remarks>
    /// Выход выполняется состоянием голоса с <c>channel_id = null</c>: бот не
    /// держит собственную медиа-сессию, медиа отправляет Lavalink, поэтому
    /// gateway-состояние нужно обновить вручную.
    /// </remarks>
    Task SendVoiceLeaveAsync(ulong guildId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Просит Discord подключить бота к голосовому каналу и возвращает voice-сессию,
    /// которую нужно передать узлу Lavalink.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Бот не создаёт собственную медиа-сессию и не вызывает
    /// <c>DiscordChannel.ConnectAsync()</c>: медиа отправляет Lavalink. Поэтому
    /// gateway-состояние голоса обновляется вручную — op 4
    /// <c>VOICE_STATE_UPDATE</c> с <c>{ guild_id, channel_id, self_mute, self_deaf }</c>,
    /// после чего Discord присылает два события:
    /// <c>VOICE_STATE_UPDATE</c> (наш <c>SessionId</c>) и
    /// <c>VOICE_SERVER_UPDATE</c> (<c>Endpoint</c> и <c>Token</c>).
    /// </para>
    /// <para>
    /// <paramref name="channelId"/> обязателен: Lavalink 4.2+ включает DAVE (E2EE)
    /// и отклоняет voice update без канала, потому что не может определить,
    /// для какого канала выводить ключи шифрования. Полученные
    /// <see cref="DiscordVoiceSession.SessionId"/>, <see cref="DiscordVoiceSession.Token"/>
    /// и <see cref="DiscordVoiceSession.Endpoint"/> передаются узлу вместе с
    /// <paramref name="guildId"/> и <paramref name="channelId"/>.
    /// </para>
    /// <para>
    /// Ожидание обоих событий ограничено 20 секундами. Повторный вызов для того же
    /// канала возвращает сессию из кэша, если она моложе 30 секунд, иначе
    /// присоединяется к уже идущему ожиданию. Пока вход в канал гильдии не
    /// завершён, параллельный вход в <b>другой</b> канал той же гильдии
    /// отклоняется (<c>null</c>): подмена ожидания оставила бы первого
    /// вызывающего без событий. По таймауту возвращается <c>null</c> без
    /// раскрытия token и endpoint в логах.
    /// </para>
    /// </remarks>
    /// <returns>Voice-сессия или <c>null</c>, если Discord не подтвердил вход.</returns>
    Task<DiscordVoiceSession?> JoinVoiceChannelAsync(
        ulong guildId,
        ulong channelId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Последняя полученная voice-сессия гильдии, пока бот находится в канале.
    /// </summary>
    /// <remarks>
    /// В отличие от 30-секундного кэша <see cref="JoinVoiceChannelAsync"/>,
    /// запись живёт до выхода из канала. После переподключения узла Lavalink
    /// token/endpoint остаются действительными, и эту сессию можно передать
    /// новой сессии узла без повторного op 4: Discord не присылает новую пару
    /// событий, пока бот уже сидит в том же канале.
    /// </remarks>
    DiscordVoiceSession? GetCachedVoiceSession(ulong guildId);

    /// <summary>
    /// Забывает закэшированную voice-сессию гильдии: следующий
    /// <see cref="JoinVoiceChannelAsync"/> отправит op 4 заново и дождётся
    /// свежих <c>token</c> и <c>endpoint</c>, а не отдаст сессию из кэша.
    /// </summary>
    /// <remarks>
    /// Нужно при выходе из канала и при восстановлении после переподключения
    /// узла Lavalink, когда узел отверг последнюю voice-сессию.
    /// </remarks>
    void ClearVoiceSessionCache(ulong guildId);

    void RegisterMessageCreatedHandler(Func<DiscordClient, MessageCreatedEventArgs, Task> handler);
    void RegisterVoiceStateUpdatedHandler(
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task> handler
    );
    void RegisterInteractionCreatedHandler(
        Func<DiscordClient, InteractionCreatedEventArgs, Task> handler
    );
    void RegisterComponentInteractionCreatedHandler(
        Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task> handler
    );

    /// <summary>Хук успешного подключения или переподключения gateway.</summary>
    void RegisterConnectionEstablishedHandler(Func<Task> handler);

    /// <summary>Диагностический снимок подключения gateway.</summary>
    DiscordGatewayStatusSnapshot GetGatewayStatus();

    /// <summary>
    /// Ручное переподключение с полным пересозданием клиента. Параллельные
    /// запросы коалесцируются и ждут один результат.
    /// </summary>
    Task<DiscordReconnectResult> ReconnectWithRebuildAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>Отмечает жизнь клиента поколения <paramref name="expectedGeneration"/> после успешной пробы.</summary>
    void NotifyHealthProbeSucceeded(long expectedGeneration);

    /// <summary>
    /// Фиксирует провал пробы для поколения <paramref name="expectedGeneration"/>
    /// и запускает восстановление gateway; устаревшее поколение игнорируется.
    /// </summary>
    void NotifyHealthProbeFailed(long expectedGeneration, string? error = null);

    /// <summary>
    /// Фиксирует 401 пробы для поколения <paramref name="expectedGeneration"/>:
    /// gateway переводится в Faulted с пересозданием; устаревшее поколение игнорируется.
    /// </summary>
    void NotifyHealthProbeUnauthorized(long expectedGeneration, string? error = null);

    Task<DiscordClient?> EnsureConnectedAsync(CancellationToken cancellationToken = default);
    Task<DiscordOperationResult> SendMessageAsync(
        ulong channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    /// <summary>Отправляет сообщение ответом на указанное сообщение канала.</summary>
    Task<DiscordOperationResult> SendReplyAsync(
        ulong channelId,
        string message,
        ulong replyToMessageId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Удаляет сообщение канала. Отсутствие прав или уже удалённое сообщение —
    /// штатный неуспех <see cref="DiscordOperationResult"/>, а не исключение.
    /// </summary>
    Task<DiscordOperationResult> DeleteMessageAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Сообщения канала: последние <paramref name="limit"/> или, если
    /// <paramref name="afterMessageId"/> задан, следующие за ним. Новые первыми,
    /// как их отдаёт Discord. Если клиент ещё не подключён, бросает исключение:
    /// пустой список нельзя отличить от канала без сообщений.
    /// </summary>
    Task<IReadOnlyList<DiscordHistoryMessage>> GetChannelMessagesAsync(
        ulong channelId,
        ulong afterMessageId,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Есть ли в канале ответ бота на сообщение. Нужен догону после рестарта:
    /// дедуп в памяти умирает вместе с процессом, а отправленный ответ остаётся.
    /// </summary>
    Task<bool> HasOwnReplyAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Текстовые каналы всех гильдий бота. Пустой список, если клиент ещё
    /// не подключён.
    /// </summary>
    Task<IReadOnlyList<DiscordChannelOption>> ListGuildTextChannelsAsync(
        CancellationToken cancellationToken = default
    );

    Task<DiscordOperationResult> SendFileAsync(
        ulong channelId,
        Stream stream,
        string fileName,
        string? caption,
        ulong replyToMessageId,
        int kind,
        CancellationToken cancellationToken = default
    );
}
