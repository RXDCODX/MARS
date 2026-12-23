using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.Lavalink;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Contracts.TTS;
using MARS.Shared.Kernel.Observability;
using MARS.TestKit;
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
    /// Идентификаторы цели читаются из монитора опций в момент проверки: смена
    /// переопределения действует без пересоздания сервиса.
    /// </summary>
    [Fact]
    public void TargetIdsChangeIsObservedWithoutRestart()
    {
        SetupTargetPresence(TargetChannel);
        var monitor = new MutableOptionsMonitor<DiscordConfiguration>(
            new DiscordConfiguration
            {
                TtsRelayTargetUserId = TargetUser,
                TtsRelayTargetVoiceChannelId = TargetChannel,
            }
        );
        var service = CreateService(monitor);

        Assert.True(service.IsTargetUserInTargetChannel());

        monitor.Set(
            new DiscordConfiguration
            {
                TtsRelayTargetUserId = TargetUser + 1,
                TtsRelayTargetVoiceChannelId = TargetChannel,
            }
        );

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
    /// Событие окончания другой фразы не завершает текущее ожидание: трек
    /// сверяется по идентификатору (URL), потому что encoded узел перекодирует
    /// при воспроизведении и он не совпадает с выданным loadtracks.
    /// </summary>
    [Fact]
    public async Task TrackEndFromOtherPhraseDoesNotCompleteCurrentWait()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.AutoRaiseTrackEnd = false;
        var service = CreateService();
        await StartRelayAsync(service);

        _hub.RaiseAudio("phrase-1", [1, 2, 3], durationMs: 10);
        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 1);
        _hub.RaiseAudio("phrase-2", [4, 5, 6], durationMs: 10);

        _lavalink.RaiseTrackEnd(
            GuildId,
            "stale-encoded",
            "finished",
            "http://discord:8080/tts/audio/phrase-0"
        );
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Single(_lavalink.PlayedTracks);

        // Узел перекодировал трек: encoded здесь другой, совпадает только URL.
        _lavalink.RaiseTrackEnd(GuildId, "reencoded-by-node", "finished", PhraseUrl);

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 2, TimeSpan.FromSeconds(2));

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

    /// <summary>
    /// Переподключение узла Lavalink даёт новый sessionId и теряет плееры, но
    /// бот остаётся в канале: последняя voice-сессия Discord ещё действует, и
    /// повторный op 4 в тот же канал не дал бы новых событий. Релей обязан
    /// передать узлу сохранённую сессию, не выходя из канала.
    /// </summary>
    [Fact]
    public async Task NodeReconnectResendsLastVoiceSessionWithoutRejoin()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        var service = CreateService();
        await StartRelayAsync(service);

        var initial = Assert.Single(_lavalink.VoiceUpdates);
        Assert.Equal("session-1", initial.SessionId);

        _lavalink.RaiseNodeReady("node-1");
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Single(_lavalink.VoiceUpdates);

        _gateway
            .Setup(gateway => gateway.GetCachedVoiceSession(GuildId))
            .Returns(
                new DiscordVoiceSession(
                    GuildId,
                    TargetChannel,
                    "session-1",
                    "token-1",
                    "endpoint-1"
                )
            );

        _lavalink.RaiseNodeReady("node-2");

        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 2);

        var restored = _lavalink.VoiceUpdates.Last();
        Assert.Equal(GuildId, restored.GuildId);
        Assert.Equal(TargetChannel, restored.ChannelId);
        Assert.Equal("session-1", restored.SessionId);
        Assert.Equal("token-1", restored.Token);
        Assert.Equal("endpoint-1", restored.Endpoint);
        Assert.True(service.IsVoiceRoutingEnabled);

        // Выхода и повторного входа нет: канал не трогали.
        _gateway.Verify(
            gateway =>
                gateway.SendVoiceLeaveAsync(It.IsAny<ulong>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _gateway.Verify(gateway => gateway.ClearVoiceSessionCache(It.IsAny<ulong>()), Times.Never);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Если последней voice-сессии нет, восстановление выходит из канала и
    /// входит заново: только так Discord пришлёт свежие token/endpoint.
    /// </summary>
    [Fact]
    public async Task NodeReconnectWithoutCachedSessionRejoinsChannel()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        var service = CreateService();
        await StartRelayAsync(service);

        _gateway
            .Setup(gateway =>
                gateway.JoinVoiceChannelAsync(GuildId, TargetChannel, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new DiscordVoiceSession(
                    GuildId,
                    TargetChannel,
                    "session-2",
                    "token-2",
                    "endpoint-2"
                )
            );

        _lavalink.RaiseNodeReady("node-2");

        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 2);

        var restored = _lavalink.VoiceUpdates.Last();
        Assert.Equal("session-2", restored.SessionId);
        Assert.True(service.IsVoiceRoutingEnabled);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        _gateway.Verify(gateway => gateway.ClearVoiceSessionCache(GuildId), Times.Once);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Узел отверг сохранённую сессию: релей выходит из канала, сбрасывает
    /// кэш и входит заново, а не остаётся без плеера.
    /// </summary>
    [Fact]
    public async Task RejectedCachedSessionFallsBackToRejoin()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        _gateway
            .Setup(gateway => gateway.GetCachedVoiceSession(GuildId))
            .Returns(
                new DiscordVoiceSession(
                    GuildId,
                    TargetChannel,
                    "session-1",
                    "token-1",
                    "endpoint-1"
                )
            );
        var service = CreateService();
        await StartRelayAsync(service);

        _gateway
            .Setup(gateway =>
                gateway.JoinVoiceChannelAsync(GuildId, TargetChannel, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new DiscordVoiceSession(
                    GuildId,
                    TargetChannel,
                    "session-2",
                    "token-2",
                    "endpoint-2"
                )
            );

        // Первая передача — сохранённая сессия, узел её отвергает. Вторая —
        // после повторного входа, проходит.
        _lavalink.VoiceUpdateResults.Enqueue(false);
        _lavalink.VoiceUpdateResults.Enqueue(true);

        _lavalink.RaiseNodeReady("node-2");

        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 3);

        Assert.Equal("session-1", _lavalink.VoiceUpdates.ElementAt(1).SessionId);
        var restored = _lavalink.VoiceUpdates.Last();
        Assert.Equal("session-2", restored.SessionId);
        Assert.True(service.IsVoiceRoutingEnabled);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        _gateway.Verify(gateway => gateway.ClearVoiceSessionCache(GuildId), Times.Once);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// sessionId фиксируется после voice update, а не до входа в канал: если
    /// узел переподключился за время входа, привязка должна указывать на
    /// сессию, в которой реально создан плеер.
    /// </summary>
    [Fact]
    public async Task InitialJoinBindsNodeSessionObservedAfterVoiceUpdate()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        _lavalink.VoiceUpdateCallback = () => _lavalink.SessionId = "node-2";
        var service = CreateService();

        await StartRelayAsync(service);
        Assert.Equal("node-2", _lavalink.SessionId);

        // Если бы привязка осталась на node-1, этот ready запустил бы
        // восстановление и второй voice update.
        _lavalink.RaiseNodeReady("node-2");
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Single(_lavalink.VoiceUpdates);
        Assert.True(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Три подряд неудачных установки голосовой сессии исчерпывают лимит:
    /// релей уходит на паузу и не дёргает канал до её окончания, а не
    /// зацикливает вход-выход.
    /// </summary>
    [Fact]
    public async Task ConsecutiveVoiceSessionFailuresPauseFurtherAttempts()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        _lavalink.SendVoiceUpdateResult = false;
        var logger = new RecordingLogger<DiscordTtsVoiceRelayService>();
        var service = CreateService(logger: logger);
        service.VoiceSessionBackoff = TimeSpan.Zero;
        service.VoiceSessionCooldown = TimeSpan.FromMinutes(5);

        await service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 1);

        // Первая попытка уже провалилась при старте: добираем лимит.
        await service.RefreshRoutingStateAsync(TestContext.Current.CancellationToken);
        await service.RefreshRoutingStateAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => _lavalink.VoiceUpdates.Count == 3);

        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("подряд", StringComparison.Ordinal)
                && entry.Message.Contains(
                    DiscordTtsVoiceRelayServiceConstants.MaxConsecutiveVoiceSessionFailures.ToString(
                        System.Globalization.CultureInfo.InvariantCulture
                    ),
                    StringComparison.Ordinal
                )
        );

        // Узел снова исправен, но пауза ещё не истекла: ни восстановления, ни
        // полного включения быть не должно.
        var joinsBefore = CountJoinCalls();
        var updatesBefore = _lavalink.VoiceUpdates.Count;
        _lavalink.SendVoiceUpdateResult = true;

        await service.RefreshRoutingStateAsync(TestContext.Current.CancellationToken);
        _lavalink.RaiseNodeReady("node-2");
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(joinsBefore, CountJoinCalls());
        Assert.Equal(updatesBefore, _lavalink.VoiceUpdates.Count);
        Assert.False(service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    private int CountJoinCalls() =>
        _gateway.Invocations.Count(invocation =>
            invocation.Method.Name == nameof(IDiscordGatewayService.JoinVoiceChannelAsync)
        );

    /// <summary>
    /// Неудачное восстановление не оставляет релей включённым: иначе он играл
    /// бы в плеер без voice-состояния. Очередь отбрасывается, бот выходит из
    /// канала, а монитор повторит полное включение.
    /// </summary>
    [Fact]
    public async Task FailedRecoveryTurnsRelayOff()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        var service = CreateService();
        await StartRelayAsync(service);
        Assert.True(service.IsVoiceRoutingEnabled);

        _lavalink.SendVoiceUpdateResult = false;
        _lavalink.RaiseNodeReady("node-2");

        await WaitUntilAsync(() => !service.IsVoiceRoutingEnabled);

        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.AtLeastOnce
        );
        Assert.Empty(_lavalink.PlayedTracks);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Фраза, пришедшая во время восстановления, не теряется: очередь ждёт
    /// окончания пересоздания плеера и играет после него.
    /// </summary>
    [Fact]
    public async Task PhraseQueuedDuringRecoveryPlaysAfterIt()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        var service = CreateService();
        await StartRelayAsync(service);

        var joinStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var joinGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gateway
            .Setup(gateway =>
                gateway.JoinVoiceChannelAsync(GuildId, TargetChannel, It.IsAny<CancellationToken>())
            )
            .Returns(
                async (ulong _, ulong _, CancellationToken cancellationToken) =>
                {
                    joinStarted.TrySetResult();
                    await joinGate.Task.WaitAsync(cancellationToken);
                    return new DiscordVoiceSession(
                        GuildId,
                        TargetChannel,
                        "session-2",
                        "token-2",
                        "endpoint-2"
                    );
                }
            );

        _lavalink.RaiseNodeReady("node-2");
        await joinStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );

        _hub.RaiseAudio("during-recovery", [1, 2, 3], durationMs: 10);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(_lavalink.PlayedTracks);

        joinGate.TrySetResult();

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 1);
        Assert.Equal(
            $"{DiscordEndpoint}tts/audio/during-recovery",
            Assert.Single(_lavalink.LoadedUrls)
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Узел не прислал <c>TrackEndEvent</c>: релей откатывается на расчётную
    /// паузу, очередь не встаёт, а предупреждение пишется один раз — остальные
    /// случаи уходят в debug, чтобы не спамить на каждую фразу.
    /// </summary>
    [Fact]
    public async Task MissingTrackEndFallsBackToDurationWithSingleWarning()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.AutoRaiseTrackEnd = false;
        var logger = new RecordingLogger<DiscordTtsVoiceRelayService>();
        var service = CreateService(logger: logger);
        await StartRelayAsync(service);

        _hub.RaiseAudio("no-end-1", [1, 2, 3], durationMs: 10);
        _hub.RaiseAudio("no-end-2", [4, 5, 6], durationMs: 10);

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 2, TimeSpan.FromSeconds(10));

        await WaitUntilAsync(
            () =>
                logger.Entries.Count(entry =>
                    entry.Message.Contains("TrackEndEvent", StringComparison.Ordinal)
                ) == 2,
            TimeSpan.FromSeconds(10)
        );

        Assert.Single(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("TrackEndEvent", StringComparison.Ordinal)
        );
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Debug
                && entry.Message.Contains("TrackEndEvent", StringComparison.Ordinal)
        );

        _lavalink.AutoRaiseTrackEnd = true;
        _hub.RaiseAudio("with-end", [7, 8, 9], durationMs: 10);

        await WaitUntilAsync(() => _lavalink.PlayedTracks.Count == 3);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Очередь ограничена лимитом буфера WAV: при переполнении отбрасывается
    /// старейшая фраза, иначе Lavalink получил бы 404 на вытесненный файл.
    /// </summary>
    [Fact]
    public async Task OverflowingQueueDropsOldestPhraseWithWarning()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var logger = new RecordingLogger<DiscordTtsVoiceRelayService>();
        var service = CreateService(logger: logger);
        await StartRelayAsync(service);

        var loadGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _lavalink.LoadTrackGate = loadGate;

        _hub.RaiseAudio("blocking", [1], durationMs: 10);
        await WaitUntilAsync(() => _lavalink.LoadedUrls.Count == 1);

        for (var index = 0; index <= DiscordTtsVoiceRelayServiceConstants.MaxQueuedPhrases; index++)
        {
            _hub.RaiseAudio($"overflow-{index}", [1], durationMs: 10);
        }

        loadGate.TrySetResult();

        await WaitUntilAsync(() =>
            _lavalink.LoadedUrls.Count == DiscordTtsVoiceRelayServiceConstants.MaxQueuedPhrases + 1
        );

        Assert.DoesNotContain(
            _lavalink.LoadedUrls,
            url => url.EndsWith("/overflow-0", StringComparison.Ordinal)
        );
        Assert.Contains(
            _lavalink.LoadedUrls,
            url => url.EndsWith("/overflow-1", StringComparison.Ordinal)
        );
        Assert.Contains(
            _lavalink.LoadedUrls,
            url =>
                url.EndsWith(
                    $"/overflow-{DiscordTtsVoiceRelayServiceConstants.MaxQueuedPhrases}",
                    StringComparison.Ordinal
                )
        );
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("overflow-0", StringComparison.Ordinal)
        );

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Диагностика релея объясняет, почему он выключен: проба инфраструктуры и
    /// присутствие цели в канале.
    /// </summary>
    [Fact]
    public async Task GetStatusDescribesRoutingState()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        var service = CreateService();

        var before = service.GetStatus();
        Assert.False(before.IsVoiceRoutingEnabled);
        Assert.True(before.TargetUserInChannel);
        Assert.False(before.BotInChannel);
        Assert.Null(before.LastError);

        await StartRelayAsync(service);

        var after = service.GetStatus();
        Assert.True(after.IsVoiceRoutingEnabled);
        Assert.True(after.BotInChannel);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Базовый резолвер id бота читает пользователя из gateway; без клиента он
    /// честно возвращает null, а не падает.
    /// </summary>
    [Fact]
    public void ResolveBotUserIdReturnsNullWithoutGatewayClient()
    {
        var service = CreateBaseService();

        Assert.Null(service.ResolveBotUserId());
    }

    /// <summary>
    /// Gateway-событие переключает маршрутизацию: вход цели в канал поднимает
    /// релей, выход — выключает и убирает бота из канала.
    /// </summary>
    [Fact]
    public async Task VoiceStateEventsEnableAndDisableRouting()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>? handler = null;
        _gateway
            .Setup(gateway =>
                gateway.RegisterVoiceStateUpdatedHandler(
                    It.IsAny<Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>>()
                )
            )
            .Callback<Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>>(registered =>
                handler = registered
            );

        var service = CreateService();
        await service.StartAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(handler);

        await handler!(null!, CreateVoiceStateArgs(TargetUser, TargetChannel));
        await WaitUntilAsync(() => service.IsVoiceRoutingEnabled);

        SetupTargetPresence(null);
        await handler!(null!, CreateVoiceStateArgs(TargetUser, null));
        await WaitUntilAsync(() => !service.IsVoiceRoutingEnabled);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Исключение внутри восстановления плеера обязано выключить релей и убрать
    /// бота из канала: иначе он «играл» бы в плеер без voice-состояния.
    /// </summary>
    [Fact]
    public async Task RecoveryExceptionTurnsRelayOff()
    {
        SetupTargetPresence(TargetChannel);
        SetupGuild();
        _lavalink.SessionId = "node-1";
        var service = CreateService();
        await StartRelayAsync(service);
        Assert.True(service.IsVoiceRoutingEnabled);

        _gateway
            .Setup(gateway => gateway.GetCachedVoiceSession(GuildId))
            .Throws(new InvalidOperationException("кэш сессий недоступен"));
        _lavalink.RaiseNodeReady("node-2");

        await WaitUntilAsync(() => !service.IsVoiceRoutingEnabled);
        _gateway.Verify(
            gateway => gateway.SendVoiceLeaveAsync(GuildId, It.IsAny<CancellationToken>()),
            Times.AtLeastOnce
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
        ulong targetChannel = TargetChannel,
        ILogger<DiscordTtsVoiceRelayService>? logger = null
    ) =>
        CreateService(
            new MutableOptionsMonitor<DiscordConfiguration>(
                new DiscordConfiguration
                {
                    TtsRelayTargetUserId = targetUser,
                    TtsRelayTargetVoiceChannelId = targetChannel,
                }
            ),
            logger
        );

    private TestRelayService CreateService(
        IOptionsMonitor<DiscordConfiguration> configuration,
        ILogger<DiscordTtsVoiceRelayService>? logger = null
    ) =>
        new(
            _gateway.Object,
            _hub,
            _lavalink,
            _buffer,
            configuration,
            Options.Create(new ServiceEndpoints { Discord = DiscordEndpoint }),
            _activities.Object,
            logger ?? NullLogger<DiscordTtsVoiceRelayService>.Instance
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

    private DiscordTtsVoiceRelayService CreateBaseService() =>
        new(
            _gateway.Object,
            _hub,
            _lavalink,
            _buffer,
            new MutableOptionsMonitor<DiscordConfiguration>(
                new DiscordConfiguration
                {
                    TtsRelayTargetUserId = TargetUser,
                    TtsRelayTargetVoiceChannelId = TargetChannel,
                }
            ),
            Options.Create(new ServiceEndpoints { Discord = DiscordEndpoint }),
            _activities.Object,
            NullLogger<DiscordTtsVoiceRelayService>.Instance
        );

    /// <summary>
    /// DSharpPlus создаёт аргументы события внутри клиента, публичного
    /// конструктора нет: для проверки обработчика состояние собирается
    /// отражением.
    /// </summary>
    private static VoiceStateUpdatedEventArgs CreateVoiceStateArgs(ulong userId, ulong? channelId)
    {
        var state = (DiscordVoiceState)
            Activator.CreateInstance(typeof(DiscordVoiceState), nonPublic: true)!;
        typeof(DiscordVoiceState)
            .GetProperty(nameof(DiscordVoiceState.UserId))!
            .SetValue(state, userId);
        typeof(DiscordVoiceState)
            .GetProperty(nameof(DiscordVoiceState.ChannelId))!
            .SetValue(state, channelId);

        var args = (VoiceStateUpdatedEventArgs)
            Activator.CreateInstance(typeof(VoiceStateUpdatedEventArgs), nonPublic: true)!;
        typeof(VoiceStateUpdatedEventArgs)
            .GetProperty(nameof(VoiceStateUpdatedEventArgs.After))!
            .SetValue(args, state);

        return args;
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
        IOptionsMonitor<DiscordConfiguration> configuration,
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
