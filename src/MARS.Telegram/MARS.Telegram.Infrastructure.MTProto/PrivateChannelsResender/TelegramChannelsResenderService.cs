using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Telegram.Application.Media;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.MTProto.Media;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TL;
using InputMediaType = TL.InputMedia;
using TLDocument = TL.Document;
using TLMessage = TL.Message;
using TLPhotoSize = TL.PhotoSize;

namespace MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;

/// <summary>
/// Сервис для мониторинга каналов и пересылки медиа контента из forwarded сообщений
/// </summary>
public class TelegramChannelsResenderService(
    ILogger<TelegramChannelsResenderService> logger,
    IWTelegramChannelClientProvider wTelegramClientService,
    IDbContextFactory<ChatDbContext> dbContextFactory,
    IHostApplicationLifetime lifetime
) : BackgroundService
{
    private readonly long[] _monitoredChannels = [-1001803337348, -1001887655244];

    private readonly SemaphoreSlim _attachGate = new(1, 1);
    private readonly object _detachSync = new();

    private IWTelegramChannelClient? _client;
    private CancellationTokenSource? _session;
    private CancellationToken _stoppingToken = CancellationToken.None;

    private readonly ConcurrentDictionary<long, string> _channelTitleCache = new();

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;
        wTelegramClientService.StateChanged += OnConnectionStateChanged;
        lifetime.ApplicationStarted.Register(() => _ = ConnectAsync(stoppingToken));

        return Task.CompletedTask;
    }

    /// <summary>
    /// Смена клиента: на подключении подписываемся на обновления и догоняем
    /// историю, на любом другом состоянии — отписываемся и ничего не делаем.
    /// </summary>
    private void OnConnectionStateChanged(
        TelegramConnectionState state,
        IWTelegramChannelClient? client
    )
    {
        if (state == TelegramConnectionState.Connected && client is not null)
        {
            _ = AttachAsync(client, _stoppingToken);
        }
        else
        {
            Detach();
        }
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            var client = await wTelegramClientService.GetClientAsync(cancellationToken);
            await AttachAsync(client, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось подключиться к Telegram для пересылки каналов");
        }
    }

    /// <summary>
    /// Подписка на обновления и догон пропущенного. Порядок важен: сначала
    /// подписка, потом история — иначе сообщение, пришедшее во время догона,
    /// потерялось бы между концом истории и началом прослушивания. Пересечение
    /// отсекается по <see cref="ChannelProcessingState.OffsetId"/>.
    /// </summary>
    private async Task AttachAsync(
        IWTelegramChannelClient client,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _attachGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (ReferenceEquals(_client, client))
            {
                return;
            }

            if (wTelegramClientService.State != TelegramConnectionState.Connected)
            {
                return;
            }

            DetachCore();
            var session = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            lock (_detachSync)
            {
                _session = session;
                _client = client;
            }

            client.OnUpdates += OnUpdatesReceived;

            await InitializeChannelStatesAsync(session.Token);
            await ProcessExistingMessagesAsync(session.Token);

            logger.LogInformation(
                "Пересылка каналов подключена и слушает обновления: {Channels}",
                string.Join(", ", _monitoredChannels)
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Догон истории прерван отключением от Telegram");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка инициализации пересылки каналов");
        }
        finally
        {
            _attachGate.Release();
        }
    }

    private void Detach()
    {
        CancellationTokenSource? session;
        IWTelegramChannelClient? client;
        lock (_detachSync)
        {
            session = _session;
            _session = null;
            client = _client;
            _client = null;
        }

        session?.Cancel();
        if (client is not null)
        {
            client.OnUpdates -= OnUpdatesReceived;
        }
    }

    private void DetachCore()
    {
        CancellationTokenSource? session;
        IWTelegramChannelClient? client;
        lock (_detachSync)
        {
            session = _session;
            _session = null;
            client = _client;
            _client = null;
        }

        session?.Cancel();
        session?.Dispose();
        if (client is not null)
        {
            client.OnUpdates -= OnUpdatesReceived;
        }
    }

    private async Task ProcessExistingMessagesAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Догон forwarded сообщений от сохранённого OffsetId...");

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        foreach (var channelId in _monitoredChannels)
        {
            try
            {
                var state = await dbContext.ChannelProcessingStates.FindAsync(
                    [channelId],
                    cancellationToken
                );

                if (state == null)
                {
                    continue;
                }

                var inputPeer = GetInputPeerChannel(channelId);
                if (inputPeer == null)
                {
                    logger.LogWarning(
                        "Не удалось получить InputPeer для канала {ChannelId}",
                        channelId
                    );
                    continue;
                }

                logger.LogInformation(
                    "Начинаем обработку канала {ChannelId} с offset_id: {OffsetId}",
                    channelId,
                    state.OffsetId
                );

                var totalProcessed = 0;
                var offsetId = state.OffsetId;
                var maxId = offsetId;
                var hasMoreMessages = true;

                while (hasMoreMessages && !cancellationToken.IsCancellationRequested)
                {
                    var messages = await _client!.Messages_GetHistory(
                        peer: inputPeer,
                        offset_id: offsetId + 100,
                        add_offset: 0,
                        limit: 100
                    );

                    if (messages is null)
                    {
                        break;
                    }

                    var messagesList = (messages as Messages_Messages)?.Messages ?? [];
                    var sortedMessages = messagesList
                        .OfType<TLMessage>()
                        .OrderBy(m => m.ID)
                        .ToList();

                    if (sortedMessages.Count == 0)
                    {
                        break;
                    }

                    var batchProcessedCount = 0;

                    foreach (var message in sortedMessages)
                    {
                        // История пересекается с уже обработанным: после
                        // переподключения Telegram отдаёт и старые сообщения.
                        if (message.ID <= offsetId)
                        {
                            continue;
                        }

                        if (message is { fwd_from: not null, media: not null })
                        {
                            logger.LogInformation(
                                "Найдено forwarded сообщение {MessageId} в канале {ChannelId} из {Source}",
                                message.ID,
                                channelId,
                                GetForwardSourceInfo(message.fwd_from)
                            );

                            // Ошибка пересылки останавливает проход: offset не
                            // двигается, сообщение повторится при следующем
                            // подключении.
                            offsetId = await ProcessForwardedMessageAsync(message, channelId);

                            state.OffsetId = offsetId;
                            state.LastUpdated = DateTime.Now;
                            await dbContext.SaveChangesAsync(cancellationToken);

                            batchProcessedCount++;
                            totalProcessed++;

                            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                        }
                        else
                        {
                            offsetId = message.ID;
                        }
                    }

                    state.OffsetId = offsetId;
                    state.LastUpdated = DateTime.Now;
                    await dbContext.SaveChangesAsync(cancellationToken);

                    var batchMaxId = sortedMessages.Max(m => m.ID);
                    if (batchMaxId <= maxId)
                    {
                        hasMoreMessages = false;
                    }
                    else
                    {
                        maxId = batchMaxId;
                    }

                    logger.LogInformation(
                        "Батч обработан: {BatchCount} forwarded сообщений из {TotalInBatch} проверенных. Всего обработано: {Total}",
                        batchProcessedCount,
                        sortedMessages.Count,
                        totalProcessed
                    );
                }

                logger.LogInformation(
                    "Завершена обработка канала {ChannelId}. Всего обработано forwarded сообщений: {Total}",
                    channelId,
                    totalProcessed
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Ошибка при обработке существующих сообщений в канале {ChannelId}",
                    channelId
                );
            }
        }

        logger.LogInformation("Догон существующих forwarded сообщений завершён");
    }

    private async Task InitializeChannelStatesAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        foreach (var channelId in _monitoredChannels)
        {
            var state = await dbContext.ChannelProcessingStates.FindAsync(
                [channelId],
                cancellationToken
            );

            if (state == null)
            {
                state = new ChannelProcessingState
                {
                    ChannelId = channelId,
                    OffsetId = 0,
                    LastUpdated = DateTime.Now,
                };

                dbContext.ChannelProcessingStates.Add(state);
                await dbContext.SaveChangesAsync(cancellationToken);

                logger.LogInformation("Создано новое состояние для канала {ChannelId}", channelId);
            }
        }
    }

    private async Task OnUpdatesReceived(IObject updates)
    {
        try
        {
            if (updates is not Updates updatesList)
            {
                return;
            }

            foreach (var update in updatesList.UpdateList)
            {
                if (update is UpdateNewChannelMessage channelMessage)
                {
                    await ProcessChannelMessageAsync(channelMessage);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обработке обновлений");
        }
    }

    private async Task ProcessChannelMessageAsync(UpdateNewChannelMessage update)
    {
        try
        {
            if (update.message is not TLMessage message)
            {
                return;
            }

            var peer = message.Peer;
            var channelId = peer switch
            {
                PeerChannel peerChannel => -1000000000000 - peerChannel.channel_id,
                _ => 0L,
            };

            if (!Enumerable.Contains(_monitoredChannels, channelId))
            {
                return;
            }

            await using var dbContext = await dbContextFactory.CreateDbContextAsync();
            var state = await dbContext.ChannelProcessingStates.FindAsync(channelId);

            if (state == null)
            {
                return;
            }

            // Догон истории и подписка на обновления пересекаются: сообщение,
            // пришедшее во время догона, могло быть обработано дважды.
            if (message.ID <= state.OffsetId)
            {
                return;
            }

            logger.LogInformation(
                "Новое сообщение {MessageId} в канале {ChannelId}",
                message.ID,
                channelId
            );

            var processedId = message.ID;

            if (message.fwd_from != null)
            {
                logger.LogInformation(
                    "Обнаружено пересланное сообщение {MessageId} из {SourceInfo}",
                    message.ID,
                    GetForwardSourceInfo(message.fwd_from)
                );

                processedId = await ProcessForwardedMessageAsync(message, channelId);
            }

            // Offset двигается только после успешной обработки: при ошибке
            // исключение уходит в catch, и сообщение повторится.
            state.OffsetId = processedId;
            state.LastUpdated = DateTime.Now;
            await dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при обработке сообщения {MessageId}",
                update.message is TLMessage msg ? msg.ID : 0
            );
        }
    }

    /// <summary>
    /// Пересылает одно сообщение и возвращает id, до которого продвинулся offset.
    /// Ошибки не глотаются: вызывающий оставляет offset на месте до повтора.
    /// </summary>
    private async Task<int> ProcessForwardedMessageAsync(TLMessage message, long channelId)
    {
        if (_client == null)
        {
            // Без клиента сообщение не отправлено. Вернуть его id значило бы
            // сдвинуть offset и потерять сообщение навсегда.
            throw new InvalidOperationException(
                $"Нет подключения к Telegram: сообщение {message.ID} не отправлено"
            );
        }

        if (message.grouped_id != 0)
        {
            return await ProcessGroupedMediaAsync(message, channelId);
        }

        if (message.media == null)
        {
            logger.LogInformation("Сообщение {MessageId} не содержит медиа контента", message.ID);
            return message.ID;
        }

        logger.LogInformation(
            "Найден медиа контент в сообщении {MessageId}: {MediaType}",
            message.ID,
            message.media.GetType().Name
        );

        var inputPeer = GetInputPeerChannel(channelId);
        if (inputPeer == null)
        {
            throw new InvalidOperationException(
                $"Не удалось получить InputPeer для канала {channelId}"
            );
        }

        await DownloadAndResendMediaAsync(inputPeer, message);

        await Task.Delay(1000);

        await DeleteMessageAsync(inputPeer, message.ID);

        logger.LogInformation(
            "Медия из сообщения {MessageId} успешно переслано и оригинал удален",
            message.ID
        );

        return message.ID;
    }

    private async Task<int> ProcessGroupedMediaAsync(TLMessage originalMessage, long channelId)
    {
        try
        {
            var inputPeer = GetInputPeerChannel(channelId);
            if (inputPeer == null)
            {
                throw new InvalidOperationException(
                    $"Не удалось получить InputPeer для канала {channelId}"
                );
            }

            var groupedMessages = await FetchGroupedMessagesAsync(
                inputPeer,
                originalMessage.grouped_id,
                originalMessage.ID
            );

            if (groupedMessages.Count == 0)
            {
                logger.LogWarning(
                    "Не удалось найти сообщения группы для grouped_id {GroupedId} (messageId: {MessageId})",
                    originalMessage.grouped_id,
                    originalMessage.ID
                );
                return originalMessage.ID;
            }

            logger.LogInformation(
                "Обнаружена группа медиа с {Count} элементами (grouped_id: {GroupedId})",
                groupedMessages.Count,
                originalMessage.grouped_id
            );

            var inputMedias = new List<InputMediaType>();

            foreach (var msg in groupedMessages)
            {
                if (msg.media != null)
                {
                    var inputMedia = await PrepareMediaForAlbumAsync(msg.media);
                    if (inputMedia != null)
                    {
                        inputMedias.Add(inputMedia);
                    }
                }
            }

            if (inputMedias.Count == 0)
            {
                logger.LogWarning("Не удалось подготовить медиа для отправки");
                return originalMessage.ID;
            }

            var caption = FormatGroupedCaption(originalMessage);

            await _client!.SendAlbumAsync(inputPeer, inputMedias, caption);

            logger.LogInformation("Альбом из {Count} медиа успешно отправлен", inputMedias.Count);

            var messageIds = groupedMessages.Select(m => m.ID).ToArray();
            await DeleteMessagesAsync(inputPeer, messageIds);

            try
            {
                await _client!.Messages_MarkDialogUnread(inputPeer, unread: true);
            }
            catch (Exception ex)
            {
                logger.LogDebug(
                    ex,
                    "Не удалось пометить диалог как непрочитанный для канала {ChannelId}",
                    channelId
                );
            }

            // Offset уходит на последний id альбома: остальные его сообщения
            // придут обновлениями и будут отсечены проверкой message.ID <= OffsetId.
            return messageIds.Max();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при обработке группировки медиа (grouped_id: {GroupedId})",
                originalMessage.grouped_id
            );
            throw;
        }
    }

    private async Task<InputMediaType?> PrepareMediaForAlbumAsync(MessageMedia media)
    {
        if (_client == null)
        {
            return null;
        }

        try
        {
            return media switch
            {
                MessageMediaPhoto { photo: Photo photo } => await PreparePhotoForAlbumAsync(photo),
                MessageMediaDocument { document: TLDocument document } =>
                    await PrepareDocumentForAlbumAsync(document),
                _ => null,
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при подготовке медиа для альбома");
            return null;
        }
    }

    private async Task<InputMediaType?> PreparePhotoForAlbumAsync(Photo photo)
    {
        if (_client == null)
        {
            return null;
        }

        try
        {
            if (photo is PhotoBase photoBase)
            {
                return photoBase;
            }

            var largestSize =
                photo.LargestPhotoSize as TLPhotoSize
                ?? photo
                    .sizes?.OfType<TLPhotoSize>()
                    .OrderByDescending(s => s.FileSize)
                    .FirstOrDefault();

            if (largestSize == null)
            {
                logger.LogWarning("Не удалось найти пригодный размер фото {PhotoId}", photo.id);
                return null;
            }

            var buffer = new byte[Math.Max(1, largestSize.FileSize)];
            await using var stream = new MemoryStream(buffer);
            var fileType = await _client.DownloadFileAsync(photo, stream, largestSize);

            stream.Position = 0;

            var extension = PhotoFileExtensions.FromStorageFileType(fileType);
            var inputFile = await _client.UploadFileAsync(stream, $"photo_{photo.id}{extension}");

            return new InputMediaUploadedPhoto { file = inputFile };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при подготовке фото для альбома");
            return null;
        }
    }

    private async Task<InputMediaType?> PrepareDocumentForAlbumAsync(TLDocument document)
    {
        if (_client == null)
        {
            return null;
        }

        try
        {
            var buffer = new byte[Math.Max(1, document.size)];
            await using var stream = new MemoryStream(buffer);
            await _client.DownloadFileAsync(document, stream);

            stream.Position = 0;

            var fileName = BuildDocumentFileName(document);
            var inputFile = await _client.UploadFileAsync(stream, fileName);
            var attributes = document.attributes.ToArray();

            return new InputMediaUploadedDocument
            {
                file = inputFile,
                mime_type = document.mime_type,
                attributes = attributes,
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при подготовке документа для альбома");
            return null;
        }
    }

    /// <summary>
    /// Имя документа: имя из атрибутов, иначе <c>file_{id}</c>; в обоих случаях
    /// с расширением по MIME, если его ещё нет. Telegram присылает имена без
    /// расширения, и без него получатель не понимает, что за файл.
    /// </summary>
    private static string BuildDocumentFileName(TLDocument document)
    {
        var fileName = document
            .attributes.OfType<DocumentAttributeFilename>()
            .FirstOrDefault()
            ?.file_name;
        var extension = MimeFileExtensions.FromMimeType(document.mime_type);

        if (string.IsNullOrEmpty(fileName))
        {
            return $"file_{document.id}{extension}";
        }

        if (
            !string.IsNullOrEmpty(extension)
            && !fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
        )
        {
            return fileName + extension;
        }

        return fileName;
    }

    private string FormatGroupedCaption(TLMessage originalMessage)
    {
        var originalCaption = string.IsNullOrWhiteSpace(originalMessage.message)
            ? string.Empty
            : originalMessage.message.Trim();

        var timestamp = originalMessage.Date.ToLocalTime();
        var sourceName = "Unknown";
        if (originalMessage.fwd_from != null)
        {
            sourceName = !string.IsNullOrEmpty(originalMessage.fwd_from.from_name)
                ? originalMessage.fwd_from.from_name
                : GetForwardSourceInfo(originalMessage.fwd_from);
        }

        var meta =
            $"(id: {originalMessage.Peer.ID}, from: {sourceName}, date: {timestamp:yyyy-MM-dd HH:mm})";

        return string.IsNullOrEmpty(originalCaption) ? meta : $"{originalCaption}\n{meta}";
    }

    private async Task DeleteMessagesAsync(InputPeerChannel channel, int[] messageIds)
    {
        if (_client == null || messageIds.Length == 0)
        {
            return;
        }

        await _client.Channels_DeleteMessages(channel, messageIds);

        logger.LogInformation("Удалено {Count} сообщений из группы", messageIds.Length);
    }

    private async Task DownloadAndResendMediaAsync(InputPeerChannel channel, TLMessage message)
    {
        if (_client == null || message.media == null)
        {
            return;
        }

        try
        {
            switch (message.media)
            {
                case MessageMediaPhoto { photo: Photo photo }:
                    await DownloadAndResendPhotoAsync(channel, photo, message);
                    break;

                case MessageMediaDocument { document: TLDocument document }:
                    await DownloadAndResendDocumentAsync(channel, document, message);
                    break;

                default:
                    logger.LogWarning(
                        "Неподдерживаемый тип медиа: {MediaType}",
                        message.media.GetType().Name
                    );
                    break;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при скачивании и загрузке медиа");
            throw;
        }
    }

    private async Task DownloadAndResendPhotoAsync(
        InputPeerChannel channel,
        Photo photo,
        TLMessage originalMessage
    )
    {
        if (_client == null)
        {
            return;
        }

        var largestSize =
            photo.LargestPhotoSize as TLPhotoSize
            ?? photo
                .sizes?.OfType<TLPhotoSize>()
                .OrderByDescending(s => s.FileSize)
                .FirstOrDefault();

        if (largestSize == null)
        {
            logger.LogWarning("Не удалось найти пригодный размер фото {PhotoId}", photo.id);
            return;
        }

        var buffer = new byte[Math.Max(1, largestSize.FileSize)];
        await using var stream = new MemoryStream(buffer);
        var fileType = await _client.DownloadFileAsync(photo, stream, largestSize);

        stream.Position = 0;

        logger.LogInformation(
            "Фото скачано: {Size} bytes, тип: {FileType}",
            stream.Length,
            fileType
        );

        var extension = PhotoFileExtensions.FromStorageFileType(fileType);
        var inputFile = await _client.UploadFileAsync(stream, $"photo_{photo.id}{extension}");

        var originalCaption = string.IsNullOrWhiteSpace(originalMessage.message)
            ? string.Empty
            : originalMessage.message.Trim();
        var timestamp = originalMessage.Date.ToLocalTime();
        var sourceName = "Unknown";
        if (originalMessage.fwd_from != null)
        {
            sourceName = !string.IsNullOrEmpty(originalMessage.fwd_from.from_name)
                ? originalMessage.fwd_from.from_name
                : GetForwardSourceInfo(originalMessage.fwd_from);
        }
        var meta =
            $"(id: {originalMessage.Peer.ID}, from: {sourceName}, date: {timestamp:yyyy-MM-dd HH:mm})";
        var captionWithMeta = string.IsNullOrEmpty(originalCaption)
            ? meta
            : $"{originalCaption}\n{meta}";

        await _client.Messages_SendMedia(
            peer: channel,
            media: new InputMediaUploadedPhoto { file = inputFile },
            message: captionWithMeta,
            random_id: Random.Shared.NextInt64()
        );

        logger.LogInformation("Фото успешно отправлено в канал {ChannelId}", channel.channel_id);

        try
        {
            await _client.Messages_MarkDialogUnread(channel, unread: true);
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Не удалось пометить диалог как непрочитанный для канала {ChannelId}",
                channel.channel_id
            );
        }
    }

    private async Task DownloadAndResendDocumentAsync(
        InputPeerChannel channel,
        TLDocument document,
        TLMessage originalMessage
    )
    {
        if (_client == null)
        {
            return;
        }

        var buffer = new byte[Math.Max(1, document.size)];
        await using var stream = new MemoryStream(buffer);
        var fileType = await _client.DownloadFileAsync(document, stream);

        stream.Position = 0;

        logger.LogInformation(
            "Документ скачан: {Size} bytes, тип: {FileType}, mime: {MimeType}",
            stream.Length,
            fileType,
            document.mime_type
        );

        var fileName = BuildDocumentFileName(document);

        var inputFile = await _client.UploadFileAsync(stream, fileName);

        var attributes = document.attributes.ToArray();

        var originalCaption = string.IsNullOrWhiteSpace(originalMessage.message)
            ? string.Empty
            : originalMessage.message.Trim();
        var timestamp = originalMessage.date.ToLocalTime();
        var sourceName = "Unknown";
        if (originalMessage.fwd_from != null)
        {
            sourceName = !string.IsNullOrEmpty(originalMessage.fwd_from.from_name)
                ? originalMessage.fwd_from.from_name
                : GetForwardSourceInfo(originalMessage.fwd_from);
        }
        var metaDoc =
            $"(id: {originalMessage.Peer.ID}, from: {sourceName}, date: {timestamp:yyyy-MM-dd HH:mm})";
        var captionWithMetaDoc = string.IsNullOrEmpty(originalCaption)
            ? metaDoc
            : $"{originalCaption}\n{metaDoc}";

        await _client.Messages_SendMedia(
            peer: channel,
            media: new InputMediaUploadedDocument
            {
                file = inputFile,
                mime_type = document.mime_type,
                attributes = attributes,
            },
            message: captionWithMetaDoc,
            random_id: Random.Shared.NextInt64()
        );

        logger.LogInformation("Документ успешно отправлен в канал {ChannelId}", channel.channel_id);

        try
        {
            await _client.Messages_MarkDialogUnread(channel, unread: true);
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Не удалось пометить диалог как непрочитанный для канала {ChannelId}",
                channel.channel_id
            );
        }
    }

    private async Task DeleteMessageAsync(InputPeerChannel channel, int messageId)
    {
        if (_client == null)
        {
            return;
        }

        await _client.Channels_DeleteMessages(channel, new[] { messageId });

        logger.LogInformation("Сообщение {MessageId} успешно удалено", messageId);
    }

    private InputPeerChannel? GetInputPeerChannel(long channelId)
    {
        if (_client?.IsAuthorized != true)
        {
            return null;
        }

        var actualChannelId = -channelId - 1000000000000;

        var allChats = _client.Messages_GetAllChats().Result;

        var channel = allChats
            .chats.Values.OfType<Channel>()
            .FirstOrDefault(c => c.id == actualChannelId);

        return channel != null ? new InputPeerChannel(channel.id, channel.access_hash) : null;
    }

    private string GetChannelTitle(long peerChannelId)
    {
        if (_client == null)
        {
            return $"Channel:{peerChannelId}";
        }

        if (_channelTitleCache.TryGetValue(peerChannelId, out var cached))
        {
            return cached;
        }

        try
        {
            var allChats = _client.Messages_GetAllChats().Result;
            var channel = allChats
                .chats.Values.OfType<Channel>()
                .FirstOrDefault(c => c.id == peerChannelId);
            if (channel != null)
            {
                var title = channel.title ?? $"Channel:{peerChannelId}";
                _channelTitleCache.TryAdd(peerChannelId, title);
                return title;
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Не удалось получить список чатов для поиска названия канала {ChannelId}",
                peerChannelId
            );
        }

        var fallback = $"Channel:{peerChannelId}";
        _channelTitleCache.TryAdd(peerChannelId, fallback);
        return fallback;
    }

    private string GetForwardSourceInfo(MessageFwdHeader fwdFrom)
    {
        if (fwdFrom.from_id != null)
        {
            if (fwdFrom.from_id is PeerChannel peerChannel)
            {
                return GetChannelTitle(peerChannel.channel_id);
            }

            if (fwdFrom.from_id is PeerUser peerUser)
            {
                return $"User:{peerUser.user_id}";
            }

            if (fwdFrom.from_id is PeerChat peerChat)
            {
                return $"Chat:{peerChat.chat_id}";
            }

            return "Unknown";
        }

        return !string.IsNullOrEmpty(fwdFrom.from_name)
            ? $"Name:{fwdFrom.from_name}"
            : "Unknown source";
    }

    private static long CalculateMessagesHash(TLMessage[] messages)
    {
        long hash = 0;
        foreach (var message in messages)
        {
            hash ^= (hash >> 21);
            hash ^= (hash << 35);
            hash ^= (hash >> 4);
            hash += message.ID;
        }
        return hash;
    }

    public override void Dispose()
    {
        wTelegramClientService.StateChanged -= OnConnectionStateChanged;
        DetachCore();
        _attachGate.Dispose();

        base.Dispose();
    }

    private async Task<List<TLMessage>> FetchGroupedMessagesAsync(
        InputPeerChannel channel,
        long groupedId,
        int referenceMessageId
    )
    {
        if (_client == null)
        {
            return [];
        }

        try
        {
            var groupedMessages = new List<TLMessage>();

            for (var offset = 0; offset <= 300; offset += 100)
            {
                var messages = await _client.Messages_GetHistory(
                    peer: channel,
                    offset_id: referenceMessageId + offset,
                    add_offset: 0,
                    limit: 100
                );

                if (messages is null)
                {
                    break;
                }

                var foundInBatch = messages
                    .Messages.OfType<TLMessage>()
                    .Where(m => m.grouped_id == groupedId);

                groupedMessages.AddRange(foundInBatch);

                if (foundInBatch.Any())
                {
                    break;
                }
            }

            groupedMessages = groupedMessages.OrderBy(m => m.ID).DistinctBy(m => m.ID).ToList();

            logger.LogInformation(
                "FetchGroupedMessagesAsync: найдено {Count} сообщений для grouped_id {GroupedId} (ref messageId: {RefId})",
                groupedMessages.Count,
                groupedId,
                referenceMessageId
            );

            return groupedMessages;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при получении сообщений группы (grouped_id: {GroupedId})",
                groupedId
            );
            return [];
        }
    }
}
