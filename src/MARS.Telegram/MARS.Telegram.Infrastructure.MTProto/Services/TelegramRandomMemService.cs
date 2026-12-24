using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Media;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Media;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TL;
using Wolverine;
using Document = TL.Document;
using Message = TL.Message;
using PhotoSize = TL.PhotoSize;
using Update = TL.Update;

namespace MARS.Telegram.Infrastructure.MTProto.Services;

/// <summary>
/// Служба случайных мемов: следит за указанными каналами Telegram через
/// пользовательский MTProto-клиент и при появлении фото/видео публикует событие
/// оверлея. Перенесена из MARS.Alerts, где жила отдельным юзерботом.
/// </summary>
[ExcludeFromCodeCoverage]
public class TelegramRandomMemService(
    ILogger<TelegramRandomMemService> logger,
    IWTelegramChannelClientProvider clientProvider,
    IOptions<TelegramConfiguration> config,
    IServiceScopeFactory scopeFactory,
    IMemoryMediaUploader uploader,
    IHostApplicationLifetime lifetime,
    IConstantsProvider constantsProvider,
    IBusinessActivityLogger businessActivity,
    IAdminConstantOverrideApi? adminOverrides = null,
    IConstantsOverrideApplier? overrideApplier = null
) : BackgroundService, IRandomMemService
{
    private const string UpdatedChangeKind = "updated";

    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly IMemoryMediaUploader _uploader = uploader;
    private readonly IConstantsProvider _constantsProvider = constantsProvider;
    private readonly FrozenSet<long> _allowedIds = config.Value.RandomMemChannelIds.ToFrozenSet();
    private readonly object _clientSync = new();
    private CancellationToken _stoppingToken = CancellationToken.None;
    private IWTelegramChannelClient? _client;

    // Постоянное значение хранится в переопределениях Admin; поле сессии
    // используется только если запись в Admin не удалась.
    private bool? _sessionEnabled;

    public bool IsEnabled => _sessionEnabled ?? ReadEnabledFromConstants();

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;
        clientProvider.StateChanged += OnConnectionStateChanged;
        lifetime.ApplicationStarted.Register(() => _ = ConnectAsync(stoppingToken));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Клиент заменился или пропал: подписываемся на новый, старый отпускаем.
    /// Своего цикла повторов у службы нет — им владеет подключение.
    /// </summary>
    private void OnConnectionStateChanged(
        TelegramConnectionState state,
        IWTelegramChannelClient? client
    )
    {
        if (state == TelegramConnectionState.Connected && client is not null)
        {
            Attach(client);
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
            if (_allowedIds.Count == 0)
            {
                logger.LogInformation("TelegramRandomMem: список каналов пуст, чтение отключено");
                return;
            }

            var client = await clientProvider.GetClientAsync(cancellationToken);
            Attach(client);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка хоста: fire-and-forget задача не должна
            // завершаться необработанным исключением.
            logger.LogDebug("TelegramRandomMem: инициализация отменена остановкой сервиса");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "TelegramRandomMem: не удалось инициализировать клиент");
        }
    }

    private void Attach(IWTelegramChannelClient client)
    {
        if (_allowedIds.Count == 0)
        {
            return;
        }

        lock (_clientSync)
        {
            if (ReferenceEquals(_client, client))
            {
                return;
            }

            if (_client is not null)
            {
                _client.OnUpdates -= OnUpdatesAsync;
            }

            _client = client;
            client.OnUpdates += OnUpdatesAsync;
        }

        logger.LogInformation("TelegramRandomMem: мониторинг {Count} каналов", _allowedIds.Count);
    }

    private void Detach()
    {
        lock (_clientSync)
        {
            if (_client is not null)
            {
                _client.OnUpdates -= OnUpdatesAsync;
            }

            _client = null;
        }
    }

    private async Task OnUpdatesAsync(UpdatesBase @base)
    {
        if (!IsEnabled)
        {
            return;
        }
        if (@base is not Updates typed)
        {
            return;
        }

        foreach (var update in typed.updates)
        {
            if (update is not UpdateNewChannelMessage messageUpdate)
            {
                continue;
            }

            if (messageUpdate.message is not Message message)
            {
                continue;
            }

            if (!_allowedIds.Contains(message.peer_id.ID))
            {
                continue;
            }

            if (HasBadEntities(message))
            {
                continue;
            }

            try
            {
                await ProcessMessageAsync(message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "TelegramRandomMem: ошибка обработки сообщения");
            }
        }
    }

    private static bool HasBadEntities(Message message) =>
        message.entities.Any(e =>
            e
                is MessageEntityTextUrl
                    or MessageEntityUrl
                    or MessageEntityBankCard
                    or MessageEntityBotCommand
                    or MessageEntityCashtag
                    or MessageEntityCode
                    or MessageEntityEmail
                    or MessageEntityPhone
                    or MessageEntitySpoiler
                    or MessageEntityMention
                    or MessageEntityMentionName
        );

    private async Task ProcessMessageAsync(Message message)
    {
        switch (message.media)
        {
            case MessageMediaPhoto photo when photo.photo is Photo photoa:
                if (photoa.LargestPhotoSize is PhotoSize size)
                {
                    await ProcessPhotoAsync(photoa, size, message.message);
                }
                break;

            case MessageMediaDocument document when document.document is Document doc:
                // Тип определяется по MIME: разбор подтипа в Storage_FileType
                // ошибался на video/quicktime и молча выключал видео.
                if (doc.mime_type?.StartsWith("image/", StringComparison.Ordinal) == true)
                {
                    await ProcessPhotoDocumentAsync(doc, message.message);
                }
                else if (doc.mime_type?.StartsWith("video/", StringComparison.Ordinal) == true)
                {
                    await ProcessVideoDocumentAsync(doc, message.message);
                }
                break;
        }
    }

    private async Task ProcessVideoDocumentAsync(Document doc, string? messageText)
    {
        var buffer = new byte[doc.size];
        await using var fs = new MemoryStream(buffer);
        var mimeType = await _client!.DownloadFileAsync(doc, fs);
        var extension = MimeFileExtensions.FromMimeType(mimeType).TrimStart('.');
        var fileName = extension.Length == 0 ? $"{doc.id}" : $"{doc.id}.{extension}";

        var path = await _uploader.UploadAsync(fileName, buffer);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var relativePath = path.TrimStart('/');
        var mediaInfo = new MediaInfo
        {
            FileInfo = new MediaFileInfo
            {
                FilePath = relativePath,
                Extension = extension,
                FileName = fileName,
                Type = MediaType.Video,
            },
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = string.Empty,
                Duration = 999,
                IsLooped = false,
                Priority = MediaAlertPriority.Normal,
            },
            PositionInfo = new MediaPositionInfo(),
            StylesInfo = new MediaStylesInfo { IsBorder = true },
            TextInfo = new MediaTextInfo { Text = messageText },
        };

        await PublishAsync(mediaInfo, messageText);
    }

    private async Task ProcessPhotoAsync(Photo photo, PhotoSize size, string? messageText)
    {
        var buffer = new byte[size.FileSize];
        await using var fs = new MemoryStream(buffer);
        var fileType = await _client!.DownloadFileAsync(photo, fs, size);
        var extension = PhotoFileExtensions.FromStorageFileType(fileType);
        var fileName = $"{photo.id}{extension}";

        var path = await _uploader.UploadAsync(fileName, buffer);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var relativePath = path.TrimStart('/');
        var mediaInfo = new MediaInfo
        {
            FileInfo = new MediaFileInfo
            {
                FilePath = relativePath,
                Extension = extension.TrimStart('.'),
                FileName = fileName,
                Type = MediaType.Image,
            },
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = string.Empty,
                IsLooped = false,
                Priority = MediaAlertPriority.Normal,
            },
            PositionInfo = new MediaPositionInfo(),
            StylesInfo = new MediaStylesInfo(),
            TextInfo = new MediaTextInfo { Text = messageText },
        };

        await PublishAsync(mediaInfo, messageText);
    }

    private async Task ProcessPhotoDocumentAsync(Document document, string? messageText)
    {
        var buffer = new byte[document.size];
        await using var fs = new MemoryStream(buffer);
        var mimeType = await _client!.DownloadFileAsync(document, fs);
        var extension = MimeFileExtensions.FromMimeType(mimeType).TrimStart('.');
        var fileName = extension.Length == 0 ? $"{document.id}" : $"{document.id}.{extension}";

        var path = await _uploader.UploadAsync(fileName, buffer);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var relativePath = path.TrimStart('/');
        var mediaInfo = new MediaInfo
        {
            FileInfo = new MediaFileInfo
            {
                FilePath = relativePath,
                Extension = extension,
                FileName = fileName,
                Type = MediaType.Image,
            },
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = string.Empty,
                IsLooped = false,
                Priority = MediaAlertPriority.Normal,
            },
            PositionInfo = new MediaPositionInfo(),
            StylesInfo = new MediaStylesInfo(),
            TextInfo = new MediaTextInfo { Text = messageText },
        };

        await PublishAsync(mediaInfo, messageText);
    }

    private async Task PublishAsync(MediaInfo mediaInfo, string? messageText)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var messageBus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await messageBus.PublishAsync(new RandomMemRequested { Media = mediaInfo });
    }

    public override void Dispose()
    {
        clientProvider.StateChanged -= OnConnectionStateChanged;
        Detach();
        base.Dispose();
    }

    public async Task<bool> SetEnabledAsync(
        bool enabled,
        CancellationToken cancellationToken = default
    )
    {
        var stoppedValue = enabled ? "false" : "true";

        try
        {
            if (adminOverrides is null)
            {
                throw new InvalidOperationException(
                    "IAdminConstantOverrideApi не зарегистрирован."
                );
            }

            await adminOverrides.SetOverrideAsync(
                TelegramSettingsKeys.RandomMemOnlineIsStop,
                stoppedValue,
                null,
                cancellationToken
            );
            overrideApplier?.Apply(
                TelegramSettingsKeys.RandomMemOnlineIsStop,
                stoppedValue,
                UpdatedChangeKind
            );
            _sessionEnabled = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _sessionEnabled = enabled;
            logger.LogWarning(
                "Не удалось сохранить переопределение константы {Key} ({ExceptionType}); переключение действует до перезапуска.",
                TelegramSettingsKeys.RandomMemOnlineIsStop,
                exception.GetType().Name
            );
        }

        var active = IsEnabled;
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "random-memes",
                Action = active ? "feed-enabled" : "feed-disabled",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                ActorDisplayName = "MARS.Telegram",
                Platform = "telegram",
                SubjectType = "random-memes-feed",
                Summary = active
                    ? "лента случайных мемов включена"
                    : "лента случайных мемов выключена",
            }
        );

        return active;
    }

    /// <summary>
    /// Лента включена, пока константа не равна <c>true</c>: отсутствующее или
    /// испорченное значение оставляет историческое поведение «включено».
    /// </summary>
    private bool ReadEnabledFromConstants()
    {
        var value = _constantsProvider.Get(TelegramSettingsKeys.RandomMemOnlineIsStop);
        return !(bool.TryParse(value, out var isStopped) && isStopped);
    }
}
