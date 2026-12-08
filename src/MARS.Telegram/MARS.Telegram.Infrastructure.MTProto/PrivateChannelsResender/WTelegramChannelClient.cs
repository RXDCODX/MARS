using TL;

namespace MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;

/// <summary>
/// Тонкая обёртка над <see cref="WTelegramClient"/>: переадресует вызовы
/// <see cref="IWTelegramChannelClient"/> настоящему клиенту.
///
/// Обёртка нужна, чтобы production-код продолжал работать с настоящим клиентом, а
/// тесты подставляли заглушку с тем же интерфейсом. Осмысленной логики здесь нет:
/// все проверки живут в самом сервисе. Необязательные параметры клиента
/// (смещения, даты, разметка) намеренно не вынесены в интерфейс: сервис их не
/// задаёт.
/// </summary>
/// <remarks>
/// Только обрыв связи сообщается владельцу подключения до проброса. Бизнес-отказ
/// RPC (например, <c>MESSAGE_DELETE_FORBIDDEN</c>) и отмена — результат
/// конкретного вызова: транспорт после них жив, и разрывать его нельзя, иначе
/// клиент переподключится, а offset пересылки останется на месте до повторной
/// отправки уже доставленного. Сообщение об ошибке не меняет результат вызова —
/// исключение уходит вызывающему как есть.
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class WTelegramChannelClient(
    WTelegramClient client,
    Action<Exception>? reportFailure = null
) : IWTelegramChannelClient
{
    public event Func<UpdatesBase, Task> OnUpdates
    {
        add => client.OnUpdates += value;
        remove => client.OnUpdates -= value;
    }

    public Task<Messages_Chats> Messages_GetAllChats() =>
        GuardAsync(() => client.Messages_GetAllChats());

    public Task<Messages_MessagesBase?> Messages_GetHistory(
        InputPeer peer,
        int offset_id,
        int add_offset,
        int limit
    ) =>
        GuardAsync(() =>
            client.Messages_GetHistory(peer, offset_id, add_offset: add_offset, limit: limit)
        );

    public Task Messages_SendMedia(
        InputPeer peer,
        InputMedia media,
        string message,
        long random_id
    ) => GuardAsync(() => client.Messages_SendMedia(peer, media, message, random_id: random_id));

    public Task<bool> Messages_MarkDialogUnread(InputDialogPeerBase peer, bool unread = false) =>
        GuardAsync(() => client.Messages_MarkDialogUnread(peer, unread: unread));

    public Task Channels_DeleteMessages(InputChannelBase channel, int[] messageIds) =>
        GuardAsync(() => client.Channels_DeleteMessages(channel, messageIds));

    public Task SendAlbumAsync(InputPeer peer, ICollection<InputMedia> album, string caption) =>
        GuardAsync(() => client.SendAlbumAsync(peer, album, caption));

    public Task<InputFileBase> UploadFileAsync(Stream stream, string fileName) =>
        GuardAsync(() => client.UploadFileAsync(stream, fileName));

    /// <summary>
    /// Авторизован ли клиент: без входа у него нет списка каналов.
    /// </summary>
    public bool IsAuthorized => client.User != null;

    public Task<string> DownloadFileAsync(Document document, Stream output) =>
        GuardAsync(() => client.DownloadFileAsync(document, output));

    /// <summary>Скачивает фото и отдаёт его фактический тип для расширения имени.</summary>
    public Task<Storage_FileType> DownloadFileAsync(Photo photo, Stream output, PhotoSize size) =>
        GuardAsync(() => client.DownloadFileAsync(photo, output, size));

    /// <inheritdoc />
    public Task Updates_GetState() =>
        GuardAsync(async () =>
        {
            await client.Updates_GetState();
        });

    public void Dispose() => client.Dispose();

    private async Task<T> GuardAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception exception) when (TelegramTransportFailure.IsTransportFailure(exception))
        {
            reportFailure?.Invoke(exception);
            throw;
        }
    }

    private async Task GuardAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception exception) when (TelegramTransportFailure.IsTransportFailure(exception))
        {
            reportFailure?.Invoke(exception);
            throw;
        }
    }
}
