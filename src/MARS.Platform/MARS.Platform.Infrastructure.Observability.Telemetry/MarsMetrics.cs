using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;

namespace MARS.Platform.Infrastructure.Observability.Telemetry;

public static class MarsMetrics
{
    /// <summary>
    /// Гарантирует, что все инструменты созданы.
    ///
    /// <see cref="OpenTelemetryPrometheusBridge"/> вызывает это после подписки:
    /// InstrumentPublished приходит в момент создания инструмента, поэтому без
    /// явного запуска типа счётчики, объявленные ниже, не попали бы в /metrics
    /// до первого события.
    /// </summary>
    public static void EnsureInitialized()
    {
        RuntimeHelpers.RunClassConstructor(typeof(MarsMetrics).TypeHandle);
    }

    private static readonly Meter Core = new("MARS.Core", "1.0.0");
    private static readonly Meter Twitch = new("MARS.Twitch", "1.0.0");
    private static readonly Meter Media = new("MARS.Media", "1.0.0");
    private static readonly Meter Alerts = new("MARS.Alerts", "1.0.0");
    private static readonly Meter RabbitMq = new("MARS.RabbitMQ", "1.0.0");
    private static readonly Meter Commands = new("MARS.Commands", "1.0.0");
    private static readonly Meter Telegram = new("MARS.Telegram", "1.0.0");

    // Core
    public static readonly Counter<long> InterServiceCalls = Core.CreateCounter<long>(
        "mars.interservice.calls",
        description: "Inter-service HTTP calls"
    );
    public static readonly Histogram<double> InterServiceLatency = Core.CreateHistogram<double>(
        "mars.interservice.latency_ms",
        unit: "ms",
        description: "Inter-service call latency"
    );

    // Twitch
    public static readonly Counter<long> TwitchEventsReceived = Twitch.CreateCounter<long>(
        "mars.twitch.events.received",
        description: "Twitch events received"
    );
    public static readonly Counter<long> TwitchRewardsRedeemed = Twitch.CreateCounter<long>(
        "mars.twitch.rewards.redeemed",
        description: "Twitch rewards redeemed"
    );
    public static readonly Counter<long> TwitchRewardsProcessed = Twitch.CreateCounter<long>(
        "mars.twitch.rewards.processed",
        description: "Rewards successfully processed"
    );
    public static readonly Counter<long> TwitchRewardsFailed = Twitch.CreateCounter<long>(
        "mars.twitch.rewards.failed",
        description: "Rewards failed processing"
    );
    public static readonly Histogram<double> TwitchEventProcessingTime =
        Twitch.CreateHistogram<double>(
            "mars.twitch.event.processing_ms",
            unit: "ms",
            description: "Twitch event processing time"
        );

    // Media
    public static readonly Counter<long> SoundRequestTracksPlayed = Media.CreateCounter<long>(
        "mars.media.tracks.played",
        description: "Tracks played via SoundRequest"
    );
    public static readonly Counter<long> TtsMessagesProcessed = Media.CreateCounter<long>(
        "mars.media.tts.processed",
        description: "TTS messages processed"
    );

    // Alerts
    public static readonly Counter<long> AlertsSent = Alerts.CreateCounter<long>(
        "mars.alerts.sent",
        description: "Alerts sent to gRPC subscribers"
    );
    public static readonly Counter<long> AlertsByType = Alerts.CreateCounter<long>(
        "mars.alerts.by_type",
        description: "Alerts by type"
    );

    // RabbitMQ
    //
    // Метки обязаны быть объявлены здесь, а не только передаваться в Add:
    // prometheus-net создаёт метрику по списку имён меток, и измерение с
    // меткой, которой в инструменте нет, роняет его ArgumentException прямо
    // внутри Add. В RabbitMqConsumerBase такое исключение попадает в catch
    // обработки сообщения, то есть УСПЕШНО прочитанное сообщение уходило в
    // повтор, а затем в dead-letter.
    public static readonly Counter<long> RabbitMqPublished = RabbitMq.CreateCounter<long>(
        "mars.rabbitmq.published",
        description: "Messages published",
        unit: null,
        tags:
        [
            new KeyValuePair<string, object?>("exchange", string.Empty),
            new("routing_key", string.Empty),
        ]
    );

    // EventSub raw forwarding
    public static readonly Counter<long> EventSubRawForwarded = Twitch.CreateCounter<long>(
        "mars.twitch.eventsub.raw.forwarded",
        description: "Raw EventSub frames forwarded from WebSocket"
    );
    public static readonly Counter<long> EventSubRawPublished = Twitch.CreateCounter<long>(
        "mars.twitch.eventsub.raw.published",
        description: "Raw EventSub frames published to RabbitMQ"
    );
    public static readonly Counter<long> EventSubRawDropped = Twitch.CreateCounter<long>(
        "mars.twitch.eventsub.raw.dropped",
        description: "Raw EventSub frames dropped due to buffer overflow"
    );
    public static readonly Counter<long> EventSubRawErrors = Twitch.CreateCounter<long>(
        "mars.twitch.eventsub.raw.errors",
        description: "Raw EventSub forwarding errors"
    );
    public static readonly Counter<long> RabbitMqConsumed = RabbitMq.CreateCounter<long>(
        "mars.rabbitmq.consumed",
        description: "Messages consumed",
        unit: null,
        tags: [new KeyValuePair<string, object?>("listener", string.Empty)]
    );
    public static readonly Counter<long> RabbitMqConsumerErrors = RabbitMq.CreateCounter<long>(
        "mars.rabbitmq.consumer_errors",
        description: "Consumer errors",
        unit: null,
        tags: [new KeyValuePair<string, object?>("listener", string.Empty)]
    );
    public static readonly Counter<long> RabbitMqUnhandledMessages = RabbitMq.CreateCounter<long>(
        "mars.rabbitmq.unhandled_messages",
        description: "Messages with no registered handler",
        unit: null,
        tags: [new KeyValuePair<string, object?>("routing_key", string.Empty)]
    );

    // Commands
    public static readonly Counter<long> CommandsExecuted = Commands.CreateCounter<long>(
        "mars.commands.executed",
        description: "Commands executed"
    );
    public static readonly Counter<long> CommandsByPlatform = Commands.CreateCounter<long>(
        "mars.commands.by_platform",
        description: "Commands by platform"
    );
    public static readonly Counter<long> CommandsByName = Commands.CreateCounter<long>(
        "mars.commands.by_name",
        description: "Commands by name"
    );
    public static readonly Counter<long> CommandsByTarget = Commands.CreateCounter<long>(
        "mars.commands.by_target",
        description: "Commands by target service"
    );
    public static readonly Counter<long> CommandsSucceeded = Commands.CreateCounter<long>(
        "mars.commands.succeeded",
        description: "Commands succeeded"
    );
    public static readonly Counter<long> CommandsFailed = Commands.CreateCounter<long>(
        "mars.commands.failed",
        description: "Commands failed"
    );
    public static readonly Histogram<double> CommandLatency = Commands.CreateHistogram<double>(
        "mars.commands.latency_ms",
        unit: "ms",
        description: "Command latency"
    );
    public static readonly Counter<long> CommandsUnknown = Commands.CreateCounter<long>(
        "mars.commands.unknown",
        description: "Unknown commands"
    );

    // Telegram
    //
    // Состояние подключения бота — gauge 1/0, а не счётчик: мосту OTel в
    // prometheus-net UpDownCounter соответствует Set, поэтому абсолютное значение
    // 1/0 и есть текущее состояние. По нему строится алерт «бот отключён».
    public static readonly UpDownCounter<int> TelegramBotConnected =
        Telegram.CreateUpDownCounter<int>(
            "mars.telegram.bot_connected",
            description: "Telegram bot MTProto connection state (1 — connected, 0 — not)"
        );
}
