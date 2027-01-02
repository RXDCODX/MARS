using MARS.MediaStorage.Models;
using MARS.Telegram.Application.Media;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Media;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using Microsoft.Extensions.Logging;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Превращает вложение Telegram в <see cref="MediaInfo"/> для оверлея.
/// </summary>
/// <remarks>
/// Файл складывается в memory-хранилище MARS.MediaStorage по gRPC. Имя имеет
/// вид <c>/pyroalerts/...</c>; хранилище нормализует ведущий «/» и возвращает
/// путь <c>/memory/...</c>.
/// </remarks>
public sealed class PyroAlertsMediaFactory(
    IMemoryMediaUploader uploader,
    ILogger<PyroAlertsMediaFactory> logger
)
{
    private enum DocumentKind
    {
        Unsupported,
        Image,
        Video,
        Audio,
        Voice,
        Sticker,
        Gif,
    }

    /// <summary>Размер вложения до скачивания. <c>false</c> — тип не поддержан.</summary>
    public bool TryGetSize(TelegramIncomingMessage message, out long size)
    {
        size = 0;

        if (message.Photo is { } photo)
        {
            if (photo.LargestPhotoSize is PhotoSize largest)
            {
                size = largest.FileSize;
                return true;
            }

            return false;
        }

        if (message.Document is { } document)
        {
            if (Classify(document) == DocumentKind.Unsupported)
            {
                return false;
            }

            size = document.size;
            return true;
        }

        return false;
    }

    public async Task<MediaInfo?> BuildAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        long senderUserId,
        string senderName,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            if (message.Photo is { } photo)
            {
                return await BuildPhotoAsync(client, message, photo, senderName, cancellationToken);
            }

            if (message.Document is { } document)
            {
                return await BuildDocumentAsync(
                    client,
                    message,
                    document,
                    senderUserId,
                    senderName,
                    cancellationToken
                );
            }

            return null;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "PyroAlerts: не удалось подготовить медиа из сообщения {MessageId}",
                message.MessageId
            );
            return null;
        }
    }

    private async Task<MediaInfo?> BuildPhotoAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        Photo photo,
        string senderName,
        CancellationToken cancellationToken
    )
    {
        if (photo.LargestPhotoSize is not PhotoSize largest)
        {
            return null;
        }

        var buffer = new byte[largest.FileSize];
        await using var stream = new MemoryStream(buffer);
        var fileType = await client.DownloadFileAsync(photo, stream, largest, cancellationToken);
        var extension = PhotoFileExtensions.FromStorageFileType(fileType);
        var name = UniqueName(photo.id, message.MessageId, extension);
        var path = await uploader.UploadAsync(name, buffer, cancellationToken);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return CreateMediaInfo(
            path,
            extension,
            MediaType.Image,
            senderName,
            Caption(senderName, message.Text),
            duration: 7,
            looped: false,
            priority: MediaAlertPriority.Normal
        );
    }

    private async Task<MediaInfo?> BuildDocumentAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        Document document,
        long senderUserId,
        string senderName,
        CancellationToken cancellationToken
    )
    {
        var kind = Classify(document);
        if (kind == DocumentKind.Unsupported)
        {
            return null;
        }

        var extension = ResolveExtension(document, kind);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return null;
        }

        if (kind == DocumentKind.Voice)
        {
            var voice = await BuildVoiceAsync(
                client,
                message,
                document,
                extension,
                senderUserId,
                senderName,
                cancellationToken
            );
            if (voice is not null)
            {
                return voice;
            }

            // Без аватарки сценарий «сейчас говорит <фото>» показать нечем:
            // деградируем до обычного аудио, чтобы голосовое не пропало.
            kind = DocumentKind.Audio;
        }

        var buffer = new byte[document.size];
        await using var stream = new MemoryStream(buffer);
        await client.DownloadFileAsync(document, stream, cancellationToken);

        var name = UniqueName(document.id, message.MessageId, extension);
        var path = await uploader.UploadAsync(name, buffer, cancellationToken);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var isAnimated = document.attributes?.OfType<DocumentAttributeAnimated>().Any() == true;

        return kind switch
        {
            DocumentKind.Image => CreateMediaInfo(
                path,
                extension,
                MediaType.Image,
                senderName,
                Caption(senderName, message.Text),
                duration: 7,
                looped: false,
                priority: MediaAlertPriority.Normal
            ),
            DocumentKind.Gif => CreateMediaInfo(
                path,
                extension,
                MediaType.Gif,
                senderName,
                Caption(senderName, message.Text),
                duration: 7,
                looped: true,
                priority: MediaAlertPriority.Normal
            ),
            DocumentKind.Video => CreateMediaInfo(
                path,
                extension,
                MediaType.Video,
                senderName,
                Caption(senderName, message.Text),
                isAnimated ? 7 : DurationOf(document, fallback: 7),
                looped: isAnimated,
                priority: MediaAlertPriority.Normal
            ),
            DocumentKind.Audio => CreateMediaInfo(
                path,
                extension,
                MediaType.Audio,
                senderName,
                Caption(senderName, message.Text),
                DurationOf(document, fallback: 7),
                looped: false,
                priority: MediaAlertPriority.Normal
            ),
            DocumentKind.Sticker => CreateMediaInfo(
                path,
                extension,
                MediaType.TelegramSticker,
                senderName,
                text: null,
                duration: 5,
                looped: true,
                priority: MediaAlertPriority.Normal
            ),
            _ => null,
        };
    }

    private async Task<MediaInfo?> BuildVoiceAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        Document document,
        string extension,
        long senderUserId,
        string senderName,
        CancellationToken cancellationToken
    )
    {
        var avatar = await client.DownloadProfilePhotoAsync(senderUserId, cancellationToken);
        if (avatar is not { Length: > 0 })
        {
            return null;
        }

        var avatarName = $"/pyroalerts/avatars/{senderUserId}.jpg";
        var avatarPath = await uploader.UploadAsync(avatarName, avatar, cancellationToken);
        if (string.IsNullOrWhiteSpace(avatarPath))
        {
            return null;
        }

        var buffer = new byte[document.size];
        await using var stream = new MemoryStream(buffer);
        await client.DownloadFileAsync(document, stream, cancellationToken);

        var name = UniqueName(document.id, message.MessageId, extension);
        var path = await uploader.UploadAsync(name, buffer, cancellationToken);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        // Voice-примитив трактует TextInfo.Text как путь к аватарке, а
        // DisplayName — как имя говорящего.
        return CreateMediaInfo(
            path,
            extension,
            MediaType.Voice,
            senderName,
            avatarPath.TrimStart('/'),
            DurationOf(document, fallback: 7),
            looped: false,
            priority: MediaAlertPriority.High
        );
    }

    private static MediaInfo CreateMediaInfo(
        string path,
        string extension,
        MediaType type,
        string senderName,
        string? text,
        int duration,
        bool looped,
        MediaAlertPriority priority
    )
    {
        var relativePath = path.TrimStart('/');

        return new MediaInfo
        {
            FileInfo = new MediaFileInfo
            {
                Extension = extension,
                Type = type,
                FileName = relativePath,
                IsLocalFile = true,
                FilePath = relativePath,
            },
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = senderName,
                IsLooped = looped,
                Priority = priority,
                Duration = duration,
            },
            PositionInfo = new MediaPositionInfo(),
            TextInfo = new MediaTextInfo { Text = text },
            StylesInfo = new MediaStylesInfo(),
        };
    }

    private static string UniqueName(long mediaId, int messageId, string extension) =>
        $"/pyroalerts/{mediaId}-{messageId}{extension}";

    private static string Caption(string senderName, string? text) =>
        string.IsNullOrWhiteSpace(text) ? senderName : $"{senderName}: {text.Trim()}";

    private static int DurationOf(Document document, int fallback)
    {
        var video = document.attributes?.OfType<DocumentAttributeVideo>().FirstOrDefault();
        if (video is not null && video.duration > 0)
        {
            return Math.Clamp((int)Math.Ceiling(video.duration), 1, 600);
        }

        var audio = document.attributes?.OfType<DocumentAttributeAudio>().FirstOrDefault();
        return audio is not null && audio.duration > 0 ? audio.duration : fallback;
    }

    private static DocumentKind Classify(Document document)
    {
        var mime = document.mime_type?.ToLowerInvariant() ?? string.Empty;
        var attributes = document.attributes ?? [];
        var isSticker = attributes.OfType<DocumentAttributeSticker>().Any();
        var audio = attributes.OfType<DocumentAttributeAudio>().FirstOrDefault();

        if (isSticker)
        {
            if (mime.Contains("tgsticker", StringComparison.Ordinal))
            {
                return DocumentKind.Sticker;
            }

            return mime.StartsWith("video/", StringComparison.Ordinal)
                ? DocumentKind.Video
                : DocumentKind.Image;
        }

        if (mime == "image/gif")
        {
            return DocumentKind.Gif;
        }

        if (mime.StartsWith("image/", StringComparison.Ordinal))
        {
            return DocumentKind.Image;
        }

        if (mime.StartsWith("video/", StringComparison.Ordinal))
        {
            return DocumentKind.Video;
        }

        if (mime.StartsWith("audio/", StringComparison.Ordinal))
        {
            return audio?.flags.HasFlag(DocumentAttributeAudio.Flags.voice) == true
                ? DocumentKind.Voice
                : DocumentKind.Audio;
        }

        return DocumentKind.Unsupported;
    }

    private static string ResolveExtension(Document document, DocumentKind kind)
    {
        if (kind == DocumentKind.Sticker)
        {
            var fileName = document
                .attributes?.OfType<DocumentAttributeFilename>()
                .FirstOrDefault()
                ?.file_name;
            var fromName = Path.GetExtension(fileName ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(fromName))
            {
                return fromName.ToLowerInvariant();
            }

            return document.mime_type?.ToLowerInvariant() switch
            {
                "application/x-tgsticker" => ".tgs",
                "video/webm" => ".webm",
                _ => ".webp",
            };
        }

        return MimeFileExtensions.FromMimeType(document.mime_type);
    }
}
