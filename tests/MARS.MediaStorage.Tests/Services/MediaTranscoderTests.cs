using System.Reflection;
using MARS.MediaStorage.Models;
using MARS.Shared.Constants.MediaStorage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Перекодирование видео для Chrome.
///
/// Главное свойство — не «перекодировать», а «перестать перекодировать один и
/// тот же файл»: результат заменяет оригинал на месте и имеет битрейт выше
/// порога, поэтому следующий проход не считает файл проблемным. Сам ffmpeg не
/// проверяется: на CI-раннере его может не быть, поэтому кодирование подменено
/// <see cref="IMediaEncoder"/>.
/// </summary>
public class MediaTranscoderTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "mars-transcoder-tests",
        Guid.NewGuid().ToString("N")
    );

    private readonly Mock<IMediaInspector> _inspector = new();
    private readonly StubEncoder _encoder = new();
    private readonly MediaTranscoder _transcoder;

    public MediaTranscoderTests()
    {
        Directory.CreateDirectory(_root);
        _transcoder = new MediaTranscoder(
            new StubEnvironment(_root),
            NullLogger<MediaTranscoder>.Instance,
            _inspector.Object,
            _encoder
        );
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MissingSourceIsReturnedAsIs(string sourcePath)
    {
        var outcome = await _transcoder.EnsurePlayableAsync(
            sourcePath,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(sourcePath, outcome.PlayablePath);
        Assert.False(outcome.WasTranscoded);
        Assert.Null(outcome.Error);
    }

    [Fact]
    public async Task MissingFileOnDiskIsReturnedAsIs()
    {
        var path = Path.Combine(_root, "нет-такого.mp4");

        var outcome = await _transcoder.EnsurePlayableAsync(
            path,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(path, outcome.PlayablePath);
        Assert.False(outcome.WasTranscoded);
        Assert.Empty(_encoder.Calls);
    }

    /// <summary>
    /// Аудио и картинки не перекодируются: браузер и OBS их играют как есть, а
    /// перекодирование сломало бы поток.
    /// </summary>
    [Theory]
    [InlineData("track.mp3")]
    [InlineData("frame.png")]
    public async Task NonVideoIsReturnedAsIs(string fileName)
    {
        var source = WriteSource(fileName, bitrateKbps: 64);

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(source, outcome.PlayablePath);
        Assert.False(outcome.WasTranscoded);

        // ffprobe для не-видео не запускается: на проходе это сотни процессов.
        _inspector.Verify(
            inspector => inspector.ProbeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    /// <summary>
    /// Видео с достаточным битрейтом остаётся как есть: перекодирование ради
    /// перекодирования портит качество.
    /// </summary>
    [Fact]
    public async Task VideoWithGoodBitrateIsReturnedAsIs()
    {
        var source = WriteSource(
            "good.mp4",
            new MediaProbeResult(
                BitrateKbps: 1000,
                AverageFrameRate: 30,
                RawFrameRate: 30,
                VideoCodecName: "h264",
                AudioCodecName: "mp3"
            )
        );

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(source, outcome.PlayablePath);
        Assert.False(outcome.WasTranscoded);
        Assert.Empty(_encoder.Calls);
    }

    /// <summary>
    /// Низкий битрейт — единственная причина перекода mp4: результат занимает
    /// место оригинала, путь остаётся прежним, а новый битрейт выше порога.
    /// Иначе следующий проход снова увидел бы 50 kbps и перекодировал файл
    /// бесконечно.
    /// </summary>
    [Fact]
    public async Task LowBitrateVideoIsReplacedInPlace()
    {
        var source = WriteSource("meme.mp4", bitrateKbps: 50);
        ProbeOutput(source, bitrateKbps: 200);

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.True(outcome.WasTranscoded);
        Assert.True(outcome.ReplacedOriginal);
        Assert.Equal(source, outcome.PlayablePath);
        Assert.Equal(source, outcome.SourceFilePath);
        Assert.Equal(
            "перекодировано",
            await File.ReadAllTextAsync(source, TestContext.Current.CancellationToken)
        );
        Assert.Equal(200, outcome.OutputBitrateKbps);
        Assert.Equal(new FileInfo(source).Length, outcome.OutputSizeBytes);
        Assert.Single(_encoder.Calls);
    }

    /// <summary>
    /// webm остаётся webm и тоже заменяется на месте: расширение не меняется,
    /// значит путь в БД остаётся рабочим.
    /// </summary>
    [Fact]
    public async Task LowBitrateWebmIsReplacedWithoutChangingExtension()
    {
        var source = WriteSource("clip.webm", bitrateKbps: 90);
        ProbeOutput(source, bitrateKbps: 200);

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.True(outcome.ReplacedOriginal);
        Assert.Equal(".webm", Path.GetExtension(outcome.PlayablePath));
        Assert.Equal(source, outcome.PlayablePath);
    }

    /// <summary>
    /// Неправильный кодек — тоже причина перекода, даже при нормальном битрейте:
    /// именно эта проверка была в политике, но отсутствовала в транскодере.
    /// </summary>
    [Fact]
    public async Task WrongVideoCodecIsTranscodedEvenWithHighBitrate()
    {
        var source = WriteSource(
            "hevc.mp4",
            new MediaProbeResult(BitrateKbps: 900, VideoCodecName: "hevc", AudioCodecName: "mp3")
        );
        ProbeOutput(source, bitrateKbps: 200);

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.True(outcome.WasTranscoded);
        Assert.True(outcome.ReplacedOriginal);
    }

    /// <summary>
    /// Ошибка кодирования не трогает оригинал: лучше показать исходник, чем
    /// потерять файл. Вызывающий по <c>Error</c> пометит запись как проблемную.
    /// </summary>
    [Fact]
    public async Task EncoderFailureLeavesSourceIntact()
    {
        var source = WriteSource("broken.mp4", bitrateKbps: 64);
        _encoder.Error = "ffmpeg завершился с ошибкой";

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.False(outcome.WasTranscoded);
        Assert.False(outcome.ReplacedOriginal);
        Assert.Equal("ffmpeg завершился с ошибкой", outcome.Error);
        Assert.Equal(
            "исходник",
            await File.ReadAllTextAsync(source, TestContext.Current.CancellationToken)
        );
    }

    /// <summary>
    /// Неисправный ffprobe не должен ронять выдачу файла и не должен помечать
    /// его как неконвертируемый: решение просто не принимается.
    /// </summary>
    [Fact]
    public async Task InspectorFailureFallsBackToSource()
    {
        var source = WriteSource("broken.mp4", bitrateKbps: 64);
        _inspector
            .Setup(instance =>
                instance.ProbeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("ffprobe не найден"));

        var outcome = await _transcoder.EnsurePlayableAsync(
            source,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(source, outcome.PlayablePath);
        Assert.False(outcome.WasTranscoded);
        Assert.Null(outcome.Error);
        Assert.Empty(_encoder.Calls);
    }

    /// <summary>
    /// Текст в лог содержит имя файла и битрейт: без них в журнале не понять,
    /// что именно перекодировалось и почему.
    /// </summary>
    /// <summary>
    /// ffmpeg не создаёт родительские каталоги: к моменту запуска энкодера
    /// скрытый <c>.tmp</c> обязан существовать. Без него каждая конвертация
    /// падала с «No such file or directory» (exit 254), и все файлы прохода
    /// помечались неконвертируемыми.
    /// </summary>
    [Fact]
    public async Task TempDirectoryExistsBeforeEncoding()
    {
        var source = WriteSource("meme.mp4", bitrateKbps: 50);
        ProbeOutput(source, bitrateKbps: 200);

        await _transcoder.EnsurePlayableAsync(source, TestContext.Current.CancellationToken);

        var outputDirectory = Path.GetDirectoryName(Assert.Single(_encoder.Outputs));

        Assert.True(Directory.Exists(outputDirectory));
        Assert.Equal(
            MediaTranscodePathPolicyConstants.TempFolderName,
            Path.GetFileName(outputDirectory)
        );
        Assert.Equal(
            MediaTranscodePathPolicyConstants.ConvertedFolderName,
            Path.GetFileName(Path.GetDirectoryName(outputDirectory!))
        );
    }

    [Fact]
    public void ConversionMessageNamesFileAndBitrate()
    {
        var message = (string)InvokeStatic(
            "GetConversionMessage",
            "clip.mp4",
            MediaType.Video,
            (long)512
        );

        Assert.Contains("clip.mp4", message);
        Assert.Contains("512 kbps", message);
    }

    [Fact]
    public void ConversionMessageSurvivesUnknownBitrate()
    {
        long? unknownBitrate = null;
        var message = (string)InvokeStatic(
            "GetConversionMessage",
            "clip.mp4",
            MediaType.Video,
            unknownBitrate!
        );

        Assert.Contains("clip.mp4", message);
        Assert.Contains("unknown", message);
    }

    private string WriteSource(string fileName, long bitrateKbps) =>
        WriteSource(fileName, new MediaProbeResult(BitrateKbps: bitrateKbps));

    private string WriteSource(string fileName, MediaProbeResult probe)
    {
        var path = Path.Combine(_root, fileName);
        File.WriteAllText(path, "исходник");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
        _inspector
            .Setup(instance => instance.ProbeAsync(path, It.IsAny<CancellationToken>()))
            .ReturnsAsync(probe);

        return path;
    }

    /// <summary>
    /// Повторное измерение уже записанного результата: transcoder читает битрейт
    /// выхода, чтобы дайджест показывал «было → стало».
    /// </summary>
    private void ProbeOutput(string sourcePath, long bitrateKbps)
    {
        _inspector
            .SetupSequence(instance =>
                instance.ProbeAsync(sourcePath, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new MediaProbeResult(BitrateKbps: 50))
            .ReturnsAsync(new MediaProbeResult(BitrateKbps: bitrateKbps));
    }

    /// <summary>
    /// Текст сообщения приватный и вызывается только при перекодировании, которое
    /// здесь не запускается: проверяется он напрямую.
    /// </summary>
    private static object InvokeStatic(string method, params object[] arguments) =>
        typeof(MediaTranscoder)
            .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, arguments)!;

    private sealed class StubEncoder : IMediaEncoder
    {
        public List<string> Calls { get; } = [];

        public List<string> Outputs { get; } = [];

        public string? Error { get; set; }

        public Task<string?> EncodeAsync(
            string sourceFilePath,
            string outputFilePath,
            CancellationToken cancellationToken = default
        )
        {
            Calls.Add(sourceFilePath);
            Outputs.Add(outputFilePath);

            if (Error is not null)
            {
                return Task.FromResult<string?>(Error);
            }

            // Каталог не создаётся намеренно: настоящий ffmpeg родительские
            // каталоги не создаёт, и раньше отсутствие _converted/.tmp
            // превращало каждую конвертацию в «ffmpeg завершился с ошибкой».
            File.WriteAllText(outputFilePath, "перекодировано");
            File.SetLastWriteTimeUtc(outputFilePath, DateTime.UtcNow);

            return Task.FromResult<string?>(null);
        }
    }

    private sealed class StubEnvironment(string webRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRoot;

        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

        public string ApplicationName { get; set; } = "MARS.MediaStorage.Tests";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public string ContentRootPath { get; set; } = webRoot;

        public string EnvironmentName { get; set; } = Environments.Development;
    }
}
