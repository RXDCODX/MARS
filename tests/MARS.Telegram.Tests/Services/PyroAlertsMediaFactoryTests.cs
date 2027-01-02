using MARS.MediaStorage.Models;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Маппинг вложений Telegram в типы оверлея.
/// </summary>
/// <remarks>
/// Голосовое без аватарки нельзя показать сценарием «сейчас говорит <фото>»:
/// оно деградирует до обычного аудио, иначе на экране была бы битая картинка.
/// </remarks>
public sealed class PyroAlertsMediaFactoryTests
{
    private const long SenderId = 42;

    private readonly RecordingUploader _uploader = new();
    private readonly Mock<ITelegramBotConnection> _client = new(MockBehavior.Loose);

    public PyroAlertsMediaFactoryTests()
    {
        _client
            .Setup(client =>
                client.DownloadFileAsync(
                    It.IsAny<Document>(),
                    It.IsAny<Stream>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task VoiceWithoutAvatarBecomesAudio()
    {
        _client
            .Setup(client =>
                client.DownloadProfilePhotoAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((byte[]?)null);

        var media = await BuildAsync(Document("audio/ogg", VoiceAttribute()));

        Assert.NotNull(media);
        Assert.Equal(MediaType.Audio, media.FileInfo.Type);
        Assert.Equal(MediaAlertPriority.Normal, media.MetaInfo.Priority);
        Assert.Equal(5, media.MetaInfo.Duration);
    }

    [Fact]
    public async Task VoiceWithAvatarUsesHighPriorityAndAvatarPath()
    {
        _client
            .Setup(client =>
                client.DownloadProfilePhotoAsync(SenderId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync([1, 2, 3]);

        var media = await BuildAsync(Document("audio/ogg", VoiceAttribute()));

        Assert.NotNull(media);
        Assert.Equal(MediaType.Voice, media.FileInfo.Type);
        Assert.Equal(MediaAlertPriority.High, media.MetaInfo.Priority);
        Assert.Equal("memory/pyroalerts/avatars/42.jpg", media.TextInfo.Text);
        Assert.Equal("Donor", media.MetaInfo.DisplayName);
    }

    [Fact]
    public async Task AnimatedMp4IsLoopedVideoWithSevenSeconds()
    {
        var media = await BuildAsync(Document("video/mp4", new DocumentAttributeAnimated()));

        Assert.NotNull(media);
        Assert.Equal(".mp4", media.FileInfo.Extension);
        Assert.Equal(MediaType.Video, media.FileInfo.Type);
        Assert.True(media.MetaInfo.IsLooped);
        Assert.Equal(7, media.MetaInfo.Duration);
        Assert.Equal("memory/pyroalerts/5-1.mp4", media.FileInfo.FilePath);
    }

    [Fact]
    public async Task RegularVideoKeepsDurationAndDoesNotLoop()
    {
        var media = await BuildAsync(
            Document(
                "video/mp4",
                new DocumentAttributeVideo
                {
                    duration = 12,
                    w = 1280,
                    h = 720,
                }
            )
        );

        Assert.NotNull(media);
        Assert.Equal(MediaType.Video, media.FileInfo.Type);
        Assert.False(media.MetaInfo.IsLooped);
        Assert.Equal(12, media.MetaInfo.Duration);
    }

    [Fact]
    public async Task TelegramStickerKeepsTgsExtension()
    {
        var document = Document("application/x-tgsticker", new DocumentAttributeSticker());

        var media = await BuildAsync(document);

        Assert.NotNull(media);
        Assert.Equal(MediaType.TelegramSticker, media.FileInfo.Type);
        Assert.Equal(".tgs", media.FileInfo.Extension);
    }

    [Fact]
    public void UnsupportedDocumentIsNotMeasured()
    {
        var factory = CreateFactory();

        Assert.False(factory.TryGetSize(Message(Document("application/pdf")), out _));
    }

    private async Task<MediaInfo?> BuildAsync(Document document)
    {
        var factory = CreateFactory();
        return await factory.BuildAsync(
            _client.Object,
            Message(document),
            SenderId,
            "Donor",
            TestContext.Current.CancellationToken
        );
    }

    private PyroAlertsMediaFactory CreateFactory() =>
        new(_uploader, NullLogger<PyroAlertsMediaFactory>.Instance);

    private static TelegramIncomingMessage Message(Document document) =>
        new(
            1,
            new InputPeerUser(SenderId, 0),
            1,
            "подпись",
            IsChannelPost: false,
            MediaGroupId: null,
            Photo: null,
            Document: document
        )
        {
            SenderUserId = SenderId,
        };

    private static Document Document(string mimeType, params DocumentAttribute[] attributes) =>
        new()
        {
            id = 5,
            size = 4,
            mime_type = mimeType,
            attributes = attributes,
        };

    private static DocumentAttributeAudio VoiceAttribute() =>
        new() { flags = DocumentAttributeAudio.Flags.voice, duration = 5 };

    private sealed class RecordingUploader : IMemoryMediaUploader
    {
        public Task<string?> UploadAsync(
            string fileName,
            byte[] content,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<string?>("/memory" + fileName);
    }
}
