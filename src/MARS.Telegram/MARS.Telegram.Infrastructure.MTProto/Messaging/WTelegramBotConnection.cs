using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.Messaging;

/// <summary>
/// Стабильная поверхность бота для обработчиков: переживает переподключение.
/// </summary>
/// <remarks>
/// <para>
/// Раньше обёртка держала один <c>WTelegramClient</c>. После обрыва транспорта
/// этот экземпляр оставался мёртвым навсегда: отправка падала мгновенно, а
/// входящие обновления не приходили — так бот один раз молчал девятнадцать
/// часов. Теперь экземпляром владеет цикл подключения, а обёртка берёт текущий
/// на каждый вызов.
/// </para>
/// <para>
/// Транспортный сбой отправки сообщается владельцу, затем вызов повторяется один
/// раз уже на новом клиенте. Повторяется только отправка: у неё известен
/// результат — «не ушло», тогда как у нашего собственного таймаута результат
/// неизвестен, и повтор мог бы продублировать сообщение.
/// </para>
/// <para>
/// <see cref="Dispose"/> ничего не делает: клиентом владеет цикл, и закрытие
/// фасада обработчиком не должно отключать бота у остальных.
/// </para>
/// </remarks>
public sealed class WTelegramBotConnection(
    TelegramConnectionOwner<IWTelegramBotClient> owner,
    IOptions<TelegramConnectionOptions> options,
    ILogger<WTelegramBotConnection> logger
) : ITelegramBotConnection
{
    private int CallTimeoutSeconds => options.Value.CallTimeoutSeconds;

    private int MediaCallTimeoutSeconds => options.Value.MediaCallTimeoutSeconds;

    /// <inheritdoc />
    public Task DownloadFileAsync(
        Document document,
        Stream output,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.DownloadFileAsync(document, output, token),
            MediaCallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task<Storage_FileType> DownloadFileAsync(
        Photo photo,
        Stream output,
        PhotoSize size,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.DownloadFileAsync(photo, output, size, token),
            MediaCallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task SendTextAsync(
        InputPeer peer,
        string text,
        MessageEntity[]? entities,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) => client.SendTextAsync(peer, text, entities, token),
            cancellationToken
        );

    /// <inheritdoc />
    public Task SendReplyTextAsync(
        InputPeer peer,
        string text,
        int replyToMessageId,
        MessageEntity[]? entities = null,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) =>
                client.SendReplyTextAsync(peer, text, replyToMessageId, entities, token),
            cancellationToken
        );

    /// <inheritdoc />
    public Task DeleteMessagesAsync(
        InputPeer peer,
        IReadOnlyList<int> messageIds,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) => client.DeleteMessagesAsync(peer, messageIds, token),
            cancellationToken
        );

    /// <inheritdoc />
    public Task ForwardAsync(
        InputPeer from,
        int messageId,
        InputPeer to,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) => client.ForwardAsync(from, messageId, to, token),
            cancellationToken
        );

    /// <inheritdoc />
    public Task<InputFileBase> UploadFileAsync(Stream stream, string fileName) =>
        RunWithoutRetryAsync(
            (client, _) => client.UploadFileAsync(stream, fileName),
            MediaCallTimeoutSeconds,
            CancellationToken.None
        );

    /// <inheritdoc />
    public Task SendMediaAsync(
        InputPeer peer,
        InputMedia media,
        string caption,
        MessageEntity[]? entities,
        long replyToMessageId,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) =>
                client.SendMediaAsync(peer, media, caption, entities, replyToMessageId, token),
            cancellationToken,
            MediaCallTimeoutSeconds
        );

    /// <inheritdoc />
    public Task<InputPeerChannel?> ResolveChannelAsync(
        long channelId,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.ResolveChannelAsync(channelId, token),
            CallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task<TelegramUserProfile?> GetUserAsync(
        long userId,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.GetUserAsync(userId, token),
            CallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task<byte[]?> DownloadProfilePhotoAsync(
        long userId,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.DownloadProfilePhotoAsync(userId, token),
            MediaCallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task<IReadOnlyList<TelegramUserProfile>> GetChannelParticipantsAsync(
        InputPeerChannel channel,
        CancellationToken cancellationToken = default
    ) =>
        RunWithoutRetryAsync(
            (client, token) => client.GetChannelParticipantsAsync(channel, token),
            MediaCallTimeoutSeconds,
            cancellationToken
        );

    /// <inheritdoc />
    public Task SendReactionAsync(
        InputPeer peer,
        int messageId,
        string emoji,
        CancellationToken cancellationToken = default
    ) =>
        SendWithRetryAsync(
            (client, token) => client.SendReactionAsync(peer, messageId, emoji, token),
            cancellationToken
        );

    /// <inheritdoc />
    public void Dispose()
    {
        // Клиентом владеет цикл подключения: закрытие фасада обработчиком
        // отключило бы бота у всех остальных потребителей.
    }

    /// <summary>
    /// Отправка с восстановлением: транспортный сбой сообщается владельцу, затем
    /// вызов повторяется один раз на новом клиенте.
    /// </summary>
    private async Task SendWithRetryAsync(
        Func<IWTelegramBotClient, CancellationToken, Task> call,
        CancellationToken cancellationToken,
        int? timeoutSeconds = null
    )
    {
        var timeout = timeoutSeconds ?? CallTimeoutSeconds;
        var client = await AcquireAsync(timeout, cancellationToken);

        try
        {
            await RunAsync(token => call(client, token), timeout, cancellationToken);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            logger.LogWarning(
                exception,
                "Отправка ботом прервана транспортом, повторяю после переподключения"
            );

            owner.NotifyOperationFailed(exception);

            var reconnected = await WaitForReplacementAsync(client, timeout, cancellationToken);

            await RunAsync(token => call(reconnected, token), timeout, cancellationToken);
        }
    }

    private async Task<T> RunWithoutRetryAsync<T>(
        Func<IWTelegramBotClient, CancellationToken, Task<T>> call,
        int timeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        var client = await AcquireAsync(timeoutSeconds, cancellationToken);

        return await RunAsync(token => call(client, token), timeoutSeconds, cancellationToken);
    }

    private async Task RunWithoutRetryAsync(
        Func<IWTelegramBotClient, CancellationToken, Task> call,
        int timeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        var client = await AcquireAsync(timeoutSeconds, cancellationToken);

        await RunAsync(token => call(client, token), timeoutSeconds, cancellationToken);
    }

    /// <summary>
    /// Берёт текущий клиент, ожидая подключения не дольше отведённого времени:
    /// вызывающие передают <see cref="CancellationToken.None"/>, и без предела
    /// обработчик стоял бы на разорванном подключении.
    /// </summary>
    private Task<IWTelegramBotClient> AcquireAsync(
        int timeoutSeconds,
        CancellationToken cancellationToken
    ) =>
        timeoutSeconds <= 0
            ? owner.WaitForClientAsync(cancellationToken)
            : owner
                .WaitForClientAsync(cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);

    /// <summary>
    /// Ждёт клиента взамен упавшего. Ожидание ограничено тем же пределом, что и
    /// сам вызов: иначе повтор завис бы на недоступном Telegram.
    /// </summary>
    private Task<IWTelegramBotClient> WaitForReplacementAsync(
        IWTelegramBotClient failed,
        int timeoutSeconds,
        CancellationToken cancellationToken
    ) =>
        timeoutSeconds <= 0
            ? owner.WaitForNewClientAsync(failed, cancellationToken)
            : owner
                .WaitForNewClientAsync(failed, cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);

    private async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> call,
        int timeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        if (timeoutSeconds <= 0)
        {
            return await call(cancellationToken);
        }

        return await call(cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
    }

    private async Task RunAsync(
        Func<CancellationToken, Task> call,
        int timeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        if (timeoutSeconds <= 0)
        {
            await call(cancellationToken);

            return;
        }

        await call(cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
    }

    /// <summary>
    /// Стоит ли повторять вызов. Отмена вызывающего и наш собственный таймаут —
    /// не признак мёртвого транспорта: у таймаута результат неизвестен, и повтор
    /// мог бы отправить сообщение дважды.
    /// </summary>
    private static bool IsRecoverable(Exception exception, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && exception is not TimeoutException
        && (
            exception is OperationCanceledException
            || TelegramTransportFailure.IsTransportFailure(exception)
        );
}
