using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.Lavalink;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Contracts.TTS;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using DiscordConfiguration = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Пересылка TTS в голосовой канал Discord через Lavalink.
///
/// Сервис включается, только когда заданный пользователь сидит в заданном
/// voice-канале: иначе бот говорил бы в пустой канал и наполнял гильдию шумом.
/// Проверяются состояние маршрутизации, передача voice-сессии узлу, порядок
/// загрузки и воспроизведения фраз, mute из хаба и устойчивость к ошибкам
/// Lavalink. Реальный узел и Discord проверяются отдельно.
/// </summary>
public class DiscordTtsVoiceRelayServiceTests
{
    private const ulong TargetUser = 42;
    private const ulong TargetChannel = 99;
    private const ulong GuildId = 7;
    private const string BotUserId = "4242";
    private const string DiscordEndpoint = "http://discord:8080/";
    private const string PhraseUrl = "http://discord:8080/tts/audio/phrase-1";

    private readonly Mock<IDiscordGatewayService> _gateway = new();
    private readonly Mock<IBusinessActivityLogger> _activities = new();
    private readonly FakeTtsHubClient _hub = new();
    private readonly FakeLavalinkNodeClient _lavalink = new();
    private readonly FakeTtsAudioBuffer _buffer = new();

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
                    It.IsAny<Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>>()
                ),
            Times.Once
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Присутствие Target User берётся из голосового состояния gateway, а не из
    /// списка участников канала: устаревший список удерживал бы бота в канале.
    /// </summary>
    [Fact]
    public void PresenceUsesGatewayVoiceState()
    {
        SetupTargetPresence(TargetChannel);
        var service = CreateService();

        Assert.True(service.IsTargetUserInTargetChannel());

        SetupTargetPresence(TargetChannel + 1);
        Assert.False(service.IsTargetUserInTargetChannel());

        SetupTargetPresence(null);
        Assert.False(service.IsTargetUserInTargetChannel());
    }

    /// <summary>
    /// Включение релея передаёт узлу voice-сессию Discord и подключает хаб TTS.
    /// Только после этого маршрутизация считается включённой.
    /// </summary>
    [Fact]
    public async Task TargetPresenceConnectsLavalinkAndSendsVoiceSession()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();

        await StartRelayAsync(service);

        Assert.True(service.IsVoiceRoutingEnabled);
        Assert.Equal([BotUserId], _lavalink.ConnectCalls.ToArray());
        var update = Assert.Single(_lavalink.VoiceUpdates);
        Assert.Equal(GuildId, update.GuildId);
        Assert.Equal(TargetChannel, update.ChannelId);
        Assert.Equal("session-1", update.SessionId);
        Assert.Equal(1, _hub.ConnectCalls);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Уход целевого пользователя выключает релей и освобождает голосовое
    /// соединение: stop, destroy плеера и выход через gateway.
    /// </summary>
    [Fact]
    public async Task TargetLeavingDisablesRelayAndTearsDownVoice()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);
        Assert.True(service.IsVoiceRoutingEnabled);

        SetupTargetPresence(null);
        await service.RefreshRoutingStateAsync(TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
        Assert.Contains(GuildId, _lavalink.StoppedGuilds);
        Assert.Contains(GuildId, _lavalink.DestroyedGuilds);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        Assert.True(_hub.DisconnectCalls >= 1);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Готовый WAV из хаба кладётся в буфер, а узлу передаётся ссылка и
    /// encoded-трек из ответа loadtracks.
    /// </summary>
    [Fact]
    public async Task HubAudioIsLoadedAndPlayedWithEncodedTrack()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);

        var wav = new byte[] { 1, 2, 3, 4 };
        _hub.RaiseAudio("phrase-1", wav, durationMs: 10, text: "фраза");

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 1);

        Assert.Equal(wav, _buffer.Get("phrase-1"));
        Assert.Equal(PhraseUrl, Assert.Single(_lavalink.LoadedUrls));
        Assert.Equal("encoded-track", Assert.Single(_lavalink.PlayedTracks));

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Общий mute плеера TTS останавливает текущую фразу и не пускает новые,
    /// пока состояние снова не станет «не заглушён».
    /// </summary>
    [Fact]
    public async Task HubMuteStopsPlaybackAndUnmuteResumesNewPhrases()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);

        _hub.RaiseStateChanged(true);
        await WaitUntilAsync(() => _lavalink.StoppedGuilds.Contains(GuildId));

        _hub.RaiseAudio("muted-1", [1, 2, 3], durationMs: 10);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(_lavalink.PlayedTracks);

        _hub.RaiseStateChanged(false);
        _hub.RaiseAudio("unmuted-1", [4, 5, 6], durationMs: 10);

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 1);
        Assert.Equal("encoded-track", Assert.Single(_lavalink.PlayedTracks));

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Явный stop от плеера TTS замолкает Discord до следующего unmute.
    /// </summary>
    [Fact]
    public async Task HubStoppedEventStopsPlayback()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);

        _hub.RaiseStopped();

        await WaitUntilAsync(() => _lavalink.StoppedGuilds.Contains(GuildId));
        Assert.True(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Если узел не нашёл трек, фраза пропускается без исключения, а очередь
    /// продолжает работать.
    /// </summary>
    [Fact]
    public async Task MissingTrackIsSkippedWithoutStoppingPlaybackLoop()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.EncodedTrack = null;
        var service = CreateService();
        await StartRelayAsync(service);

        _hub.RaiseAudio("missing-1", [1, 2, 3], durationMs: 10);
        await WaitUntilAsync(() => _lavalink.LoadedUrls.Count == 1);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(_lavalink.PlayedTracks);

        _lavalink.EncodedTrack = "encoded-next";
        _hub.RaiseAudio("next-1", [4, 5, 6], durationMs: 10);

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 1);
        Assert.Equal("encoded-next", Assert.Single(_lavalink.PlayedTracks));

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Ошибка передачи voice-сессии узлу оставляет релей выключенным и убирает
    /// бота из канала.
    /// </summary>
    [Fact]
    public async Task FailedVoiceUpdateKeepsRelayOff()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SendVoiceUpdateResult = false;
        var service = CreateService();

        await service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 1);

        Assert.False(service.IsVoiceRoutingEnabled);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        Assert.Empty(_lavalink.PlayedTracks);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Без настроенных ID релей выключен и не трогает Lavalink.
    /// </summary>
    [Fact]
    public async Task UnconfiguredRelayStaysOff()
    {
        var service = CreateService(targetUser: 0, targetChannel: 0);
        await service.StartAsync(TestContext.Current.CancellationToken);

        _hub.RaiseAudio("phrase-1", [1, 2, 3], durationMs: 10);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
        Assert.Empty(_lavalink.ConnectCalls);
        Assert.Empty(_lavalink.PlayedTracks);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Выключенная маршрутизация проглатывает аудио молча: команда TTS не
    /// должна падать, когда бот не в голосовом канале.
    /// </summary>
    [Fact]
    public async Task AudioIsDroppedWhenRoutingIsOff()
    {
        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);

        _hub.RaiseAudio("phrase-1", [1, 2, 3], durationMs: 10);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Empty(_lavalink.LoadedUrls);
        Assert.Empty(_buffer.Entries);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Выход по запросу выключает релей и снимает соединения. Повторный выход
    /// безопасен.
    /// </summary>
    [Fact]
    public async Task LeaveRequestDisablesRoutingAndTearsDown()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);
        Assert.True(service.IsVoiceRoutingEnabled);

        SetupTargetPresence(null);
        await service.LeaveVoiceChannelAsync("target-left", TestContext.Current.CancellationToken);
        await service.LeaveVoiceChannelAsync("target-left", TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
        Assert.Contains(GuildId, _lavalink.DestroyedGuilds);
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
    /// После реконнекта состояние плеера запрашивается заново: за время обрыва
    /// TTS мог замьютиться.
    /// </summary>
    [Fact]
    public async Task ReconnectRefreshesMutedState()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();
        await StartRelayAsync(service);

        _hub.State = new TtsPlaybackState { IsStopped = true };
        _hub.RaiseReconnected();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        _hub.RaiseAudio("after-reconnect", [1, 2, 3], durationMs: 10);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(_lavalink.PlayedTracks);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Готовность хоста не ждёт входа в канал: первичная реконсиляция идёт в
    /// фоне, иначе StartAsync висел бы десятки секунд на узле, gateway и хабе.
    /// </summary>
    [Fact]
    public async Task StartDoesNotWaitForPendingJoin()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _ = BlockJoin();

        var service = CreateService();

        await service
            .StartAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
        Assert.False(service.IsVoiceRoutingEnabled);
    }

    /// <summary>
    /// Уход пользователя во время входа отменяет сам вход: иначе бот вошёл бы
    /// уже после того, как говорить стало некому, и мог начать озвучку.
    /// </summary>
    [Fact]
    public async Task LeaveDuringPendingJoinCancelsConnect()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var joinStarted = BlockJoin();

        var service = CreateService();
        await service
            .StartAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await joinStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        SetupTargetPresence(null);

        await service.LeaveVoiceChannelAsync("target-left", TestContext.Current.CancellationToken);

        Assert.False(service.IsVoiceRoutingEnabled);
        Assert.Empty(_lavalink.VoiceUpdates);
        Assert.Empty(_lavalink.PlayedTracks);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.Once
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    private void SetupTargetPresence(ulong? channel) =>
        _gateway.Setup(gateway => gateway.GetUserVoiceChannelId(TargetUser)).Returns(channel);

    private void SetupGuild()
    {
        _gateway.Setup(gateway => gateway.GetGuildIdWithChannel(TargetChannel)).Returns(GuildId);
        _gateway
            .Setup(gateway =>
                gateway.JoinVoiceChannelAsync(GuildId, TargetChannel, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new DiscordVoiceSession(
                    GuildId,
                    TargetChannel,
                    "session-1",
                    "token-1",
                    "endpoint-1"
                )
            );
    }

    private TestRelayService CreateService(
        ulong targetUser = TargetUser,
        ulong targetChannel = TargetChannel
    ) =>
        new(
            _gateway.Object,
            _hub,
            _lavalink,
            _buffer,
            Options.Create(
                new DiscordConfiguration
                {
                    TtsRelayTargetUserId = targetUser,
                    TtsRelayTargetVoiceChannelId = targetChannel,
                }
            ),
            Options.Create(new ServiceEndpoints { Discord = DiscordEndpoint }),
            _activities.Object,
            NullLogger<DiscordTtsVoiceRelayService>.Instance
        );

    /// <summary>
    /// Подменяет вход в канал зависанием до отмены: так проверяется отмена
    /// незавершённого подключения без реального ожидания 20 секунд.
    /// Возвращает задачу, которая завершится, когда вход начался.
    /// </summary>
    private Task BlockJoin()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gateway
            .Setup(gateway =>
                gateway.JoinVoiceChannelAsync(GuildId, TargetChannel, It.IsAny<CancellationToken>())
            )
            .Returns(
                async (ulong guildId, ulong channelId, CancellationToken cancellationToken) =>
                {
                    started.TrySetResult();
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    return (DiscordVoiceSession?)null;
                }
            );

        return started.Task;
    }

    private async Task StartRelayAsync(TestRelayService service)
    {
        await service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => service.IsVoiceRoutingEnabled);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private sealed class TestRelayService(
        IDiscordGatewayService gatewayService,
        ITtsHubClient ttsHubClient,
        ILavalinkNodeClient lavalink,
        ITtsAudioBuffer audioBuffer,
        IOptions<DiscordConfiguration> configuration,
        IOptions<ServiceEndpoints> endpoints,
        IBusinessActivityLogger activityLogger,
        ILogger<DiscordTtsVoiceRelayService> logger
    )
        : DiscordTtsVoiceRelayService(
            gatewayService,
            ttsHubClient,
            lavalink,
            audioBuffer,
            configuration,
            endpoints,
            activityLogger,
            logger
        )
    {
        internal override string? ResolveBotUserId() => BotUserId;
    }
}
