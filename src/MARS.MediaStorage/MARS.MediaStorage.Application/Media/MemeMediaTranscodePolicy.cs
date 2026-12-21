using System.Globalization;
using System.Text;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Решения и отчёты по перекодированию мемов. Правила перенесены из
/// <c>TwitchMediaPreparationService</c> и <c>TwitchMediaTranscodeWorker</c>
/// монолита и вынесены в чистые функции: проверять их можно без ffmpeg и без БД.
/// </summary>
public static class MemeMediaTranscodePolicy
{
    private const int MinimumAudioBitrateKbps = 128;

    /// <summary>
    /// Порог, ниже которого видео считается требующим перекода. Публичный,
    /// потому что воркер проверяет им результат: если после перекода битрейт
    /// всё ещё ниже, файл нельзя оставлять в обходе — он перекодировался бы
    /// бесконечно.
    /// </summary>
    private const int MinimumVideoBitrateKbps = 128;

    private const string WebmExtension = ".webm";

    private const string Mp4Extension = ".mp4";

    /// <summary>
    /// Битрейт, который выставляется при перекодировании. Ниже порога
    /// <see cref="MinimumVideoBitrateKbps"/> его опускать нельзя: правило
    /// «битрейт &lt; 128 ⇒ нужен перекод» иначе не станет ложным никогда, и файл
    /// будет перекодироваться бесконечно. Запас в 72 kbps покрывает
    /// округление ffprobe при целочисленном делении.
    /// </summary>
    private const int OutputVideoBitrateKbps = 200;

    /// <summary>Аудио после перекода: MP3 128 kbps, как в монолите.</summary>
    private const int OutputAudioBitrateKbps = MinimumAudioBitrateKbps;

    /// <summary>
    /// Нужен ли перекод. Порог битрейта и признак переменной частоты кадров
    /// взяты из монолита; проверка кодеков — тоже оттуда: mp4 обязан быть
    /// h264 + mp3, webm — vp8.
    /// </summary>
    public static bool NeedsTranscoding(
        MediaType mediaType,
        MediaProbeResult probe,
        string? targetExtension
    )
    {
        if (mediaType != MediaType.Video)
        {
            return false;
        }

        var hasLowBitrate = probe.BitrateKbps < MinimumVideoBitrateKbps;
        var hasVariableFrameRate = IsVariableFrameRate(probe.AverageFrameRate, probe.RawFrameRate);
        var extension = string.IsNullOrWhiteSpace(targetExtension)
            ? Mp4Extension
            : targetExtension.TrimStart('.').ToLowerInvariant();

        if (extension == WebmExtension.TrimStart('.'))
        {
            return hasLowBitrate
                || hasVariableFrameRate
                || !string.Equals(probe.VideoCodecName, "vp8", StringComparison.OrdinalIgnoreCase);
        }

        var needsH264 = !string.Equals(
            probe.VideoCodecName,
            "h264",
            StringComparison.OrdinalIgnoreCase
        );
        var needsMp3Audio =
            probe.AudioCodecName is not null
            && !string.Equals(probe.AudioCodecName, "mp3", StringComparison.OrdinalIgnoreCase);

        return hasLowBitrate || hasVariableFrameRate || needsH264 || needsMp3Audio;
    }

    /// <summary>
    /// Расхождение average и rfr больше 0.01 fps — переменная частота кадров.
    /// Меньше — шум округления в ffprobe.
    /// </summary>
    public static bool IsVariableFrameRate(double? averageFrameRate, double? rawFrameRate)
    {
        return averageFrameRate is > 0
            && rawFrameRate is > 0
            && Math.Abs(averageFrameRate.Value - rawFrameRate.Value) > 0.01;
    }

    /// <summary>
    /// Куда класть перекодированный файл: webm остаётся webm, всё остальное
    /// переезжает в mp4.
    /// </summary>
    public static string GetTargetFilePath(string sourceFilePath, MediaType mediaType)
    {
        if (mediaType != MediaType.Video)
        {
            return sourceFilePath;
        }

        return string.Equals(
            Path.GetExtension(sourceFilePath),
            WebmExtension,
            StringComparison.OrdinalIgnoreCase
        )
            ? Path.ChangeExtension(sourceFilePath, WebmExtension)
            : Path.ChangeExtension(sourceFilePath, Mp4Extension);
    }

    /// <summary>
    /// Можно ли заменить оригинал результатом на месте.
    /// </summary>
    /// <remarks>
    /// Замена сохраняет путь файла, поэтому не требует правок в БД. Если
    /// перекод меняет расширение (mkv/avi/mov → mp4), путь стал бы неверным:
    /// такие файлы уходят в кэш <c>_converted</c>.
    /// </remarks>
    public static bool CanReplaceOriginal(string sourceFilePath, string targetFilePath)
    {
        return string.Equals(
            Path.GetExtension(sourceFilePath),
            Path.GetExtension(targetFilePath),
            StringComparison.OrdinalIgnoreCase
        );
    }

    /// <summary>
    /// Отчёт по одному файлу: что за файл, что с ним сделали, какие кодеки были
    /// на входе. Текст правдив: путь результата отличатся от исходника только
    /// при работе через кэш.
    /// </summary>
    public static string BuildFileReport(TranscodeOutcome outcome)
    {
        var report = new StringBuilder();
        var sourceFilePath = outcome.SourceFilePath;
        var detectedBitrateText = outcome.SourceProbe.BitrateKbps is > 0
            ? $"{outcome.SourceProbe.BitrateKbps} kbps"
            : "unknown";
        var bitrateChange = BuildBitrateChange(outcome);

        report.AppendLine($"Файл: {Path.GetFileName(sourceFilePath)}");
        report.AppendLine("Тип: видео");
        report.AppendLine($"Исходник: {sourceFilePath}");
        report.AppendLine($"Результат: {outcome.PlayablePath}");
        report.AppendLine(
            outcome.ReplacedOriginal
                ? $"Что сделано: оригинал заменён перекодированной версией ({bitrateChange})"
                : $"Что сделано: перекодированная версия сохранена в кэш ({bitrateChange})"
        );
        report.AppendLine($"Подробности: исходная битрейт-оценка {detectedBitrateText}");
        report.AppendLine(
            $"Кодеки источника: video={outcome.SourceProbe.VideoCodecName ?? "unknown"}, audio={outcome.SourceProbe.AudioCodecName ?? "unknown"}"
        );

        if (outcome.MediaType == MediaType.Video)
        {
            report.AppendLine(
                $"Кадры: average={FormatFrameRate(outcome.SourceProbe.AverageFrameRate)}, raw={FormatFrameRate(outcome.SourceProbe.RawFrameRate)}"
            );
        }
        else
        {
            report.AppendLine(
                $"Изменения: выставлен MP3, {MinimumAudioBitrateKbps} kbps, убраны видео-данные и метаданные"
            );
        }

        return report.ToString().TrimEnd();
    }

    /// <summary>
    /// Суточный дайджест: все конвертации, накопившиеся с прошлой отправки,
    /// плюс состояние git-синхронизации, потому что замена оригиналов меняет
    /// tracked-файлы медиарепозитория.
    /// </summary>
    public static string BuildDigest(
        IReadOnlyList<MemeTranscodeConversion> conversions,
        DateTimeOffset nowUtc,
        string? gitNote = null
    )
    {
        var converted = conversions.Where(conversion => conversion.Succeeded).ToList();
        var failed = conversions.Where(conversion => !conversion.Succeeded).ToList();
        var periodStart =
            conversions.Count > 0
                ? conversions.Min(conversion => conversion.OccurredAtUtc)
                : nowUtc;

        var digest = new StringBuilder();
        digest.AppendLine("Перекодирование мемов: сводка");
        digest.AppendLine($"Период: {FormatMoment(periodStart)} — {FormatMoment(nowUtc)} UTC");
        digest.AppendLine($"Сконвертировано: {converted.Count}");

        for (var index = 0; index < converted.Count; index++)
        {
            var conversion = converted[index];
            var sizeText = conversion.OutputSizeBytes is > 0
                ? $", {FormatSize(conversion.OutputSizeBytes.Value)}"
                : string.Empty;
            var action = conversion.ReplacedOriginal ? "оригинал заменён" : "сохранено в кэш";

            digest.AppendLine(
                $"{index + 1}. {conversion.FilePath} — {BuildBitrateChange(conversion)}{sizeText}, {action}"
            );
        }

        if (failed.Count > 0)
        {
            digest.AppendLine();
            digest.AppendLine($"Не удалось сконвертировать: {failed.Count}");

            for (var index = 0; index < failed.Count; index++)
            {
                var conversion = failed[index];
                var error = string.IsNullOrWhiteSpace(conversion.Error)
                    ? "неизвестная ошибка"
                    : conversion.Error;

                digest.AppendLine($"{index + 1}. {conversion.FilePath} — {error}");
            }
        }

        if (!string.IsNullOrWhiteSpace(gitNote))
        {
            digest.AppendLine();
            digest.AppendLine(gitNote);
        }

        return digest.ToString().TrimEnd();
    }

    /// <summary>
    /// Режет отчёт на части по 3900 символов — предел одного сообщения
    /// Telegram. Разрез идёт по строкам; строка длиннее предела режется
    /// принудительно, иначе уведомление молча потерялось бы.
    /// </summary>
    public static IReadOnlyList<string> SplitForTelegram(string message)
    {
        const int maxLength = 3900;

        var parts = new List<string>();

        if (string.IsNullOrWhiteSpace(message))
        {
            parts.Add(string.Empty);

            return parts;
        }

        var lines = message.Split(Environment.NewLine);
        var chunk = new StringBuilder();

        foreach (var line in lines)
        {
            var candidate = chunk.Length == 0 ? line : Environment.NewLine + line;

            if (chunk.Length + candidate.Length <= maxLength)
            {
                chunk.Append(candidate);
                continue;
            }

            if (chunk.Length > 0)
            {
                parts.Add(chunk.ToString());
                chunk.Clear();
            }

            if (line.Length <= maxLength)
            {
                chunk.Append(line);
                continue;
            }

            for (var start = 0; start < line.Length; start += maxLength)
            {
                parts.Add(line.Substring(start, Math.Min(maxLength, line.Length - start)));
            }
        }

        if (chunk.Length > 0)
        {
            parts.Add(chunk.ToString());
        }

        return parts;
    }

    private static string BuildBitrateChange(TranscodeOutcome outcome) =>
        BuildBitrateChange(
            outcome.SourceProbe.BitrateKbps,
            outcome.OutputBitrateKbps ?? OutputVideoBitrateKbps
        );

    private static string BuildBitrateChange(MemeTranscodeConversion conversion) =>
        BuildBitrateChange(
            conversion.SourceBitrateKbps,
            conversion.OutputBitrateKbps ?? OutputVideoBitrateKbps
        );

    private static string BuildBitrateChange(long? sourceBitrateKbps, long? outputBitrateKbps)
    {
        var sourceText = sourceBitrateKbps is > 0
            ? sourceBitrateKbps.Value.ToString(CultureInfo.InvariantCulture)
            : "unknown";
        var outputText = outputBitrateKbps is > 0
            ? outputBitrateKbps.Value.ToString(CultureInfo.InvariantCulture)
            : "unknown";

        return $"{sourceText} → {outputText} kbps";
    }

    private static string FormatSize(long bytes)
    {
        var megabytes = bytes / 1024d / 1024d;

        return megabytes >= 1
            ? $"{megabytes.ToString("0.0", CultureInfo.InvariantCulture)} МБ"
            : $"{Math.Max(1, bytes / 1024d).ToString("0", CultureInfo.InvariantCulture)} КБ";
    }

    private static string FormatMoment(DateTimeOffset moment) =>
        moment.ToUniversalTime().ToString("dd.MM HH:mm", CultureInfo.InvariantCulture);

    private static string FormatFrameRate(double? frameRate)
    {
        // InvariantCulture: отчёт уходит в Telegram и в лог, поэтому десятичная
        // запятая в тексте зависела бы от локали контейнера.
        return frameRate is > 0
            ? frameRate.Value.ToString("0.##", CultureInfo.InvariantCulture)
            : "unknown";
    }
}
