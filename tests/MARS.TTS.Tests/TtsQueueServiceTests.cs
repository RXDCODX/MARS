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
/// результат отдавать некому.
/// </summary>
public class TtsQueueServiceTests
{
    private static readonly TtsSynthesisResult Rendered = new(
        [1, 2, 3, 4],
        24_000,
        TimeSpan.FromMilliseconds(120)
    );

    [Fact]
    public async Task MessagesAreDroppedBeforeSynthesisWhenNoPlayersConnected()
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
        var discordRelay = new Mock<ITtsDiscordRelay>();
        discordRelay
            .Setup(r =>
                r.RelayAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        return new TtsQueueService(
            synthesizer.Object,
            new VoiceAssignmentService(Options.Create(new TtsAssetsOptions())),
            broadcaster.Object,
            presence,
            discordRelay.Object,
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
