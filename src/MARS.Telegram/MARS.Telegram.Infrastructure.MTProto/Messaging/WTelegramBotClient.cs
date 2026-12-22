using System.Diagnostics.CodeAnalysis;
using MARS.Telegram.Infrastructure.MTProto.Models;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.Messaging;

/// <summary>
/// Тонкая обёртка над <see cref="WTelegramClient"/>: переадресует вызовы
/// <see cref="IWTelegramBotClient"/> настоящему клиенту.
/// </summary>
/// <remarks>
/// Осмысленной логики здесь нет: переподключение, таймауты и повтор живут в
/// владельце подключения и в фасаде <see cref="WTelegramBotConnection"/>. Обёртка
/// существует ровно для того, чтобы эти места можно было проверить заглушкой, а
/// не живым Telegram.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class WTelegramBotClient(WTelegramClient client) : IWTelegramBotClient
{
    /// <inheritdoc />
    public async Task DownloadFileAsync(
        Document document,
        Stream output,
        CancellationToken cancellationToken = default
    ) => await client.DownloadFileAsync(document, output);

    /// <inheritdoc />
    public async Task<Storage_FileType> DownloadFileAsync(
        Photo photo,
        Stream output,
        PhotoSize size,
        CancellationToken cancellationToken = default
    ) => await client.DownloadFileAsync(photo, output, size);

    /// <inheritdoc />
    public async Task SendTextAsync(
        InputPeer peer,
        string text,
        MessageEntity[]? entities,
        CancellationToken cancellationToken = default
    ) =>
        await client.SendMessageAsync(
            peer,
            text,
            media: null,
            reply_to_msg_id: 0,
            entities,
            schedule_date: default,
            preview: global::WTelegram.Client.LinkPreview.Disabled
        );

    /// <inheritdoc />
    public async Task SendReplyTextAsync(
        InputPeer peer,
        string text,
        int replyToMessageId,
        MessageEntity[]? entities = null,
        CancellationToken cancellationToken = default
    ) =>
        await client.SendMessageAsync(
            peer,
            text,
            media: null,
            reply_to_msg_id: replyToMessageId,
            entities,
            schedule_date: default,
            preview: global::WTelegram.Client.LinkPreview.Disabled
        );

    /// <inheritdoc />
    public async Task DeleteMessagesAsync(
        InputPeer peer,
        IReadOnlyList<int> messageIds,
        CancellationToken cancellationToken = default
    ) =>
        // Хелпер WTelegram удаляет сообщения у всех участников, отдельного revoke нет.
        await client.DeleteMessages(peer, messageIds.ToArray());

    /// <inheritdoc />
    public async Task<InputFileBase> UploadFileAsync(Stream stream, string fileName) =>
        await client.UploadFileAsync(stream, fileName);

    /// <inheritdoc />
    public async Task SendMediaAsync(
        InputPeer peer,
        InputMedia media,
        string caption,
        MessageEntity[]? entities,
        long replyToMessageId,
        CancellationToken cancellationToken = default
    ) =>
        await client.SendMessageAsync(
            peer,
            caption ?? string.Empty,
            media,
            reply_to_msg_id: (int)replyToMessageId,
            entities,
            schedule_date: default,
            preview: global::WTelegram.Client.LinkPreview.Disabled
        );

    /// <inheritdoc />
    public async Task ForwardAsync(
        InputPeer from,
        int messageId,
        InputPeer to,
        CancellationToken cancellationToken = default
    ) => await client.ForwardMessagesAsync(from, [messageId], to);

    /// <inheritdoc />
    public async Task<InputPeerChannel?> ResolveChannelAsync(
        long channelId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            // Ботам разрешён нулевой хеш: Channels_GetChannels с нулевым хешем
            // возвращает реальный access_hash канала, если бот в нём участвует.
            var input = new InputChannel(channelId, 0);
            var result = await client.Channels_GetChannels(input);
            if (result.chats.TryGetValue(channelId, out var chat) && chat is Channel channel)
            {
                return new InputPeerChannel(channel.id, channel.access_hash);
            }

            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Best-effort resolve: канал мог быть недоступен боту — считаем неразрешённым.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<TelegramUserProfile?> GetUserAsync(
        long userId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var users = await client.Users_GetUsers(new InputUser(userId, 0));
            var user = users.OfType<User>().FirstOrDefault();
            return user is null ? null : ToProfile(user);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Пользователь мог не встречаться боту: для алерта это не повод
            // отменять отправку, имя подставится из базы.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<byte[]?> DownloadProfilePhotoAsync(
        long userId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var users = await client.Users_GetUsers(new InputUser(userId, 0));
            var user = users
                .OfType<User>()
                .FirstOrDefault(candidate => candidate.photo is not null);
            if (user is null)
            {
                return null;
            }

            await using var stream = new MemoryStream();
            var fileType = await client.DownloadProfilePhotoAsync(user, stream, big: false);
            return fileType == 0 || stream.Length == 0 ? null : stream.ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Best-effort download: фото может отсутствовать или клиент его не отдал.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TelegramUserProfile>> GetChannelParticipantsAsync(
        InputPeerChannel channel,
        CancellationToken cancellationToken = default
    )
    {
        const int pageSize = 200;
        var input = new InputChannel(channel.channel_id, channel.access_hash);
        var result = new List<TelegramUserProfile>();
        var offset = 0;

        while (true)
        {
            var page = await client.Channels_GetParticipants(
                input,
                new ChannelParticipantsSearch { q = string.Empty },
                offset,
                pageSize,
                0
            );
            if (page is null)
            {
                break;
            }

            foreach (var user in page.users.Values)
            {
                if (user.flags.HasFlag(User.Flags.bot) || user.flags.HasFlag(User.Flags.deleted))
                {
                    continue;
                }

                result.Add(ToProfile(user));
            }

            if (page.participants.Length < pageSize)
            {
                break;
            }

            offset += page.participants.Length;
        }

        return result;
    }

    /// <inheritdoc />
    public async Task SendReactionAsync(
        InputPeer peer,
        int messageId,
        string emoji,
        CancellationToken cancellationToken = default
    ) =>
        await client.Messages_SendReaction(
            peer,
            messageId,
            [new ReactionEmoji { emoticon = emoji }],
            big: false,
            add_to_recent: false
        );

    /// <inheritdoc />
    public async Task Updates_GetState() => await client.Updates_GetState();

    /// <inheritdoc />
    public async Task SetInlineResults(
        long queryId,
        InputBotInlineResultBase[] results,
        int cacheTimeSeconds
    ) =>
        await client.Messages_SetInlineBotResults(
            queryId,
            results,
            cache_time: cacheTimeSeconds,
            next_offset: string.Empty,
            switch_pm: null,
            switch_webview: null,
            gallery: false,
            private_: true
        );

    /// <inheritdoc />
    public void Dispose() => client.Dispose();

    private static TelegramUserProfile ToProfile(User user)
    {
        var userName = string.IsNullOrWhiteSpace(user.username)
            ? $"{user.first_name} {user.last_name}".Trim()
            : "@" + user.username;

        if (string.IsNullOrWhiteSpace(userName))
        {
            userName = user.id.ToString();
        }

        return new TelegramUserProfile(
            user.id,
            userName,
            user.username,
            user.flags.HasFlag(User.Flags.bot),
            user.first_name,
            user.last_name
        );
    }
}
