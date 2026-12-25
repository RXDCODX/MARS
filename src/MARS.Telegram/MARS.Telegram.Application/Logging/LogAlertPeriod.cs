using System.Globalization;
using System.Text.RegularExpressions;
using static MARS.Shared.Constants.Telegram.TelegramLogAlertConstants;

namespace MARS.Telegram.Application.Logging;

/// <summary>
/// Период сбора ошибок и отправки сводки в Telegram.
/// </summary>
/// <remarks>
/// Значение приходит из <c>MARS_LOG_ALERT_PERIOD</c> в формате Prometheus/Alertmanager:
/// последовательность пар «число + единица» (<c>12h</c>, <c>30m</c>, <c>1d</c>).
/// </remarks>
public readonly record struct LogAlertPeriod
{
    private static readonly Regex Pattern = new(
        "^([0-9]+[smhd])+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex Part = new(
        "([0-9]+)([smhd])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private LogAlertPeriod(string value, TimeSpan duration)
    {
        Value = value;
        Duration = duration;
    }

    public string Value { get; }

    public TimeSpan Duration { get; }

    public string ExploreFrom => $"now-{Value}";

    public static LogAlertPeriod Default => Parse(DefaultPeriod);

    public static LogAlertPeriod Parse(string? value)
    {
        var normalized = string.IsNullOrWhiteSpace(value)
            ? DefaultPeriod
            : value.Trim().ToLowerInvariant();

        if (!Pattern.IsMatch(normalized))
        {
            throw new FormatException(
                $"Некорректный MARS_LOG_ALERT_PERIOD={value}: ожидается формат вроде 12h, 30m или 1d."
            );
        }

        long totalSeconds = 0;
        foreach (Match match in Part.Matches(normalized))
        {
            var amount = long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            totalSeconds += match.Groups[2].Value switch
            {
                "s" => amount,
                "m" => amount * 60,
                "h" => amount * 3600,
                "d" => amount * 86_400,
                _ => 0,
            };
        }

        if (totalSeconds <= 0)
        {
            throw new FormatException(
                $"Некорректный MARS_LOG_ALERT_PERIOD={value}: период должен быть больше нуля."
            );
        }

        return new LogAlertPeriod(normalized, TimeSpan.FromSeconds(totalSeconds));
    }
}
