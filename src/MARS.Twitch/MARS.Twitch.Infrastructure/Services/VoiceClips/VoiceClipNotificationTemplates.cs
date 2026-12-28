using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using MARS.Shared.Constants.Twitch;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public static class VoiceClipNotificationTemplates
{
    private static readonly Regex PlaceholderPattern = new(@"\{([^{}]*)\}");
    private static readonly HashSet<string> KnownPlaceholders =
    [
        "phrase",
        "clipUrl",
        "editUrl",
        "clipId",
        "source",
        "createdAt",
    ];
    private const string PlaceholdersList =
        "{phrase}, {clipUrl}, {editUrl}, {clipId}, {source}, {createdAt}";

    public static string? Validate(string? template, bool channelEnabled, string channelName)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return channelEnabled
                ? $"Шаблон уведомления {channelName} не может быть пустым."
                : null;
        }

        if (template.Length > VoiceClipConstants.MaxNotificationTemplateLength)
        {
            return $"Шаблон уведомления {channelName} не должен превышать "
                + $"{VoiceClipConstants.MaxNotificationTemplateLength} символов.";
        }

        foreach (Match match in PlaceholderPattern.Matches(template))
        {
            var name = match.Groups[1].Value;
            if (!KnownPlaceholders.Contains(name))
            {
                return $"Неизвестный плейсхолдер {{{name}}} в шаблоне уведомления "
                    + $"{channelName}. Доступны: {PlaceholdersList}.";
            }
        }

        return null;
    }

    public static string Render(string template, VoiceClipNotificationData data, bool htmlEncode)
    {
        return PlaceholderPattern.Replace(
            template,
            match =>
            {
                var value = match.Groups[1].Value switch
                {
                    "phrase" => data.Phrase,
                    "clipUrl" => data.ClipUrl ?? string.Empty,
                    "editUrl" => data.EditUrl ?? string.Empty,
                    "clipId" => data.ClipId ?? string.Empty,
                    "source" => FormatSource(data.Source),
                    "createdAt" => FormatCreatedAt(data.CreatedAtUtc),
                    _ => null,
                };

                if (value is null)
                {
                    return match.Value;
                }

                return htmlEncode ? WebUtility.HtmlEncode(value) : value;
            }
        );
    }

    private static string FormatSource(string source) =>
        source switch
        {
            VoiceClipConstants.SourceAuto => "голос",
            VoiceClipConstants.SourceManual => "вручную",
            _ => source,
        };

    private static string FormatCreatedAt(DateTime value) =>
        AsUtc(value).ToString("dd.MM.yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static DateTime AsUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
}
