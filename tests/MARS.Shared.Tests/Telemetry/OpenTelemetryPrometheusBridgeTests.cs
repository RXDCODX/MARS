using System.Diagnostics.Metrics;
using System.IO;
using System.Runtime.Loader;
using System.Text;
using MARS.Platform.Infrastructure.Observability.Telemetry;
using Prometheus;

namespace MARS.Shared.Tests.Telemetry;

[Collection(PrometheusRegistryCollection.Name)]
public class OpenTelemetryPrometheusBridgeTests
{
    [Theory]
    [InlineData("mars.twitch.rewards.redeemed", "mars_twitch_rewards_redeemed")]
    [InlineData("mars.commands.latency_ms", "mars_commands_latency_ms")]
    [InlineData("mars.rabbitmq.consumer_errors", "mars_rabbitmq_consumer_errors")]
    [InlineData("already_valid", "already_valid")]
    [InlineData("Mixed.Case-Name", "Mixed_Case_Name")]
    [InlineData("1st.metric", "_st_metric")]
    [InlineData("2024.value", "_024_value")]
    public void ToPrometheusName_ProducesNamePrometheusNetAccepts(string input, string expected)
    {
        // Регулярное выражение prometheus-net: ^[a-zA-Z_][a-zA-Z0-9_]*$
        var actual = OpenTelemetryPrometheusBridge.ToPrometheusName(input);

        Assert.Equal(expected, actual);
        Assert.Matches("^[a-zA-Z_][a-zA-Z0-9_]*$", actual);
    }

    [Fact]
    public void ToPrometheusName_AcceptsEveryInstrumentNameFromMarsMetrics()
    {
        var meter = new Meter("MARS.NameCheck", "1.0.0");

        try
        {
            var counter = meter.CreateCounter<long>("seed");
            var histogram = meter.CreateHistogram<double>("seed_hist");

            // Имена инструментов в MarsMetrics содержат точки. Проверяем, что
            // нормализация даёт валидное имя для каждого из них.
            var names = new[]
            {
                "mars.interservice.calls",
                "mars.interservice.latency_ms",
                "mars.twitch.events.received",
                "mars.twitch.rewards.redeemed",
                "mars.twitch.rewards.processed",
                "mars.twitch.rewards.failed",
                "mars.twitch.event.processing_ms",
                "mars.media.tracks.played",
                "mars.media.tts.processed",
                "mars.alerts.sent",
                "mars.alerts.by_type",
                "mars.rabbitmq.published",
                "mars.rabbitmq.consumed",
                "mars.rabbitmq.consumer_errors",
                "mars.rabbitmq.unhandled_messages",
                "mars.commands.executed",
                "mars.commands.by_platform",
                "mars.commands.by_name",
                "mars.commands.by_target",
                "mars.commands.succeeded",
                "mars.commands.failed",
                "mars.commands.latency_ms",
                "mars.commands.unknown",
            };

            foreach (var name in names)
            {
                Assert.Matches(
                    "^[a-zA-Z_][a-zA-Z0-9_]*$",
                    OpenTelemetryPrometheusBridge.ToPrometheusName(name)
                );
            }

            // Sanity: сам meter тоже должен принимать точечные имена (в этом суть теста).
            counter.Add(1);
            histogram.Record(1);
        }
        finally
        {
            meter.Dispose();
        }
    }

    [Fact]
    public void Record_DoesNotThrowForDottedInstrumentName()
    {
        // Регрессия на живой баг: prometheus-net бросал ArgumentException на точках
        // в имени, и исключение уходило в вызывающий код — счётчики RabbitMQ
        // роняли каждую публикацию и каждое чтение.
        using var bridge = new OpenTelemetryPrometheusBridge();
        using var meter = new Meter("MARS.BridgeThrow", "1.0.0");

        var counter = meter.CreateCounter<long>("mars.bridge.counter", description: "dotted");
        var histogram = meter.CreateHistogram<double>("mars.bridge.latency_ms", unit: "ms");

        var exception = Record.Exception(() =>
        {
            counter.Add(1);
            histogram.Record(2.5);
        });

        Assert.Null(exception);
    }

    [Fact]
    public async Task Record_ExposesSanitizedNameOnDefaultRegistry()
    {
        using var bridge = new OpenTelemetryPrometheusBridge();
        using var meter = new Meter("MARS.BridgeRegistry", "1.0.0");

        var counter = meter.CreateCounter<long>(
            "mars.bridge.registry.counter",
            description: "dotted"
        );
        counter.Add(7);

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Contains("mars_bridge_registry_counter", exported);
    }

    /// <summary>
    /// Метка измерения обязана попадать в Prometheus: счётчики очередей
    /// различаются по имени очереди, и без метки они слились бы в одно число.
    ///
    /// Регрессия на живой баг: инструмент объявлялся без меток, а вызов передавал
    /// <c>KeyValuePair("queue", …)</c>. prometheus-net бросал ArgumentException
    /// прямо внутри <c>Add</c>, и исключение уходило в
    /// <c>RabbitMqConsumerBase.HandleDeliveryAsync</c> — то есть УСПЕШНО
    /// обработанное сообщение уходило в повтор, а потом в dead-letter.
    /// </summary>
    [Fact]
    public async Task Record_KeepsDeclaredLabels()
    {
        using var bridge = new OpenTelemetryPrometheusBridge();
        using var meter = new Meter("MARS.BridgeLabels", "1.0.0");

        var counter = meter.CreateCounter<long>(
            "mars.bridge.labels.counter",
            description: "tagged",
            unit: null,
            tags: [new KeyValuePair<string, object?>("queue", string.Empty)]
        );

        var exception = Record.Exception(() =>
            counter.Add(3, new KeyValuePair<string, object?>("queue", "orders"))
        );

        Assert.Null(exception);

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Contains("queue=\"orders\"", exported);
    }

    /// <summary>
    /// Значение метки обязано попасть под своё имя, а не под соседнее.
    ///
    /// Регрессия на живой баг: prometheus-net упорядочивает имена меток по
    /// алфавиту, а мост отдавал значения в порядке измерения OTel. В итоге у
    /// <c>mars_business_activities</c> <c>action</c> содержал имя сервиса,
    /// <c>outcome</c> — имя действия, а <c>platform</c> — исход, и фильтр
    /// дашборда по <c>outcome="rejected|failed"</c> не находил ничего.
    /// </summary>
    [Fact]
    public async Task Record_MatchesTagValuesToTheirOwnLabelNames()
    {
        using var bridge = new OpenTelemetryPrometheusBridge();
        using var meter = new Meter("MARS.BridgeLabelMapping", "1.0.0");

        var counter = meter.CreateCounter<long>(
            "mars.bridge.mapping.counter",
            description: "multi label",
            unit: null,
            tags:
            [
                new KeyValuePair<string, object?>("service", string.Empty),
                new("category", string.Empty),
                new("action", string.Empty),
                new("outcome", string.Empty),
            ]
        );

        counter.Add(
            1,
            new KeyValuePair<string, object?>("service", "MARS.Alerts"),
            new KeyValuePair<string, object?>("category", "overlay"),
            new KeyValuePair<string, object?>("action", "playback-confirmed"),
            new KeyValuePair<string, object?>("outcome", "succeeded")
        );

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Contains("service=\"MARS.Alerts\"", exported);
        Assert.Contains("category=\"overlay\"", exported);
        Assert.Contains("action=\"playback-confirmed\"", exported);
        Assert.Contains("outcome=\"succeeded\"", exported);
    }

    /// <summary>
    /// Объявленные метки обязаны совпадать с теми, что передают вызовы в
    /// <c>MarsMetrics</c>: иначе мост создаёт метрику без меток, а измерение
    /// приходит с меткой — ровно тот случай, что ронял каждое сообщение.
    /// </summary>
    [Fact]
    public async Task RabbitMqMetricsAcceptTheTagsTheirCallSitesPass()
    {
        using var bridge = new OpenTelemetryPrometheusBridge();
        var exception = Record.Exception(() =>
        {
            MarsMetrics.RabbitMqPublished.Add(
                1,
                new KeyValuePair<string, object?>("exchange", "mars.events"),
                new KeyValuePair<string, object?>("routing_key", "twitch.chat.send")
            );
            MarsMetrics.RabbitMqConsumed.Add(
                1,
                new KeyValuePair<string, object?>("listener", "RewardAlertListener")
            );
            MarsMetrics.RabbitMqConsumerErrors.Add(
                1,
                new KeyValuePair<string, object?>("listener", "RewardAlertListener")
            );
            MarsMetrics.RabbitMqUnhandledMessages.Add(
                1,
                new KeyValuePair<string, object?>("routing_key", "unknown.event")
            );
        });

        Assert.Null(exception);

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Contains("mars_rabbitmq_consumed", exported);
        Assert.Contains("listener=\"RewardAlertListener\"", exported);
    }

    /// <summary>
    /// Счётчик без единого измерения обязан попасть в /metrics нулём.
    ///
    /// Регрессия на живой баг: prometheus-net создавал серию только в первом
    /// Record, поэтому до первого события панель Grafana показывала «No data»
    /// вместо 0.
    /// </summary>
    [Fact]
    public async Task CounterWithoutMeasurement_IsExportedWithZero()
    {
        using var meter = new Meter("MARS.BridgePrecreate", "1.0.0");
        meter.CreateCounter<long>("mars.bridge.precreate.counter", description: "never measured");

        using var bridge = new OpenTelemetryPrometheusBridge();

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Matches("(?m)^mars_bridge_precreate_counter 0\r?$", exported);
    }

    /// <summary>
    /// Одно имя метрики может быть объявлено двумя инструментами (MarsMetrics и
    /// CommandExecutorService объявляют mars.commands.succeeded независимо),
    /// и предсоздание не имеет права упасть на повторе.
    /// </summary>
    [Fact]
    public async Task DuplicateCounterInstrumentsWithSameName_DoNotThrow()
    {
        using var firstMeter = new Meter("MARS.BridgeDuplicate", "1.0.0");
        using var secondMeter = new Meter("MARS.BridgeDuplicate", "1.0.0");
        var first = firstMeter.CreateCounter<long>("mars.bridge.duplicate.counter");
        var second = secondMeter.CreateCounter<long>("mars.bridge.duplicate.counter");

        using var bridge = new OpenTelemetryPrometheusBridge();

        // Оба инструмента с одним именем сливаются в одну prometheus-серию:
        // если бизнес-код посчитает одно событие через оба, на дашборде будет 2.
        var exception = Record.Exception(() =>
        {
            first.Add(1);
            second.Add(1);
        });

        Assert.Null(exception);

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        // Оба инструмента пишут в один prometheus-счётчик по имени.
        Assert.Matches("(?m)^mars_bridge_duplicate_counter 2\r?$", exported);
    }

    /// <summary>
    /// UpDownCounter не предсоздаётся gauge'ом: ноль означал бы ложное
    /// состояние (mars.telegram.bot_connected = «бот отключён»), пока бот жив.
    /// Серия обязана появиться только после измерения.
    /// </summary>
    [Fact]
    public async Task UpDownCounter_IsNotPreCreatedAsGauge()
    {
        using var meter = new Meter("MARS.BridgeUpDown", "1.0.0");
        var upDown = meter.CreateUpDownCounter<int>(
            "mars.bridge.updown.never",
            description: "connection state"
        );

        using var bridge = new OpenTelemetryPrometheusBridge();

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        Assert.DoesNotContain("mars_bridge_updown_never", exported);

        upDown.Add(1);

        using var measured = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            measured,
            TestContext.Current.CancellationToken
        );

        var measuredText = Encoding.UTF8.GetString(measured.ToArray());

        Assert.Matches("(?m)^mars_bridge_updown_never 1\r?$", measuredText);
    }

    /// <summary>
    /// Мост обязан сам инициализировать MarsMetrics: инструменты объявлены
    /// полями статического класса и без явного запуска не существовали бы до
    /// первого события, а панель показывала бы «No data» вместо нуля.
    ///
    /// MarsMetrics статичен на весь процесс, и в общем контексте теста вызов из
    /// конструктора моста неотличим от no-op: любой другой тест мог уже
    /// инициализировать класс. Поэтому копия сборки Telemetry загружается в
    /// отдельный AssemblyLoadContext со своим статическим состоянием, и
    /// MeterListener увидит объявленные инструменты только если их действительно
    /// создал конструктор моста.
    /// </summary>
    [Fact]
    public void Bridge_InitializesMarsMetricsSoDeclaredInstrumentsArePublished()
    {
        var published = new HashSet<string>(StringComparer.Ordinal);

        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, _) =>
            {
                if (instrument.Meter.Name.StartsWith("MARS.", StringComparison.Ordinal))
                {
                    published.Add(instrument.Name);
                }
            },
        };
        listener.Start();

        var context = new AssemblyLoadContext("MARS.BridgeProbe", isCollectible: true);
        try
        {
            var assembly = context.LoadFromAssemblyPath(
                typeof(OpenTelemetryPrometheusBridge).Assembly.Location
            );
            var bridgeType = assembly.GetType(
                typeof(OpenTelemetryPrometheusBridge).FullName!,
                throwOnError: true
            )!;

            using var bridge = (IDisposable)Activator.CreateInstance(bridgeType)!;

            Assert.Contains("mars.alerts.sent", published);
            Assert.Contains("mars.telegram.bot_connected", published);
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>
    /// Предсоздание не имеет права уронить конструктор моста: имя метрики могло
    /// уже достаться метрике другого типа в общем реестре, а InstrumentPublished
    /// вызывается прямо из MeterListener.Start.
    /// </summary>
    [Fact]
    public void PreCreation_DoesNotThrowWhenNameIsTakenByAnotherMetricType()
    {
        Metrics.CreateGauge("mars_bridge_collision_counter", "occupied by a gauge");

        using var meter = new Meter("MARS.BridgeCollision", "1.0.0");
        var counter = meter.CreateCounter<long>("mars.bridge.collision.counter");

        var exception = Record.Exception(() =>
        {
            using var bridge = new OpenTelemetryPrometheusBridge();
            counter.Add(1);
        });

        Assert.Null(exception);
    }

    /// <summary>
    /// Одно имя с разным набором меток: второй инструмент обязан быть пропущен.
    /// Иначе WithLabels получает больше значений, чем объявил счётчик, и
    /// ArgumentException уходит в бизнес-вызов.
    /// </summary>
    [Fact]
    public async Task SameNameWithDifferentLabels_IsSkippedWithoutThrowing()
    {
        using var firstMeter = new Meter("MARS.BridgeLabelsFirst", "1.0.0");
        using var secondMeter = new Meter("MARS.BridgeLabelsSecond", "1.0.0");
        var first = firstMeter.CreateCounter<long>(
            "mars.bridge.label.collision.counter",
            description: "one label",
            unit: null,
            tags: [new KeyValuePair<string, object?>("queue", string.Empty)]
        );
        var second = secondMeter.CreateCounter<long>(
            "mars.bridge.label.collision.counter",
            description: "two labels",
            unit: null,
            tags:
            [
                new KeyValuePair<string, object?>("queue", string.Empty),
                new("listener", string.Empty),
            ]
        );

        using var bridge = new OpenTelemetryPrometheusBridge();

        var exception = Record.Exception(() =>
        {
            first.Add(1, new KeyValuePair<string, object?>("queue", "orders"));
            second.Add(
                1,
                new KeyValuePair<string, object?>("queue", "orders"),
                new KeyValuePair<string, object?>("listener", "RewardAlertListener")
            );
        });

        Assert.Null(exception);

        using var stream = new MemoryStream();
        await Metrics.DefaultRegistry.CollectAndExportAsTextAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        var exported = Encoding.UTF8.GetString(stream.ToArray());

        // Порядок объявления инструментов не определён, поэтому проверяется,
        // что записался ровно один из них, а не который именно.
        var series = exported
            .Split('\n')
            .Where(line =>
                line.StartsWith("mars_bridge_label_collision_counter{", StringComparison.Ordinal)
            )
            .Select(line => line.Trim())
            .ToArray();

        Assert.Single(series);
        Assert.EndsWith(" 1", series[0]);
    }
}
