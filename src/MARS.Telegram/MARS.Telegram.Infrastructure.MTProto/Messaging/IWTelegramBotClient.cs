using MARS.Telegram.Infrastructure.MTProto.Models;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.Messaging;

/// <summary>
/// Сырой клиент MTProto, которым владеет цикл подключения бота.
/// </summary>
/// <remarks>
/// <para>
/// Отдельный от <see cref="ITelegramBotConnection"/> контракт нужен владельцу
/// подключения: тот оперирует конкретным экземпляром клиента, а обработчики —
/// стабильным фасадом, который после переподключения указывает на новый экземпляр.
/// </para>
/// <para>
/// За интерфейсом — только то, что сервис вызывает на самом деле. Имена
/// параметров повторяют оригинальные: иначе вызовы перестали бы собираться.
/// </para>
/// </remarks>
public interface IWTelegramBotClient : IDisposable
{
    Task DownloadFileAsync(
        Document document,
        Stream output,
        CancellationToken cancellationToken = default
    );

    Task<Storage_FileType> DownloadFileAsync(
        Photo photo,
        Stream output,
        PhotoSize size,
        CancellationToken cancellationToken = default
    );

    Task SendTextAsync(
        InputPeer peer,
        string text,
        MessageEntity[]? entities,
        CancellationToken cancellationToken = default
    );

    Task SendReplyTextAsync(
        InputPeer peer,
        string text,
        int replyToMessageId,
        MessageEntity[]? entities = null,
        CancellationToken cancellationToken = default
    );

    Task DeleteMessagesAsync(
        InputPeer peer,
        IReadOnlyList<int> messageIds,
        CancellationToken cancellationToken = default
    );

    Task ForwardAsync(
        InputPeer from,
        int messageId,
        InputPeer to,
        CancellationToken cancellationToken = default
    );

    Task<InputFileBase> UploadFileAsync(Stream stream, string fileName);

    Task SendMediaAsync(
        InputPeer peer,
        InputMedia media,
        string caption,
        MessageEntity[]? entities,
        long replyToMessageId,
        CancellationToken cancellationToken = default
    );

    Task<InputPeerChannel?> ResolveChannelAsync(
        long channelId,
        CancellationToken cancellationToken = default
    );

    Task<TelegramUserProfile?> GetUserAsync(
        long userId,
        CancellationToken cancellationToken = default
    );

    Task<byte[]?> DownloadProfilePhotoAsync(
        long userId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TelegramUserProfile>> GetChannelParticipantsAsync(
        InputPeerChannel channel,
        CancellationToken cancellationToken = default
    );

    Task SendReactionAsync(
        InputPeer peer,
        int messageId,
        string emoji,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Лёгкая проверка живости подключения: обычный запрос к Telegram, который
    /// отвечает ошибкой, если транспорт или сессия уже мертвы.
    /// </summary>
    Task Updates_GetState();

    /// <summary>Публикует результаты inline-запроса.</summary>
    Task SetInlineResults(long queryId, InputBotInlineResultBase[] results, int cacheTimeSeconds);
}
