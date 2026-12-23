using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Text;
using Prometheus;

namespace MARS.Platform.Infrastructure.Observability.Telemetry;

/// <summary>
/// Мост между метриками OpenTelemetry (<see cref="System.Diagnostics.Metrics"/>) и prometheus-net.
/// Без него счётчики из <see cref="MarsMetrics"/> не попадали бы в эндпоинт /metrics,
/// потому что сам prometheus-net ничего не знает про OTel Meter.
/// </summary>
public sealed class OpenTelemetryPrometheusBridge : IDisposable
{
    private const string MeterNamePrefix = "MARS.";

    private readonly MeterListener _listener;

    // Ключ — имя метрики, а внутри лежит ещё и отсортированный набор имён меток:
    // одно имя может быть объявлено инструментами с разными метками, и
    // prometheus-net такое объявление не принимает. Запись с Counter = null
    // означает «это имя уже занято другим набором меток или сломанной метрикой»,
    // и измерение по ней пропускается вместо исключения.
    private readonly Dictionary<string, CounterEntry> _counters = [];
    private readonly Dictionary<string, Gauge> _gauges = [];
    private readonly Dictionary<string, Histogram> _histograms = [];
    private readonly object _sync = new();

    public OpenTelemetryPrometheusBridge()
    {
        _listener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name.StartsWith(MeterNamePrefix, StringComparison.Ordinal))
                {
                    listener.EnableMeasurementEvents(instrument);
                    PreCreateCounter(instrument);
                }
            },
        };

        _listener.SetMeasurementEventCallback<long>(
            (instrument, value, tags, _) => Record(instrument, value, tags)
        );
        _listener.SetMeasurementEventCallback<double>(
            (instrument, value, tags, _) => Record(instrument, value, tags)
        );
        _listener.SetMeasurementEventCallback<int>(
            (instrument, value, tags, _) => Record(instrument, (long)value, tags)
        );
        _listener.SetMeasurementEventCallback<decimal>(
            (instrument, value, tags, _) => Record(instrument, (double)value, tags)
        );

        _listener.Start();
        MarsMetrics.EnsureInitialized();
    }

    /// <summary>
    /// Создаёт prometheus-счётчик до первого измерения, чтобы серия уже
    /// существовала со значением 0: иначе панель Grafana до первого события
    /// показывала «No data», а не ноль.
    ///
    /// Счётчик с метками предсоздать нельзя — значения меток известны только
    /// из измерения, поэтому у него появится лишь объявление семейства.
    ///
    /// Gauge и histogram сюда не входят сознательно: у UpDownCounter ноль был
    /// бы ложным состоянием (например, «бот отключён»), а гистограмма без
    /// наблюдений бессмысленна.
    /// </summary>
    private void PreCreateCounter(Instrument instrument)
    {
        if (
            instrument is not (Counter<long> or Counter<int> or Counter<double> or Counter<decimal>)
        )
        {
            return;
        }

        var metricName = ToPrometheusName(instrument.Name);
        var labelNames = ExtractLabelNames(instrument);

        lock (_sync)
        {
            GetOrCreateCounter(metricName, instrument, labelNames);
        }
    }

    // Вызывается под _sync. Повторное объявление того же имени с тем же набором
    // меток (MarsMetrics и CommandExecutorService объявляют
    // mars.commands.succeeded разными инструментами) обязано вернуть
    // существующий счётчик, а не упасть. Другое имя метки или ошибку
    // prometheus-net возвращают как null: InstrumentPublished вызывается из
    // MeterListener.Start и Meter.CreateCounter, и исключение оттуда уронило бы
    // конструктор моста или статический инициализатор бизнес-класса.
    private Counter? GetOrCreateCounter(
        string metricName,
        Instrument instrument,
        string[] labelNames
    )
    {
        var labelKey = string.Join(",", labelNames.OrderBy(name => name, StringComparer.Ordinal));

        if (_counters.TryGetValue(metricName, out var entry))
        {
            return entry.LabelKey == labelKey ? entry.Counter : null;
        }

        Counter? counter = null;

        try
        {
            counter = Metrics.CreateCounter(metricName, GetHelp(instrument), labelNames);
        }
        catch (Exception)
        {
            // Имя могло уже достаться метрике другого типа (gauge, histogram)
            // в том же реестре, либо набор меток недопустим.
        }

        _counters[metricName] = new CounterEntry(labelKey, counter);
        return counter;
    }

    private void Record(
        Instrument instrument,
        double measurement,
        ReadOnlySpan<KeyValuePair<string, object?>> tags
    )
    {
        var metricName = ToPrometheusName(instrument.Name);
        var labelNames = ExtractLabelNames(instrument);
        var labelValues = ExtractLabelValues(labelNames, tags);

        lock (_sync)
        {
            switch (instrument)
            {
                case Counter<long>:
                case Counter<int>:
                case Counter<double>:
                case Counter<decimal>:
                    var counter = GetOrCreateCounter(metricName, instrument, labelNames);

                    if (counter is null)
                    {
                        break;
                    }

                    if (labelValues.Length == 0)
                    {
                        counter.Inc(measurement);
                    }
                    else
                    {
                        counter.WithLabels(labelValues).Inc(measurement);
                    }

                    break;

                case UpDownCounter<long>:
                case UpDownCounter<int>:
                case UpDownCounter<double>:
                case UpDownCounter<decimal>:
                    if (!_gauges.TryGetValue(metricName, out var gauge))
                    {
                        gauge = Metrics.CreateGauge(metricName, GetHelp(instrument), labelNames);
                        _gauges[metricName] = gauge;
                    }

                    if (labelValues.Length == 0)
                    {
                        gauge.Set(measurement);
                    }
                    else
                    {
                        gauge.WithLabels(labelValues).Set(measurement);
                    }

                    break;

                case Histogram<long>:
                case Histogram<int>:
                case Histogram<double>:
                case Histogram<decimal>:
                    if (!_histograms.TryGetValue(metricName, out var histogram))
                    {
                        histogram = Metrics.CreateHistogram(
                            metricName,
                            GetHelp(instrument),
                            labelNames
                        );
                        _histograms[metricName] = histogram;
                    }

                    if (labelValues.Length == 0)
                    {
                        histogram.Observe(measurement);
                    }
                    else
                    {
                        histogram.WithLabels(labelValues).Observe(measurement);
                    }

                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>
    /// Имена меток берутся из объявления инструмента, а не из измерения.
    ///
    /// Prometheus создаёт метрику по списку имён меток, и <c>WithLabels</c>
    /// обязан передать ровно столько же значений. Инструмент без объявленных
    /// меток, измеренный с меткой, ронял мост ArgumentException — и это
    /// исключение уходило в вызывающий код.
    /// </summary>
    private static string[] ExtractLabelNames(Instrument instrument)
    {
        var names = new List<string>();

        if (instrument.Tags is not null)
        {
            foreach (var tag in instrument.Tags)
            {
                names.Add(tag.Key);
            }
        }

        return [.. names];
    }

    /// <summary>
    /// Приводит имя инструмента OTel к допустимому для Prometheus.
    /// Имена в <see cref="MarsMetrics"/> содержат точки («mars.twitch.rewards.redeemed»),
    /// а prometheus-net валидирует имя регулярным выражением
    /// ^[a-zA-Z_][a-zA-Z0-9_]*$ и бросает ArgumentException. Исключение прилетало
    /// в вызывающий код: каждая публикация и каждое чтение из RabbitMQ роняли
    /// счётчик, а в <c>RabbitMqConsumerBase</c> падение после успешного ack
    /// попадало в catch обработки сообщения и засчитывалось как ошибка.
    /// </summary>
    internal static string ToPrometheusName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        var builder = new StringBuilder(name.Length);

        for (var i = 0; i < name.Length; i++)
        {
            var symbol = name[i];

            var isAllowed =
                (symbol >= 'a' && symbol <= 'z')
                || (symbol >= 'A' && symbol <= 'Z')
                || (symbol >= '0' && symbol <= '9')
                || symbol == '_';

            if (i == 0 && symbol >= '0' && symbol <= '9')
            {
                isAllowed = false;
            }

            builder.Append(isAllowed ? symbol : '_');
        }

        return builder.ToString();
    }

    private static string GetHelp(Instrument instrument)
    {
        return string.IsNullOrWhiteSpace(instrument.Description)
            ? instrument.Name
            : instrument.Description;
    }

    /// <summary>
    /// Значения меток в порядке имён, а не в порядке измерения.
    ///
    /// Prometheus-net упорядочивает имена меток по алфавиту, а
    /// <c>WithLabels</c> сопоставляет значения позиционно. Порядок тегов в
    /// измерении OTel произволен, поэтому значения обязаны раскладываться по
    /// своим именам: иначе у <c>mars_business_activities</c> поле
    /// <c>outcome</c> содержало имя действия, а исход попадал в
    /// <c>platform</c>.
    ///
    /// Объявленной метки, которой нет в измерении, здесь соответствует пустая
    /// строка: <c>WithLabels</c> требует ровно столько значений, сколько имён
    /// объявил инструмент.
    /// </summary>
    private static string[] ExtractLabelValues(
        string[] labelNames,
        ReadOnlySpan<KeyValuePair<string, object?>> tags
    )
    {
        if (labelNames.Length == 0)
        {
            return [];
        }

        var orderedNames = labelNames.OrderBy(name => name, StringComparer.Ordinal);
        var values = new string[labelNames.Length];
        var index = 0;

        foreach (var name in orderedNames)
        {
            var value = string.Empty;

            foreach (var tag in tags)
            {
                if (string.Equals(tag.Key, name, StringComparison.Ordinal))
                {
                    value = tag.Value?.ToString() ?? string.Empty;
                    break;
                }
            }

            values[index++] = value;
        }

        return values;
    }

    public void Dispose()
    {
        _listener.Dispose();
    }

    private sealed record CounterEntry(string LabelKey, Counter? Counter);
}
