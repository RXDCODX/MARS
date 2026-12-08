using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Models;
using MARS.TTS.Application.Ports;
using MARS.TTS.Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.TTS.Tests;

/// <summary>
/// Очередь TTS не должна синтезировать звук, который никто не слушает:
/// ONNX-инференс — самая дорогая операция конвейера, и при пустом хабе
/// результат отдавать некому. При этом фраза, пришедшая за секунды до
/// подключения слушателя, должна подождать его в пределах grace-окна, а не
/// пропасть.
/// </summary>
public class TtsQueueServiceTests
{
    private static readonly TtsSynthesisResult Rendered = new(
        [1, 2, 3, 4],
        24_000,
        TimeSpan.FromMilliseconds(120)
    );

    [Fact]
    public async Task MessagesAreNotSynthesizedBeforeSynthesisWhenNoPlayersConnected()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.StartAsync(ct);
        try
        {
            await queue.EnqueueAsync(CreateMessage("m1"), ct);
            await Task.Delay(TimeSpan.FromMilliseconds(300), ct);
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        synthesizer.Verify(
            s =>
                s.SynthesizeAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<float>(),
                    It.IsAny<float>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task MessageIsSynthesizedWhenPlayerIsConnected()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence { ConnectedClients = 1 };
        var synthesizer = new Mock<ITtsSynthesizer>();
        synthesizer
            .Setup(s =>
                s.SynthesizeAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<float>(),
                    It.IsAny<float>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Rendered);
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.StartAsync(ct);
        try
        {
            await queue.EnqueueAsync(CreateMessage("m2"), ct);
            await WaitUntilAsync(() => synthesizer.Invocations.Count > 0, ct);
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        broadcaster.Verify(
            b =>
                b.BroadcastAudioReadyAsync(
                    It.IsAny<string>(),
                    "m2",
                    Rendered.Wav,
                    Rendered.SampleRate,
                    It.IsAny<int>(),
                    It.IsAny<object>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.AtLeastOnce
        );
    }

    /// <summary>
    /// Плеер мог отключиться, пока сообщение стояло в очереди: дорогой синтез
    /// всё равно нужно пропустить, даже если на входе клиенты были.
    /// </summary>
    [Fact]
    public async Task QueuedMessageIsNotSynthesizedWhenPlayerDisconnectsBeforeProcessing()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence { ConnectedClients = 1 };
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.EnqueueAsync(CreateMessage("m3"), ct);
        presence.ConnectedClients = 0;

        await queue.StartAsync(ct);
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300), ct);
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        synthesizer.Verify(
            s =>
                s.SynthesizeAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<float>(),
                    It.IsAny<float>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    /// <summary>
    /// Фраза, пришедшая за секунды до подключения Discord, должна дождаться
    /// слушателя и сыграть, а не пропасть в логе "no players connected".
    /// </summary>
    [Fact]
    public async Task BufferedMessageIsSynthesizedWhenListenerAppearsWithinGrace()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        synthesizer
            .Setup(s =>
                s.SynthesizeAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<float>(),
                    It.IsAny<float>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Rendered);
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.StartAsync(ct);
        try
        {
            await queue.EnqueueAsync(CreateMessage("m4"), ct);
            await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
            presence.ConnectedClients = 1;
            await WaitUntilAsync(() => synthesizer.Invocations.Count > 0, ct);
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        broadcaster.Verify(
            b =>
                b.BroadcastAudioReadyAsync(
                    It.IsAny<string>(),
                    "m4",
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<object>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.AtLeastOnce
        );
    }

    /// <summary>
    /// Слушатель так и не появился: по истечении окна фраза выбрасывается,
    /// чтобы буфер не рос бесконечно.
    /// </summary>
    [Fact]
    public async Task ExpiredMessageIsDroppedWithoutListeners()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);
        queue.ListenerGrace = TimeSpan.FromMilliseconds(100);

        await queue.StartAsync(ct);
        try
        {
            await queue.EnqueueAsync(CreateMessage("m5"), ct);
            await WaitUntilAsync(() => queue.BufferedCount == 0, ct);
            await Task.Delay(TimeSpan.FromMilliseconds(150), ct);
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        synthesizer.Verify(
            s =>
                s.SynthesizeAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<float>(),
                    It.IsAny<float>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    /// <summary>
    /// Буфер ограничен: при переполнении выбрасывается самое старое сообщение,
    /// чтобы свежий чат не вытеснялся.
    /// </summary>
    [Fact]
    public async Task BufferDropsOldestMessageWhenLimitIsReached()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);
        queue.ListenerGrace = TimeSpan.FromHours(1);

        await queue.StartAsync(ct);
        try
        {
            for (var index = 0; index < 55; index++)
            {
                await queue.EnqueueAsync(CreateMessage($"m-{index}"), ct);
            }
        }
        finally
        {
            await queue.StopAsync(ct);
        }

        Assert.Equal(50, queue.BufferedCount);
    }

    [Fact]
    public async Task MuteClearsBufferedMessages()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.EnqueueAsync(CreateMessage("m6"), ct);
        Assert.Equal(1, queue.BufferedCount);

        await queue.SetMutedAsync(true, 1.0, ct);

        Assert.Equal(0, queue.BufferedCount);
        Assert.True(queue.IsStopped);
    }

    [Fact]
    public async Task StateIsExposedForLateListeners()
    {
        var ct = TestContext.Current.CancellationToken;
        var presence = new FakeTtsHubPresence();
        var synthesizer = new Mock<ITtsSynthesizer>();
        var broadcaster = CreateBroadcaster();
        var queue = CreateQueue(presence, synthesizer, broadcaster);

        await queue.SetVolumeAsync(0.5, ct);
        Assert.False(queue.IsStopped);
        Assert.Equal(0.5, queue.Volume);

        await queue.SetMutedAsync(true, 0.5, ct);
        Assert.True(queue.IsStopped);
        Assert.Equal(0.5, queue.Volume);
    }

    private static TtsQueueService CreateQueue(
        ITtsHubPresence presence,
        Mock<ITtsSynthesizer> synthesizer,
        Mock<ITtsBroadcaster> broadcaster
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Tts:FilterSevenTvEmotes"] = "false" }
            )
            .Build();
        var emotes = new Mock<ISevenTvEmoteService>();
        emotes.Setup(e => e.IsEmote(It.IsAny<string>())).Returns(false);

        return new TtsQueueService(
            synthesizer.Object,
            new VoiceAssignmentService(Options.Create(new TtsAssetsOptions())),
            broadcaster.Object,
            presence,
            Options.Create(new TtsAssetsOptions()),
            NullLogger<TtsQueueService>.Instance,
            emotes.Object,
            configuration
        );
    }

    private static Mock<ITtsBroadcaster> CreateBroadcaster()
    {
        var broadcaster = new Mock<ITtsBroadcaster>();
        broadcaster
            .Setup(b =>
                b.BroadcastAudioReadyAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<object>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);
        broadcaster
            .Setup(b =>
                b.BroadcastStateChangedAsync(
                    It.IsAny<bool>(),
                    It.IsAny<double>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);
        broadcaster
            .Setup(b => b.BroadcastStoppedAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return broadcaster;
    }

    private static ChatEventMessageEvent CreateMessage(string id) =>
        new()
        {
            Id = id,
            UserId = "42",
            UserName = "viewer",
            DisplayName = "Viewer",
            Message = "привет",
        };

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Условие не выполнилось за 5 секунд ожидания.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
        }
    }

    private sealed class FakeTtsHubPresence : ITtsHubPresence
    {
        public int ConnectedClients { get; set; }
    }
}
