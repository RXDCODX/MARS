using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Кодировщик собирается из одного логгера и реализует общий порт: остальное
/// поведение — запуск ffmpeg, который в тестах не поднимается.
/// </summary>
public sealed class FfmpegMediaEncoderTests
{
    [Fact]
    public void EncoderIsConstructibleAsMediaEncoder()
    {
        var encoder = new FfmpegMediaEncoder(NullLogger<FfmpegMediaEncoder>.Instance);

        Assert.IsAssignableFrom<IMediaEncoder>(encoder);
    }
}
