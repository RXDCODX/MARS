using System.Diagnostics.Metrics;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Host.Services;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Публикация состояния бота: метрика для алертов и запись перехода в журнал.
/// </summary>
/// <remarks>
/// Проверяется именно связка «событие сессии → gauge», потому что алерт
/// <c>mars_telegram_bot_connected == 0</c> бесполезен, если метрика не меняется.
/// </remarks>
public class TelegramBotMetricsPublisherTests
{
    [Fact]
    public async Task Состояние_Публикуется_В_Метрику_И_Журнал()
    {
        var measurements = new List<int>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, current) =>
            {
                if (instrument.Meter.Name == "MARS.Telegram")
                {
                    current.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<int>(
            (instrument, value, _, _) =>
            {
                if (instrument.Name == "mars.telegram.bot_connected")
                {
                    lock (measurements)
                    {
                        measurements.Add(value);
                    }
                }
            }
        );
        listener.Start();

        var session = new StubSession();
        var activity = new RecordingActivityLogger();
        var publisher = new TelegramBotMetricsPublisher(
            session,
            activity,
            NullLogger<TelegramBotMetricsPublisher>.Instance
        );

        await publisher.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            session.Raise(TelegramConnectionState.Connected);
            session.Raise(TelegramConnectionState.Disconnected);
        }
        finally
        {
            await publisher.StopAsync(TestContext.Current.CancellationToken);
        }

        lock (measurements)
        {
            Assert.Contains(1, measurements);
            Assert.Contains(0, measurements);
        }

        Assert.Contains(activity.Entries, entry => entry.Action == "connected");
        Assert.Contains(activity.Entries, entry => entry.Action == "disconnected");
    }

    private sealed class RecordingActivityLogger : IBusinessActivityLogger
    {
        private readonly List<BusinessActivity> _entries = [];

        public IReadOnlyList<BusinessActivity> Entries
        {
            get
            {
                lock (_entries)
                {
                    return _entries.ToArray();
                }
            }
        }

        public void Log(BusinessActivity activity)
        {
            lock (_entries)
            {
                _entries.Add(activity);
            }
        }

        public void Log(BusinessActivity activity, Exception exception) => Log(activity);
    }

    private sealed class StubSession : ITelegramBotSession
    {
        public event Action<TelegramConnectionState>? StateChanged;

        public TelegramConnectionState State { get; private set; } =
            TelegramConnectionState.Disconnected;

        public TelegramBotSessionSnapshot? Snapshot => null;

        public Exception? LastFailure => null;

        public Task<ITelegramBotConnection> GetAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SynchronizeCommandMenuAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ReconnectAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Raise(TelegramConnectionState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
