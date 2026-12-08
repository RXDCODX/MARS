using MARS.Telegram.Application.Media;
using MARS.Telegram.Infrastructure.MTProto.Media;
using TL;

namespace MARS.Telegram.Tests.Media;

/// <summary>
/// Расширения файлов: таблица MIME и фактический тип скачанного фото.
/// </summary>
public class FileExtensionTests
{
    [Theory]
    [InlineData("image/jpeg", ".jpg")]
    [InlineData("image/jpg", ".jpg")]
    [InlineData("image/png", ".png")]
    [InlineData("image/webp", ".webp")]
    [InlineData("image/svg+xml", ".svg")]
    [InlineData("video/mp4", ".mp4")]
    [InlineData("video/quicktime", ".mov")]
    [InlineData("video/x-matroska", ".mkv")]
    [InlineData("video/webm", ".webm")]
    [InlineData("audio/mpeg", ".mp3")]
    [InlineData("audio/ogg", ".ogg")]
    [InlineData("audio/flac", ".flac")]
    [InlineData("application/pdf", ".pdf")]
    [InlineData("application/zip", ".zip")]
    [InlineData("text/plain", ".txt")]
    [InlineData("application/json", ".json")]
    [InlineData("IMAGE/PNG", ".png")]
    [InlineData("image/jpeg; charset=binary", ".jpg")]
    public void MimeДаётОжидаемоеРасширение(string mime, string expected) =>
        Assert.Equal(expected, MimeFileExtensions.FromMimeType(mime));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("application/octet-stream")]
    [InlineData("application/x-unknown")]
    public void НеизвестныйMimeБезРасширения(string? mime) =>
        Assert.Equal(string.Empty, MimeFileExtensions.FromMimeType(mime));

    [Theory]
    [InlineData(Storage_FileType.jpeg, ".jpg")]
    [InlineData(Storage_FileType.png, ".png")]
    [InlineData(Storage_FileType.webp, ".webp")]
    [InlineData(Storage_FileType.gif, ".gif")]
    [InlineData(Storage_FileType.mov, ".mov")]
    [InlineData(Storage_FileType.mp4, ".mp4")]
    public void ТипФото_ДаётОжидаемоеРасширение(Storage_FileType fileType, string expected) =>
        Assert.Equal(expected, PhotoFileExtensions.FromStorageFileType(fileType));

    [Fact]
    public void НеизвестныйТипФото_Считается_Jpeg() =>
        Assert.Equal(".jpg", PhotoFileExtensions.FromStorageFileType((Storage_FileType)999));
}
