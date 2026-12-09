using MARS.Discord.Api.Controllers;
using MARS.Discord.Tests.Services;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Tests.Controllers;

/// <summary>
/// Отдача готовых WAV-фраз TTS по <c>GET /tts/audio/{id}</c>.
///
/// Lavalink скачивает аудио сам, поэтому ответ обязан быть именно
/// <c>audio/wav</c> с исходными байтами. Отсутствие записи — штатный исход:
/// файл уже забрали или истёк срок, и узел должен получить 404, а не ошибку.
/// </summary>
public class TtsAudioControllerTests
{
    [Fact]
    public void ExistingPhraseReturnsWavBytes()
    {
        var wav = new byte[] { 82, 73, 70, 70, 0, 0, 0, 0 };
        var buffer = new FakeTtsAudioBuffer();
        buffer.Put("phrase-1", wav);
        var controller = new TtsAudioController(buffer);

        var result = controller.Get("phrase-1");

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("audio/wav", file.ContentType);
        Assert.Same(wav, file.FileContents);
    }

    [Fact]
    public void MissingPhraseReturnsNotFound()
    {
        var controller = new TtsAudioController(new FakeTtsAudioBuffer());

        Assert.IsType<NotFoundResult>(controller.Get("missing"));
    }
}
