using System.Collections.Concurrent;
using System.IO.Pipelines;
using DSharpPlus;
using DSharpPlus.Voice;
using DSharpPlus.Voice.MemoryServices.Channels;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Shared.Contracts.TTS;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using DiscordConfiguration = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Пересылка TTS в голосовой канал Discord.
///
/// Сервис включается, только когда заданный пользователь сидит в заданном
/// voice-канале: иначе бот говорил бы в пустой канал и наполнял гилдию шумом.
/// Проверяются состояние маршрутизации, отбрасывание аудио при выключенном
/// релее, формат PCM и порядок воспроизведения. Реальное подключение к Discord
/// проверяют живые тесты, а не этот набор.
/// </summary>
public class DiscordTtsVoiceRelayServiceTests
{
    private const ulong TargetUser = 42;
    private const ulong TargetChannel = 99;

    private readonly Mock<IDiscordGatewayService> _gateway = new();
    private readonly Mock<IBusinessActivityLogger> _activities = new();
    private readonly FakeTtsHubClient _hub = new();

    /// <summary>
    /// Обработчик смены состояния голоса регистрируется при старте: иначе
    /// переподключение пользователя осталось бы незамеченным.
    /// </summary>
    [Fact]
    public async Task StartSubscribesToVoiceState()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        _gateway.Verify(
            instance =>
                instance.RegisterVoiceStateUpdatedHandler(
                    It.IsAny<
                        Func<DiscordClient, DSharpPlus.EventArgs.VoiceStateUpdatedEventArgs, Task>
                    >()
                ),
            Times.Once
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Без подключённого клиента маршрутизация выключена: лучше молчать, чем
    /// слать речь в никуда.
    /// </summary>
    [Fact]
    public async Task RoutingIsOffWithoutClient()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Присутствие Target User берётся из голосового состояния gateway, а не из
    /// списка участников канала: устаревший список удерживал бы бота в канале.
    /// </summary>
    [Fact]
    public void PresenceUsesGatewayVoiceState()
    {
        _gateway.Setup(gateway => gateway.GetUserVoiceChannelId(TargetUser)).Returns(TargetChannel);
        var service = CreateService();

        Assert.True(service.IsTargetUserInTargetChannel());

        _gateway
            .Setup(gateway => gateway.GetUserVoiceChannelId(TargetUser))
            .Returns(TargetChannel + 1);
        Assert.False(service.IsTargetUserInTargetChannel());

        _gateway.Setup(gateway => gateway.GetUserVoiceChannelId(TargetUser)).Returns((ulong?)null);
        Assert.False(service.IsTargetUserInTargetChannel());
    }

    /// <summary>
    /// Выход по Target User выключает релей и снимает hub-соединение, не
    /// дожидаясь реконсиляции. Повторный выход безопасен.
    /// </summary>
    [Fact]
    public async Task LeaveRequestDisablesRoutingAndDisconnectsHub()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        await service.LeaveVoiceChannelAsync("target-left", TestContext.Current.CancellationToken);
        await service.LeaveVoiceChannelAsync("target-left", TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
        Assert.True(_hub.DisconnectCalls >= 1);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Остановка до старта не должна падать: хост может не успеть поднять сервис.
    /// </summary>
    [Fact]
    public async Task StopBeforeStartIsSafe()
    {
        var service = CreateService();

        await service.StopAsync(TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
    }

    /// <summary>
    /// Без настроенных ID релей выключен и не пытается подключиться.
    /// </summary>
    [Fact]
    public async Task UnconfiguredRelayStaysOff()
    {
        var service = CreateService(targetUser: 0, targetChannel: 0);
        await service.StartAsync(TestContext.Current.CancellationToken);

        await service.HandleRelayedAudioAsync(
            TestAudio.SinePcm(48000, 2, 50),
            48000,
            2,
            "текст",
            TestContext.Current.CancellationToken
        );

        _gateway.Verify(
            instance => instance.EnsureConnectedAsync(It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.False(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Выключенная маршрутизация проглатывает запрос молча: команда TTS не должна
    /// падать, когда бот не в голосовом канале.
    /// </summary>
    [Fact]
    public async Task SpeechIsSkippedWhenRoutingIsOff()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        await service.HandleRelayedAudioAsync(
            TestAudio.SinePcm(48000, 2, 50),
            48000,
            2,
            "текст",
            TestContext.Current.CancellationToken
        );

        _gateway.Verify(
            instance => instance.EnsureConnectedAsync(It.IsAny<CancellationToken>()),
            Times.Never
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Формат проверяется до постановки в очередь: VoiceNext принимает только
    /// 48 kHz stereo s16le, и молча испорченный звук хуже явной ошибки.
    /// </summary>
    [Fact]
    public async Task WrongPcmFormatIsRejected()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.HandleRelayedAudioAsync(
                TestAudio.SinePcm(22050, 1, 50),
                22050,
                1,
                "текст",
                TestContext.Current.CancellationToken
            )
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Пустой буфер — не ошибка: фраза могла отфильтроваться в пустоту.
    /// </summary>
    [Fact]
    public async Task EmptyAudioIsIgnored()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        await service.HandleRelayedAudioAsync(
            [],
            48000,
            2,
            "текст",
            TestContext.Current.CancellationToken
        );

        Assert.False(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Фрагменты играются строго по очереди: иначе две фразы наложатся друг на
    /// друга и речь станет неразборчивой.
    /// </summary>
    [Fact]
    public async Task ChunksArePlayedInOrder()
    {
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        await service.HandleRelayedAudioAsync(
            TestAudio.SinePcm(48000, 2, 20),
            48000,
            2,
            "первая",
            TestContext.Current.CancellationToken
        );
        await service.HandleRelayedAudioAsync(
            TestAudio.SinePcm(48000, 2, 20),
            48000,
            2,
            "вторая",
            TestContext.Current.CancellationToken
        );

        await WaitUntilAsync(() => service.Played.Count == 2, TimeSpan.FromSeconds(5));
        Assert.Equal(["первая", "вторая"], service.Played.ToArray());

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// После выключения маршрутизации новые фрагменты не играются.
    /// </summary>
    [Fact]
    public async Task ChunksAreDroppedAfterRoutingIsDisabled()
    {
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(false);

        await service.HandleRelayedAudioAsync(
            TestAudio.SinePcm(48000, 2, 20),
            48000,
            2,
            "текст",
            TestContext.Current.CancellationToken
        );

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(service.Played);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Аудио из хаба TTS проходит тот же путь, что и прежний gRPC: при
    /// включённой маршрутизации фраза встаёт в очередь и играется.
    /// </summary>
    [Fact]
    public async Task HubAudioIsPlayedWhenRoutingIsOn()
    {
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        _hub.RaiseAudio(TestAudio.SinePcm(48000, 2, 20), "из хаба");

        await WaitUntilAsync(() => service.Played.Count == 1, TimeSpan.FromSeconds(5));
        Assert.Equal("из хаба", service.Played.Single());

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Общий mute плеера TTS действует и на Discord: новые фразы не играются,
    /// пока состояние снова не станет «не заглушён».
    /// </summary>
    [Fact]
    public async Task HubMuteBlocksNewAudioUntilUnmute()
    {
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        _hub.RaiseStateChanged(true);
        _hub.RaiseAudio(TestAudio.SinePcm(48000, 2, 20), "заглушено");

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(service.Played);

        _hub.RaiseStateChanged(false);
        _hub.RaiseAudio(TestAudio.SinePcm(48000, 2, 20), "снова слышно");

        await WaitUntilAsync(() => service.Played.Count == 1, TimeSpan.FromSeconds(5));
        Assert.Equal("снова слышно", service.Played.Single());

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Явный stop от плеера TTS замолкает Discord до следующего unmute: фразы,
    /// пришедшие после стопа, не должны проигрываться.
    /// </summary>
    [Fact]
    public async Task HubStopBlocksAudioUntilExplicitUnmute()
    {
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        _hub.RaiseStopped();
        _hub.RaiseAudio(TestAudio.SinePcm(48000, 2, 20), "после стопа");

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(service.Played);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// После реконнекта состояние плеера запрашивается заново: за время обрыва
    /// TTS мог замьютиться.
    /// </summary>
    [Fact]
    public async Task ReconnectRefreshesMutedState()
    {
        _hub.State = new TtsPlaybackState { IsStopped = true };
        var service = CreateRecordingService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        service.SetRouting(true);

        _hub.RaiseReconnected();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        _hub.RaiseAudio(TestAudio.SinePcm(48000, 2, 20), "после реконнекта");

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(service.Played);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Завершение фразы не должно терминировать аудиоканал соединения: после
    /// <c>SignalCompletion</c> DSharpPlus навсегда отказывается принимать аудио
    /// (<c>TryWrite</c> возвращает false) и крутит отправку вхолостую, поэтому бот
    /// молчит, а процесс выжигает ядра и память. Проверяется ровно тот вызов,
    /// которым релей закрывает фразу.
    /// </summary>
    [Fact]
    public void PhraseCompletionKeepsAudioChannelOpen()
    {
        var channel = new AudioChannel();

        DiscordTtsVoiceRelayService.FinishPhrase(new StubAudioWriter(channel.Writer));

        Assert.False(channel.IsTerminationRequested);
    }

    /// <summary>
    /// Writer без кодера: тесту важен только канал, в который он пишет.
    /// </summary>
    private sealed class StubAudioWriter(AudioChannelWriter writer) : AudioWriter(writer)
    {
        public override void Advance(int bytes) { }

        public override Memory<byte> GetMemory(int sizeHint = 0) => new byte[sizeHint];

        public override Span<byte> GetSpan(int sizeHint = 0) => new byte[sizeHint];

        public override void CancelPendingFlush() { }

        public override ValueTask<FlushResult> FlushAsync(
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(new FlushResult());
    }

    private RecordingRelayService CreateRecordingService() =>
        new(
            _gateway.Object,
            _hub,
            Options.Create(
                new DiscordConfiguration
                {
                    TtsRelayTargetUserId = TargetUser,
                    TtsRelayTargetVoiceChannelId = TargetChannel,
                }
            ),
            _activities.Object,
            NullLogger<DiscordTtsVoiceRelayService>.Instance
        );

    private DiscordTtsVoiceRelayService CreateService(
        ulong targetUser = TargetUser,
        ulong targetChannel = TargetChannel
    ) =>
        new(
            _gateway.Object,
            _hub,
            Options.Create(
                new DiscordConfiguration
                {
                    TtsRelayTargetUserId = targetUser,
                    TtsRelayTargetVoiceChannelId = targetChannel,
                }
            ),
            _activities.Object,
            NullLogger<DiscordTtsVoiceRelayService>.Instance
        );

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private sealed class RecordingRelayService(
        IDiscordGatewayService gatewayService,
        ITtsHubClient ttsHubClient,
        IOptions<DiscordConfiguration> configuration,
        IBusinessActivityLogger activityLogger,
        ILogger<DiscordTtsVoiceRelayService> logger
    )
        : DiscordTtsVoiceRelayService(
            gatewayService,
            ttsHubClient,
            configuration,
            activityLogger,
            logger
        )
    {
        public ConcurrentQueue<string> Played { get; } = new();

        internal override Task PlayRelayedAudioCoreAsync(
            byte[] pcmAudio,
            int sampleRate,
            int channels,
            string text,
            CancellationToken cancellationToken = default
        )
        {
            Played.Enqueue(text);
            return Task.CompletedTask;
        }
    }
}
