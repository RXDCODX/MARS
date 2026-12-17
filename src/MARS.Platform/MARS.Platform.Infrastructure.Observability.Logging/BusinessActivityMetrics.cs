using System.Diagnostics.Metrics;

namespace MARS.Platform.Infrastructure.Observability.Logging;

/// <summary>
/// Счётчик бизнес-активностей по нормализованным полям записи. Нужен, чтобы
/// Grafana и Prometheus строили графики и рейты без разбора текста логов.
/// </summary>
public static class BusinessActivityMetrics
{
    private static readonly Meter Meter = new("MARS.BusinessActivity", "1.0.0");

    public static readonly Counter<long> Activities = Meter.CreateCounter<long>(
        "mars.business.activities",
        description: "Business activities by service, category, action, outcome and platform",
        unit: null,
        tags:
        [
            new KeyValuePair<string, object?>("service", string.Empty),
            new KeyValuePair<string, object?>("category", string.Empty),
            new KeyValuePair<string, object?>("action", string.Empty),
            new KeyValuePair<string, object?>("outcome", string.Empty),
            new KeyValuePair<string, object?>("platform", string.Empty),
        ]
    );
}
