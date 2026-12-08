using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Отчёт о перекодировании и его разбивка на сообщения Telegram.
/// </summary>
public class MemeMediaTranscodeReportTests
{
    [Fact]
    public void BuildFileReport_MentionsTheSourceProbeAndResult()
    {
        var outcome = TranscodeOutcome.Converted(
            "/wwwroot/Alerts/random_meme/videos/meme.mp4",
            "/wwwroot/Alerts/random_meme/videos/meme.mp4",
            new MediaProbeResult(
                BitrateKbps: 96,
                AverageFrameRate: 29.97,
                RawFrameRate: 60,
                VideoCodecName: "h264",
                AudioCodecName: "aac"
            ),
            replacedOriginal: true,
            outputBitrateKbps: 200,
            outputSizeBytes: 1_500_000
        );

        var report = MemeMediaTranscodePolicy.BuildFileReport(outcome);

        Assert.Contains("Файл: meme.mp4", report);
        Assert.Contains("Исходник: /wwwroot/Alerts/random_meme/videos/meme.mp4", report);
        Assert.Contains("Результат: /wwwroot/Alerts/random_meme/videos/meme.mp4", report);
        Assert.Contains("оригинал заменён перекодированной версией (96 → 200 kbps)", report);
        Assert.Contains("video=h264, audio=aac", report);
        Assert.Contains("average=29.97, raw=60", report);
    }

    /// <summary>
    /// Кэш используется, только если перекод меняет расширение. Тогда отчёт не
    /// должен утверждать, что оригинал заменён.
    /// </summary>
    [Fact]
    public void BuildFileReport_DoesNotClaimReplacement_ForCachedResult()
    {
        var outcome = TranscodeOutcome.Converted(
            "/wwwroot/memes/a.avi",
            "/wwwroot/memes/_converted/hash.mp4",
            new MediaProbeResult(BitrateKbps: 64, VideoCodecName: "mpeg4"),
            replacedOriginal: false,
            outputBitrateKbps: 200,
            outputSizeBytes: 400_000
        );

        var report = MemeMediaTranscodePolicy.BuildFileReport(outcome);

        Assert.Contains("сохранена в кэш", report);
        Assert.DoesNotContain("оригинал заменён", report);
        Assert.Contains("Результат: /wwwroot/memes/_converted/hash.mp4", report);
    }

    /// <summary>
    /// Файл без потока видео: строки про кадры быть не должно, но строка про
    /// MP3 в отчёте остаётся — так же, как в монолите.
    /// </summary>
    [Fact]
    public void BuildFileReport_OmitsFrameRates_ForAudioOnly()
    {
        var outcome = TranscodeOutcome.Unchanged(
            "/wwwroot/meme.ogg",
            MediaType.Audio,
            new MediaProbeResult(BitrateKbps: 64, AudioCodecName: "vorbis")
        );

        var report = MemeMediaTranscodePolicy.BuildFileReport(outcome);

        Assert.DoesNotContain("Кадры:", report);
        Assert.Contains("выставлен MP3", report);
    }

    [Fact]
    public void BuildDigest_ListsConvertedAndFailedFiles()
    {
        var now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        var conversions = new List<MemeTranscodeConversion>
        {
            new()
            {
                FilePath = "Alerts/random_meme/videos/file_2019.mp4",
                Succeeded = true,
                ReplacedOriginal = true,
                SourceBitrateKbps = 50,
                OutputBitrateKbps = 200,
                OutputSizeBytes = 1_200_000,
                OccurredAtUtc = now.AddHours(-2),
            },
            new()
            {
                FilePath = "Alerts/random_meme/videos/file_5865.mp4",
                Succeeded = true,
                ReplacedOriginal = true,
                SourceBitrateKbps = 108,
                OutputBitrateKbps = 201,
                OutputSizeBytes = 600_000,
                OccurredAtUtc = now.AddHours(-1),
            },
            new()
            {
                FilePath = "Alerts/random_meme/animations/file_6020.mp4",
                Succeeded = false,
                Error = "ffmpeg завершился с ошибкой",
                OccurredAtUtc = now,
            },
        };

        var digest = MemeMediaTranscodePolicy.BuildDigest(
            conversions,
            now,
            "Git: изменения не отправлены — push в очереди"
        );

        Assert.Contains("Сконвертировано: 2", digest);
        Assert.Contains("50 → 200 kbps", digest);
        Assert.Contains("оригинал заменён", digest);
        Assert.Contains("Не удалось сконвертировать: 1", digest);
        Assert.Contains("file_6020.mp4 — ffmpeg завершился с ошибкой", digest);
        Assert.Contains("Период: 08.12 10:00 — 08.12 12:00 UTC", digest);
        Assert.Contains("Git: изменения не отправлены", digest);
    }

    [Fact]
    public void BuildDigest_KeepsQuietWhenEverythingSucceeded()
    {
        var now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        var digest = MemeMediaTranscodePolicy.BuildDigest(
            [
                new MemeTranscodeConversion
                {
                    FilePath = "a.mp4",
                    Succeeded = true,
                    ReplacedOriginal = true,
                    OccurredAtUtc = now,
                },
            ],
            now
        );

        Assert.DoesNotContain("Не удалось", digest);
        Assert.DoesNotContain("Git:", digest);
    }

    [Fact]
    public void SplitForTelegram_KeepsShortMessageInOnePart()
    {
        var parts = MemeMediaTranscodePolicy.SplitForTelegram("Перекодирование мемов: сводка");

        Assert.Single(parts);
        Assert.Equal("Перекодирование мемов: сводка", parts[0]);
    }

    /// <summary>
    /// Граница Telegram — 4096 символов; в монолите взято 3900 с запасом. Каждая
    /// часть должна укладываться в лимит, иначе уведомление терялось.
    /// </summary>
    [Fact]
    public void SplitForTelegram_CutsByLinesAndKeepsEveryPartUnderTheLimit()
    {
        var line = new string('x', 100);
        var message = string.Join(Environment.NewLine, Enumerable.Repeat(line, 100));

        var parts = MemeMediaTranscodePolicy.SplitForTelegram(message);

        Assert.True(parts.Count > 1);
        Assert.All(parts, part => Assert.True(part.Length <= 3900));

        // Разрез по строкам съедает разделитель на границе частей, поэтому
        // сравнивается содержимое, а не текст целиком.
        Assert.Equal(line.Length * 100, string.Concat(parts).Count(character => character == 'x'));
    }

    /// <summary>
    /// Строка длиннее лимита режется принудительно: иначе она не поместилась бы
    /// ни в одну часть и потерялась.
    /// </summary>
    [Fact]
    public void SplitForTelegram_ForceCutsAnOversizedLine()
    {
        var message = new string('y', 5000);

        var parts = MemeMediaTranscodePolicy.SplitForTelegram(message);

        Assert.Equal(2, parts.Count);
        Assert.All(parts, part => Assert.True(part.Length <= 3900));
        Assert.Equal(message, string.Concat(parts));
    }

    [Fact]
    public void SplitForTelegram_ReturnsEmptyPart_ForEmptyMessage()
    {
        var parts = MemeMediaTranscodePolicy.SplitForTelegram("   ");

        Assert.Single(parts);
        Assert.Equal(string.Empty, parts[0]);
    }

    /// <summary>
    /// Контейнер после перекодирования: webm остаётся webm, остальное — mp4.
    /// </summary>
    [Fact]
    public void GetTargetFilePath_KeepsWebmAndMovesEverythingElseToMp4()
    {
        Assert.Equal(
            "/memes/a.webm",
            MemeMediaTranscodePolicy.GetTargetFilePath("/memes/a.webm", MediaType.Video)
        );
        Assert.Equal(
            "/memes/a.mp4",
            MemeMediaTranscodePolicy.GetTargetFilePath("/memes/a.avi", MediaType.Video)
        );
        Assert.Equal(
            "/memes/a.ogg",
            MemeMediaTranscodePolicy.GetTargetFilePath("/memes/a.ogg", MediaType.Audio)
        );
    }

    /// <summary>
    /// Замена на месте допустима только при сохранении расширения: иначе путь в
    /// БД перестал бы указывать на файл.
    /// </summary>
    [Fact]
    public void CanReplaceOriginal_RequiresTheSameExtension()
    {
        Assert.True(MemeMediaTranscodePolicy.CanReplaceOriginal("/memes/a.mp4", "/memes/a.mp4"));
        Assert.True(MemeMediaTranscodePolicy.CanReplaceOriginal("/memes/A.MP4", "/memes/a.mp4"));
        Assert.True(MemeMediaTranscodePolicy.CanReplaceOriginal("/memes/a.webm", "/memes/a.webm"));
        Assert.False(MemeMediaTranscodePolicy.CanReplaceOriginal("/memes/a.avi", "/memes/a.mp4"));
        Assert.False(MemeMediaTranscodePolicy.CanReplaceOriginal("/memes/a.mkv", "/memes/a.mp4"));
    }
}
