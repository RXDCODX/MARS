namespace MARS.Telegram.Application.Media;

/// <summary>
/// Расширение файла по MIME-типу вложения Telegram.
/// </summary>
/// <remarks>
/// Таблица восстановлена из монолитного репозитория: при переносе сервиса она
/// потерялась, и все документы уезжали как <c>file_{id}</c> без расширения, а
/// фотографии — всегда <c>.jpg</c>. MIME приходит от Telegram и является
/// единственным источником типа для документов: имя файла в атрибутах бывает
/// без расширения или с чужим.
/// </remarks>
public static class MimeFileExtensions
{
    /// <summary>
    /// Расширение с точкой или пустая строка, если тип неизвестен. Параметры
    /// после <c>;</c> (charset и прочее) отбрасываются.
    /// </summary>
    public static string FromMimeType(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
        {
            return string.Empty;
        }

        var normalized = mimeType.Split(';')[0].Trim().ToLowerInvariant();

        return normalized switch
        {
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/png" => ".png",
            "image/gif" => ".gif",
            "image/webp" => ".webp",
            "image/bmp" or "image/x-ms-bmp" => ".bmp",
            "image/tiff" or "image/x-tiff" => ".tiff",
            "image/svg+xml" => ".svg",
            "video/mp4" or "video/x-mp4" => ".mp4",
            "video/x-matroska" or "video/mkv" => ".mkv",
            "video/webm" => ".webm",
            "video/quicktime" or "video/mov" => ".mov",
            "video/x-msvideo" or "video/avi" => ".avi",
            "video/x-ms-wmv" => ".wmv",
            "video/mpeg" => ".mpeg",
            "audio/mpeg" or "audio/mp3" => ".mp3",
            "audio/ogg" or "audio/vorbis" => ".ogg",
            "audio/aac" or "audio/x-aac" => ".aac",
            "audio/flac" or "audio/x-flac" => ".flac",
            "audio/wav" or "audio/x-wav" or "audio/vnd.wave" => ".wav",
            "audio/opus" => ".opus",
            "audio/webm" => ".weba",
            "application/pdf" => ".pdf",
            "application/zip" => ".zip",
            "application/x-rar-compressed" or "application/vnd.rar" => ".rar",
            "application/x-7z-compressed" => ".7z",
            "application/gzip" or "application/x-gzip" => ".gz",
            "application/x-tar" => ".tar",
            "application/x-bzip2" => ".bz2",
            "text/plain" => ".txt",
            "text/html" => ".html",
            "application/json" => ".json",
            "application/xml" or "text/xml" => ".xml",
            _ => string.Empty,
        };
    }
}
