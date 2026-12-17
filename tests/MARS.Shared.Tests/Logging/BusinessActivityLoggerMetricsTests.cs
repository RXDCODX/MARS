using System.Diagnostics.Metrics;
using MARS.Platform.Infrastructure.Observability.Logging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Shared.Tests.Logging;

/// <summary>
/// Каждая бизнес-активность обязана увеличивать Prometheus-счётчик с
/// нормализованными метками — по ним Grafana строит панели и рейты.
/// </summary>
public class BusinessActivityLoggerMetricsTests
{
    [Fact]
    public void Log_Увеличивает_Счётчик_БизнесАктивностей_С_НормализованнымиМетками()
    {
        var measurements = new List<(long Value, Dictionary<string, string> Tags)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (
                instrument.Meter.Name == "MARS.BusinessActivity"
                && instrument.Name == "mars.business.activities"
            )
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>(
            (_, value, tags, _) =>
            {
                measurements.Add(
                    (
                        value,
                        tags.ToArray()
                            .ToDictionary(
                                tag => tag.Key,
                                tag => tag.Value?.ToString() ?? string.Empty
                            )
                    )
                );
            }
        );
        listener.Start();

        var logger = new BusinessActivityLogger(
            NullLogger<BusinessActivityLogger>.Instance,
            "MARS.Twitch"
        );

        logger.Log(
            new BusinessActivity
            {
                Category = "Twitch-Reward",
                Action = "reward-redeemed",
                Outcome = BusinessActivityOutcome.Rejected,
                Platform = "Twitch",
                Summary = "test",
            }
        );

        var measurement = Assert.Single(measurements);
        Assert.Equal(1, measurement.Value);
        Assert.Equal("MARS.Twitch", measurement.Tags["service"]);
        Assert.Equal("twitch-reward", measurement.Tags["category"]);
        Assert.Equal("reward-redeemed", measurement.Tags["action"]);
        Assert.Equal("rejected", measurement.Tags["outcome"]);
        Assert.Equal("Twitch", measurement.Tags["platform"]);
    }
}
