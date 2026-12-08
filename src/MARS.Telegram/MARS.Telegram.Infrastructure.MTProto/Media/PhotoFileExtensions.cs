using TL;

namespace MARS.Telegram.Infrastructure.MTProto.Media;

/// <summary>
/// Расширение файла по типу, который WTelegram вернул при скачивании фото.
/// </summary>
/// <remarks>
/// <see cref="Storage_FileType"/> принадлежит клиенту, поэтому таблица живёт в
/// Infrastructure, а не в Application. Значение по умолчанию — <c>.jpg</c>, как
/// было в монолите: неизвестный тип у фото всё равно означает картинку.
/// </remarks>
public static class PhotoFileExtensions
{
    /// <summary>Расширение с точкой.</summary>
    public static string FromStorageFileType(Storage_FileType fileType) =>
        fileType switch
        {
            Storage_FileType.png => ".png",
            Storage_FileType.webp => ".webp",
            Storage_FileType.gif => ".gif",
            Storage_FileType.mov => ".mov",
            Storage_FileType.mp4 => ".mp4",
            _ => ".jpg",
        };
}
