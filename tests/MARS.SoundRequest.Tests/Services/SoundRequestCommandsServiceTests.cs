using System.Net;
using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.SoundCloud;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using MARS.SoundRequest.Infrastructure.Services.YandexMusic;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Команды SoundRequest: разбор ссылки, постановка в очередь, позиция в очереди
/// и ожидаемое время.
///
/// Основной путь проверяется через публичные команды (<c>AddTrackAsync</c> и
/// <c>AddPlaylistAsync</c>): правильный ответ — это тот, который увидит зритель.
/// Отдельные граничные случаи приватных помощников (форматирование ожидания,
/// разбор идентификаторов и нормализация ссылок) проверяются напрямую, чтобы
/// зафиксировать формат и распознавание ссылок.
/// </summary>
public class SoundRequestCommandsServiceTests : IDisposable
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly MainPlayer _player;
    private readonly SoundRequestCommandsService _commands;
    private readonly EventBroadcaster<SoundRequestEvent> _broadcaster = new();
    private readonly Mock<SoundRequestNotifier> _notifier;
    private readonly Mock<IBusinessActivityLogger> _businessActivity = new();
    private readonly Mock<IYouTubeApi> _youTubeApi = new();
    private readonly Mock<IYouTubeMediaCache> _youTubeCache = new();
    private readonly Mock<IYtDlpMediaApi> _mediaApi = new();

    public SoundRequestCommandsServiceTests()
    {
        _factory = new TestDbContextFactory();
        using (var database = _factory.CreateDbContext())
        {
            database.Database.EnsureCreated();
            database.Tracks.RemoveRange(database.Tracks);
            database.QueueItems.RemoveRange(database.QueueItems);
            database.PlayerStates.RemoveRange(database.PlayerStates);
            database.SaveChanges();
        }

        _notifier = new Mock<SoundRequestNotifier>(_broadcaster);
        _youTubeCache
            .Setup(cache =>
                cache.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (string videoId, string url, bool wantVideo, CancellationToken cancellationToken) =>
                    new YouTubeCacheInfo(
                        videoId,
                        "queued",
                        string.Empty,
                        string.Empty,
                        "queued",
                        "none",
                        null
                    )
            );
        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
        _queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        _player = new MainPlayer(
            _stateManager,
            _notifier.Object,
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            new Mock<MARS.Platform.Infrastructure.Postgres.Extensions.IMarsSchemaReady<MediaDbContext>>().Object,
            _businessActivity.Object,
            NullLogger<MainPlayer>.Instance,
            _youTubeCache.Object
        );

        _commands = CreateCommands(new SoundRequestConfiguration());
    }

    private SoundRequestCommandsService CreateCommands(
        SoundRequestConfiguration configuration,
        SpotifyConfiguration? spotifyConfiguration = null,
        RecordingHttpMessageHandler? spotifyHandler = null
    ) =>
        new(
            _youTubeApi.Object,
            _youTubeCache.Object,
            new SoundCloudResolver(_mediaApi.Object, NullLogger<SoundCloudResolver>.Instance),
            new YandexMusicResolver(_mediaApi.Object, NullLogger<YandexMusicResolver>.Instance),
            new SpotifyResolver(
                new SpotifyApiClient(
                    new HttpClient(
                        spotifyHandler
                            ?? new RecordingHttpMessageHandler(_ =>
                                RecordingHttpMessageHandler.Json("{}")
                            )
                    ),
                    Options.Create(spotifyConfiguration ?? new SpotifyConfiguration()),
                    NullLogger<SpotifyApiClient>.Instance
                )
            ),
            _queue,
            _factory,
            _player,
            _stateManager,
            _notifier.Object,
            Options.Create(configuration),
            _businessActivity.Object,
            NullLogger<SoundRequestCommandsService>.Instance
        );

    public async ValueTask InitializeAsync()
    {
        await _stateManager.InitializeAsync();
        await ((Microsoft.Extensions.Hosting.IHostedService)_player).StartAsync(
            TestContext.Current.CancellationToken
        );
    }

    public void Dispose()
    {
        _stateManager.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task EmptyQueryIsRejected()
    {
        await InitializeAsync();

        Assert.Equal(
            "Неверные параметры запроса",
            await _commands.AddTrackAsync("  ", "viewer", TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task WithoutViewerIdQueryIsRejected()
    {
        await InitializeAsync();

        Assert.Equal(
            "Неверные параметры запроса",
            await _commands.AddTrackAsync(
                "https://youtu.be/abc",
                string.Empty,
                TestContext.Current.CancellationToken
            )
        );
    }

    /// <summary>
    /// Пока плеер остановлен, приём реквестов закрыт: иначе треки копились бы
    /// в очереди и включались разом при первом же запуске.
    /// </summary>
    [Fact]
    public async Task StoppedPlayerRefusesRequests()
    {
        await InitializeAsync();

        var answer = await _commands.AddTrackAsync(
            "https://youtu.be/abc",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Прием реквестов приостановлен - плеер остановлен", answer);
    }

    /// <summary>
    /// Ссылка YouTube без сети не превращается в «неверные параметры»: команда
    /// отвечает отдельно о том, что видео не распозналось. Иначе зритель искал
    /// бы ошибку в своём запросе, хотя запрос был правильный.
    /// </summary>
    [Fact]
    public async Task LinkIsRecognisedButNotResolvedWithoutNetwork()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddTrackAsync(
            "https://youtu.be/dQw4w9WgXcQ",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("не удалось распознать", answer);
        Assert.NotEqual("Неверные параметры запроса", answer);
    }

    /// <summary>
    /// Ссылки всех трёх источников распознаются, а не-youtube строка идёт в
    /// поиск: иначе реквест отваливался бы с «не найдено» вместо поиска.
    /// </summary>
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://soundcloud.com/artist/track")]
    [InlineData("https://music.yandex.ru/album/39688866/track/143540328")]
    [InlineData("https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC")]
    public async Task KnownLinksAreRecognisedAsLinks(string link)
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddTrackAsync(
            link,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.NotEqual("SoundRequest отключен в конфигурации", answer);
    }

    [Fact]
    public async Task CurrentSongIsReported()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var song = await _commands.GetCurrentSongAsync(TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(song));
    }

    [Fact]
    public async Task QueuePositionOfUnknownViewerIsReported()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var position = await _commands.GetUserQueuePositionAsync("никого-нет");

        Assert.False(string.IsNullOrWhiteSpace(position));
    }

    [Fact]
    public async Task ClearingEmptyQueueIsSafe()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.ClearQueueAsync(TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.Empty(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task PauseAndResumeStopAndContinuePlayback()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        await _commands.PausePlaybackAsync(TestContext.Current.CancellationToken);
        Assert.Equal(PlaybackState.Paused, _player.GetState().State);

        await _commands.ResumePlaybackAsync(TestContext.Current.CancellationToken);
        Assert.Equal(PlaybackState.Playing, _player.GetState().State);

        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "sound-request"
                        && activity.Action == "playback-paused"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "sound-request"
                        && activity.Action == "playback-resumed"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task StopPlaybackIsAcknowledged()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.StopPlaybackAsync(TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.Equal(PlaybackState.Stopped, _player.GetState().State);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "playback-stopped"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Отмена собственного реквеста убирает трек из очереди и отвечает зрителю:
    /// иначе человек ждал бы трек, который уже не сыграет.
    /// </summary>
    [Fact]
    public async Task CancellingOwnRequestRemovesTrack()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        await _queue.AddToQueueAsync(Track("трек-2"), "viewer", DateTime.UtcNow);

        var answer = await _commands.CancelLastTrackAsync(
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.Single(await _queue.GetQueueAsync());
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "track-cancelled"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                        && activity.ActorId == "viewer"
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CancellingWithoutRequestsIsReported()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.CancelLastTrackAsync(
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.False(string.IsNullOrWhiteSpace(answer));
    }

    /// <summary>
    /// Пустой идентификатор отвергается словами, а не ошибкой: иначе зритель
    /// видел бы «Ошибка при выполнении» вместо понятного отказа.
    /// </summary>
    [Fact]
    public async Task EmptyIdIsRejectedWithReadableAnswer()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var played = await _commands.PlayQueueItemNowAsync(
            Guid.Empty,
            TestContext.Current.CancellationToken
        );
        var reordered = await _commands.ReorderQueueItemAsync(
            Guid.Empty,
            0,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("❌ ID трека не может быть пустым", played);
        Assert.Equal("❌ ID элемента не может быть пустым", reordered);
    }

    /// <summary>
    /// Неизвестный идентификатор не роняет команду: ответ содержит ошибку,
    /// а не исключение, иначе кнопка в чате давала бы 500.
    /// </summary>
    [Fact]
    public async Task UnknownIdIsReportedAsError()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var played = await _commands.PlayQueueItemNowAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken
        );
        var reordered = await _commands.ReorderQueueItemAsync(
            Guid.NewGuid(),
            0,
            TestContext.Current.CancellationToken
        );

        Assert.False(string.IsNullOrWhiteSpace(played));
        Assert.False(string.IsNullOrWhiteSpace(reordered));
    }

    [Fact]
    public async Task ReorderFailureIsLoggedAsFailedBusinessActivity()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.ReorderQueueItemAsync(
            Guid.NewGuid(),
            0,
            TestContext.Current.CancellationToken
        );

        Assert.False(string.IsNullOrWhiteSpace(answer));
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "sound-request"
                        && activity.Action == "queue-reordered"
                        && activity.Outcome == BusinessActivityOutcome.Failed
                    ),
                    It.IsAny<Exception>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ReorderCancellationIsRethrown()
    {
        await InitializeAsync();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _commands.ReorderQueueItemAsync(Guid.NewGuid(), 1, cts.Token)
        );
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity => activity.Action == "queue-reordered"),
                    It.IsAny<Exception>()
                ),
            Times.Never
        );
    }

    /// <summary>
    /// Уведомление подписчиков уходит при смене состава очереди: без него
    /// оверлей показывал бы старый список.
    /// </summary>
    [Fact]
    public async Task QueueChangesAreBroadcast()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        using var subscription = _broadcaster.Subscribe("commands-test");
        await _commands.ClearQueueAsync(TestContext.Current.CancellationToken);

        // Очистка сначала останавливает плеер (PlayerStateChange), затем
        // публикует обновлённый снимок очереди (QueueChanged).
        var message = await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken);
        while (message.EventCase == SoundRequestEvent.EventOneofCase.PlayerStateChange)
        {
            message = await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(SoundRequestEvent.EventOneofCase.QueueChanged, message.EventCase);
    }

    /// <summary>
    /// Готовый трек добавляется без поиска: найденный трек не должен искаться
    /// заново, а его название попадает в ответ.
    /// </summary>
    [Fact]
    public async Task ResolvedTrackIsAddedWithoutSearch()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddTrackAsync(
            Track("найденный трек"),
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("найденный трек", answer);
        Assert.Equal(2, (await _queue.GetQueueAsync()).Count);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "track-queued"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                        && activity.ActorId == "viewer"
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Трек длиннее двенадцати минут отклоняется: очередь озвучки пережила бы его,
    /// но следующие запросы ждали бы слишком долго.
    /// </summary>
    [Fact]
    public async Task TooLongTrackIsRejected()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var longTrack = Track("долгий");
        longTrack.Duration = TimeSpan.FromMinutes(20);

        var answer = await _commands.AddTrackAsync(
            longTrack,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("слишком длинный", answer);
        Assert.Single(await _queue.GetQueueAsync());
    }

    /// <summary>
    /// Без идентификатора зрителя трек не добавляется: иначе в очереди появился бы
    /// трек, который никто не отменяет.
    /// </summary>
    [Fact]
    public async Task TrackWithoutViewerIsRejected()
    {
        await InitializeAsync();

        var answer = await _commands.AddTrackAsync(
            Track("трек"),
            "  ",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Неверные параметры запроса", answer);
    }

    /// <summary>
    /// Плейлист при остановленном плеере не разбирается: приём реквестов
    /// приостановлен, и обращение к сети было бы напрасным.
    /// </summary>
    [Fact]
    public async Task PlaylistIsRejectedWhilePlayerIsStopped()
    {
        await InitializeAsync();

        var answer = await _commands.AddPlaylistAsync(
            "https://youtube.com/playlist?list=PL1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Прием реквестов приостановлен - плеер остановлен", answer);
    }

    /// <summary>
    /// Плейлист без треков честно сообщает об этом, а не добавляет в очередь
    /// случайные записи из выдачи.
    /// </summary>
    [Fact]
    public async Task PlaylistWithoutTracksIsReported()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddPlaylistAsync(
            "https://example.org/not-a-playlist",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.Single(await _queue.GetQueueAsync());
    }

    /// <summary>
    /// Ссылка на одиночное видео без параметра list не плейлист: команда должна
    /// подсказать !sr, а не пытаться разобрать её как список.
    /// </summary>
    [Fact]
    public async Task PlaylistRejectsYouTubeSingleVideoLinkWithHint()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddPlaylistAsync(
            "https://music.youtube.com/watch?v=Jl7keidAvpU&si=vGgm7iEBPQve2D1m&drli=1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            "Ссылка ведёт на одно видео — используйте !sr, или укажите ссылку на плейлист.",
            answer
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    /// <summary>
    /// watch-ссылка с параметром list остаётся плейлистом: правило отклоняет
    /// только ссылки без list, а не все watch-ссылки.
    /// </summary>
    [Fact]
    public async Task PlaylistAcceptsWatchLinkWithListParameter()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        const string url =
            "https://www.youtube.com/watch?v=2A2suNVoqe0&list=PLB6r_8YDnipM5IcA6UyyuFp772VkEjj9_";
        _youTubeApi
            .Setup(api => api.GetPlaylistVideosAsync(url, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Video("dQw4w9WgXcQ", "Первый")]);

        var answer = await _commands.AddPlaylistAsync(
            url,
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Добавлено треков: 1", answer);
    }

    /// <summary>
    /// Время ожидания считается по остатку текущего трека и длине следующих: иначе
    /// зритель получил бы неверный номер в очереди.
    /// </summary>
    [Fact]
    public async Task WaitTimeIsCalculatedFromQueue()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var waitTime = await InvokeAsync(
            "CalculateWaitTimeAsync",
            [2],
            TestContext.Current.CancellationToken
        );

        Assert.True(waitTime >= TimeSpan.Zero);
    }

    /// <summary>
    /// Ожидание форматируется по-русски и с «~»: точный прогноз всё равно врёт из-за
    /// рекламы между треками.
    /// </summary>
    [Theory]
    [InlineData(30, "30 сек")]
    [InlineData(60, "минута")]
    [InlineData(95, "1 мин 35 сек")]
    [InlineData(600, "10 мин")]
    [InlineData(3900, "1 ч 5 мин")]
    public void WaitTimeIsFormattedForViewer(int seconds, string expected)
    {
        var formatted = Invoke<string>("FormatWaitTime", [TimeSpan.FromSeconds(seconds)]);

        Assert.Contains(expected, formatted);
    }

    /// <summary>
    /// Ссылка на YouTube разбирается в идентификатор: без него не найдётся трек по
    /// ссылке.
    /// </summary>
    [Fact]
    public void YouTubeVideoIdIsExtracted()
    {
        Assert.Equal(
            "dQw4w9WgXcQ",
            Invoke<string?>("ExtractYouTubeVideoId", ["https://youtu.be/dQw4w9WgXcQ"])
        );
        Assert.Null(Invoke<string?>("ExtractYouTubeVideoId", ["https://example.org/abc123"]));
    }

    /// <summary>
    /// Ожидание меньше секунды честно об этом говорит: обещать точное время после
    /// «0 сек» бессмысленно, треки начинаются не мгновенно.
    /// </summary>
    [Fact]
    public void SubSecondWaitTimeIsReported()
    {
        var formatted = Invoke<string>("FormatWaitTime", [TimeSpan.FromMilliseconds(400)]);

        Assert.Contains("меньше секунды", formatted);
    }

    [Fact]
    public async Task VideoLinkIsResolvedThroughApiAndCached()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var video = Video("dQw4w9WgXcQ", "Начало");
        _youTubeApi
            .Setup(api =>
                api.GetVideoAsync("https://youtu.be/dQw4w9WgXcQ", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(video);
        _youTubeCache
            .Setup(cache =>
                cache.EnsureAsync(video.Id, It.IsAny<string>(), true, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new YouTubeCacheInfo(
                    video.Id,
                    "ready",
                    $"/api/SoundRequest/cache/{video.Id}/audio.m4a",
                    "audio",
                    "ready",
                    "none",
                    null
                )
            );

        var answer = await _commands.AddTrackAsync(
            "https://youtu.be/dQw4w9WgXcQ",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Начало", answer);
        var added = (await _queue.GetQueueAsync()).Single(item => item.Track!.VideoId == video.Id);
        Assert.Equal("Начало", added.Track!.TrackName);
        Assert.Equal(["Miku"], added.Track.Authors!);
        Assert.Equal(new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"), added.Track.Url);
        Assert.Equal($"/api/SoundRequest/cache/{video.Id}/audio.m4a", added.Track.MediaUrl);
        Assert.Equal("audio", added.Track.MediaKind);
        Assert.Equal("ready", added.Track.CacheStatus);
        _youTubeCache.Verify(
            cache =>
                cache.EnsureAsync(
                    video.Id,
                    It.IsAny<string>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.AtLeastOnce
        );
    }

    [Fact]
    public async Task TextQueryIsResolvedThroughApiAndCached()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var first = Video("dQw4w9WgXcQ", "Первое совпадение");
        var second = Video("9bZkp7q19f0", "Второе совпадение");
        _youTubeApi
            .Setup(api => api.SearchVideosAsync("miku", 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second]);

        var answer = await _commands.AddTrackAsync(
            "miku",
            "viewer",
            TestContext.Current.CancellationToken,
            "Miku Enjoyer"
        );

        Assert.Contains(first.Title, answer);
        var added = (await _queue.GetQueueAsync()).Single(item => item.Track!.VideoId == first.Id);
        Assert.Equal(first.Title, added.Track!.TrackName);
        Assert.Equal("Miku Enjoyer", added.RequestedByDisplayName);
        Assert.Equal("viewer", added.RequestedByTwitchId);
    }

    [Fact]
    public async Task CacheFailureKeepsTrackQueuedWithFailedStatus()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var video = Video("dQw4w9WgXcQ", "Начало");
        _youTubeApi
            .Setup(api =>
                api.GetVideoAsync("https://youtu.be/dQw4w9WgXcQ", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(video);
        _youTubeCache
            .Setup(cache =>
                cache.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("yt-dlp down"));

        var answer = await _commands.AddTrackAsync(
            "https://youtu.be/dQw4w9WgXcQ",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer);
        var added = (await _queue.GetQueueAsync()).Single(item => item.Track!.VideoId == video.Id);
        Assert.Equal("failed", added.Track!.CacheStatus);
        Assert.Null(added.Track.MediaUrl);
    }

    [Fact]
    public async Task BareVideoIdIsResolvedWithoutTextSearch()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var video = Video("dQw4w9WgXcQ", "Прямой идентификатор");
        _youTubeApi
            .Setup(api => api.GetVideoAsync("dQw4w9WgXcQ", It.IsAny<CancellationToken>()))
            .ReturnsAsync(video);

        var answer = await _commands.AddTrackAsync(
            "dQw4w9WgXcQ",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Прямой идентификатор", answer);
        _youTubeApi.Verify(
            api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    /// <summary>
    /// Повторный заказ после вытеснения: ответ <c>queued</c> без URL обязан
    /// очистить старую ссылку, иначе клиент проигрывает её и получает 404.
    /// </summary>
    [Fact]
    public async Task QueuedCacheClearsStaleMediaUrlAfterInsert()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        const string videoId = "dQw4w9WgXcQ";
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.Add(
                new BaseTrackInfo
                {
                    Id = Guid.NewGuid(),
                    TrackName = "Старый трек",
                    Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                    VideoId = videoId,
                    MediaUrl = $"/api/SoundRequest/cache/{videoId}/audio.m4a",
                    MediaKind = "audio",
                    CacheStatus = "ready",
                }
            );
            await database.SaveChangesAsync(cancellationToken);
        }

        var trackWasInsertedBeforeEnsure = false;
        _youTubeCache
            .Setup(storage =>
                storage.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (
                    string requestedVideoId,
                    string url,
                    bool wantVideo,
                    CancellationToken token
                ) =>
                {
                    await using var database = await _factory.CreateDbContextAsync(token);
                    trackWasInsertedBeforeEnsure = await database.QueueItems.AnyAsync(
                        item => item.Track!.VideoId == videoId,
                        token
                    );

                    return new YouTubeCacheInfo(
                        requestedVideoId,
                        "queued",
                        string.Empty,
                        string.Empty,
                        "queued",
                        "none",
                        null
                    );
                }
            );

        var answer = await _commands.AddTrackAsync(
            $"https://youtu.be/{videoId}",
            "viewer",
            cancellationToken
        );

        Assert.Contains("Добавлено", answer);
        Assert.True(trackWasInsertedBeforeEnsure, "кеш запрошен до вставки трека в очередь");

        await using var verify = await _factory.CreateDbContextAsync(cancellationToken);
        var stored = await verify
            .Tracks.AsNoTracking()
            .SingleAsync(track => track.VideoId == videoId, cancellationToken);

        Assert.Null(stored.MediaUrl);
        Assert.Equal("queued", stored.CacheStatus);
        Assert.Equal("video", stored.MediaKind);
    }

    /// <summary>
    /// Переиспользованный трек не должен уехать в старт со старым объектом:
    /// Ensure возвращает ready, события готовности в этом случае нет, и без
    /// переноса полей в queueItem.Track плеер увидел бы mediaUrl=null.
    /// </summary>
    [Fact]
    public async Task ExistingTrackGetsFreshReadyMediaOnAutoplay()
    {
        await InitializeAsync();
        const string videoId = "dQw4w9WgXcQ";
        var cancellationToken = TestContext.Current.CancellationToken;
        var readyUrl = $"/api/SoundRequest/cache/{videoId}/video.mp4";

        await _stateManager.SetCurrentQueueItemAsync(null, notify: false);

        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.Add(
                new BaseTrackInfo
                {
                    TrackName = "Старый трек",
                    Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                    VideoId = videoId,
                    MediaUrl = $"/api/SoundRequest/cache/{videoId}/audio.m4a",
                    MediaKind = "audio",
                    CacheStatus = "ready",
                }
            );
            await database.SaveChangesAsync(cancellationToken);
        }

        _youTubeCache
            .Setup(storage =>
                storage.EnsureAsync(
                    videoId,
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new YouTubeCacheInfo(videoId, "ready", readyUrl, "video", "ready", "ready", null)
            );

        var answer = await _commands.AddTrackAsync(
            $"https://youtu.be/{videoId}",
            "viewer",
            cancellationToken
        );

        Assert.Contains("Добавлено", answer);

        var currentTrack = _player.GetState().CurrentQueueItem?.Track;
        Assert.NotNull(currentTrack);
        Assert.Equal(readyUrl, currentTrack.MediaUrl);
        Assert.Equal("ready", currentTrack.CacheStatus);
        Assert.Equal("video", currentTrack.MediaKind);
    }

    [Fact]
    public async Task PlaylistTracksAreQueuedWithAudioOnlyCacheRequests()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var first = Video("dQw4w9WgXcQ", "Первый");
        var second = Video("9bZkp7q19f0", "Второй");
        _youTubeApi
            .Setup(api =>
                api.GetPlaylistVideosAsync(
                    "https://youtube.com/playlist?list=PL1",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([first, second]);

        var insertedIds = new List<string>();
        _youTubeCache
            .Setup(storage =>
                storage.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (
                    string requestedVideoId,
                    string url,
                    bool wantVideo,
                    CancellationToken token
                ) =>
                {
                    await using var database = await _factory.CreateDbContextAsync(token);
                    var isInserted = await database.QueueItems.AnyAsync(
                        item => item.Track!.VideoId == requestedVideoId,
                        token
                    );

                    if (isInserted)
                    {
                        insertedIds.Add(requestedVideoId);
                    }

                    return new YouTubeCacheInfo(
                        requestedVideoId,
                        "ready",
                        $"/api/SoundRequest/cache/{requestedVideoId}/audio.m4a",
                        "audio",
                        "ready",
                        "none",
                        null
                    );
                }
            );

        var answer = await _commands.AddPlaylistAsync(
            "https://youtube.com/playlist?list=PL1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Contains("2", answer);
        _youTubeCache.Verify(
            storage =>
                storage.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    false,
                    It.IsAny<CancellationToken>()
                ),
            Times.Exactly(2)
        );
        _youTubeCache.Verify(
            storage =>
                storage.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        Assert.Equal(new[] { first.Id, second.Id }, insertedIds);

        await using var verify = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var stored = await verify
            .Tracks.AsNoTracking()
            .Where(track => track.VideoId == first.Id || track.VideoId == second.Id)
            .OrderBy(track => track.VideoId)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, stored.Count);
        Assert.All(
            stored,
            track =>
            {
                Assert.Equal($"/api/SoundRequest/cache/{track.VideoId}/audio.m4a", track.MediaUrl);
                Assert.Equal("ready", track.CacheStatus);
                Assert.Equal("audio", track.MediaKind);
            }
        );
    }

    private const string YandexTrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";

    [Fact]
    public async Task YandexMusicLinkIsResolvedAndQueuedAudioOnly()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        const string artworkUrl = "https://music-avatars.music.yandex.net/album/39688866/400x400";
        _mediaApi
            .Setup(api => api.ResolveAsync(YandexTrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeResolvedMedia(
                    "143540328",
                    YandexTrackUrl,
                    "VIBE COP",
                    "HEALTH",
                    TimeSpan.FromSeconds(173),
                    artworkUrl,
                    false
                )
            );

        var answer = await _commands.AddTrackAsync(
            YandexTrackUrl,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer);
        Assert.Contains("VIBE COP", answer);
        var added = (await _queue.GetQueueAsync()).Single(item =>
            item.Track!.VideoId == "yandexmusic:143540328"
        );
        Assert.Equal(new Uri(YandexTrackUrl), added.Track!.Url);
        Assert.Equal(["HEALTH"], added.Track.Authors!);
        Assert.Equal(new Uri(artworkUrl), added.Track.ArtworkUrl);
        Assert.Equal("queued", added.Track.CacheStatus);
        _youTubeCache.Verify(
            cache =>
                cache.EnsureAsync(
                    "ym-143540328",
                    YandexTrackUrl,
                    false,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ExistingYandexMusicTrackIsFoundByUrlWithoutResolve()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.Add(
                new BaseTrackInfo
                {
                    Id = Guid.NewGuid(),
                    TrackName = "Из БД",
                    Url = new Uri(YandexTrackUrl),
                    VideoId = "yandexmusic:143540328",
                    Duration = TimeSpan.FromMinutes(3),
                    CacheStatus = "queued",
                }
            );
            await database.SaveChangesAsync(cancellationToken);
        }

        var answer = await _commands.AddTrackAsync(YandexTrackUrl, "viewer", cancellationToken);

        Assert.Contains("Из БД", answer);
        _mediaApi.Verify(
            api => api.ResolveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _youTubeCache.Verify(
            cache =>
                cache.EnsureAsync(
                    "ym-143540328",
                    YandexTrackUrl,
                    false,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DisabledYandexMusicReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(
            new SoundRequestConfiguration { EnabledPlatforms = ["YouTube", "SoundCloud"] }
        );

        var answer = await commands.AddTrackAsync(
            YandexTrackUrl,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Яндекс.Музыка отключена в конфигурации SoundRequest", answer);
    }

    [Fact]
    public async Task UnrecognizedYandexMusicLinkReportsFailure()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        _mediaApi
            .Setup(api => api.ResolveAsync(YandexTrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync((YouTubeResolvedMedia?)null);

        var answer = await _commands.AddTrackAsync(
            YandexTrackUrl,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("не удалось распознать трек Яндекс.Музыки по ссылке", answer);
    }

    [Fact]
    public async Task AllPlatformsDisabledReportsServiceDisabled()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(new SoundRequestConfiguration { EnabledPlatforms = [] });

        var answer = await commands.AddTrackAsync(
            YandexTrackUrl,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("SoundRequest отключен в конфигурации", answer);
    }

    [Theory]
    [InlineData("https://music.yandex.ru/album/39688866")]
    [InlineData("https://music.yandex.ru/users/login/playlists/123")]
    [InlineData("https://music.yandex.ru/artist/456/tracks")]
    public async Task YandexMusicPlaylistUrlsResolveThroughResolver(string playlistUrl)
    {
        await InitializeAsync();
        await StartPlayingAsync();
        _mediaApi
            .Setup(api => api.ResolvePlaylistAsync(playlistUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<YouTubeResolvedMedia>());

        var answer = await _commands.AddPlaylistAsync(
            playlistUrl,
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Не удалось прочитать плейлист", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(playlistUrl, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DisabledYandexMusicPlaylistReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(
            new SoundRequestConfiguration { EnabledPlatforms = ["YouTube"] }
        );

        var answer = await commands.AddPlaylistAsync(
            "https://music.yandex.ru/playlists/abc",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Яндекс.Музыка отключена в конфигурации SoundRequest", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task DisabledSoundCloudPlaylistReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(
            new SoundRequestConfiguration { EnabledPlatforms = ["YouTube", "YandexMusic"] }
        );

        var answer = await commands.AddPlaylistAsync(
            "https://soundcloud.com/artist/sets/playlist",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("SoundCloud отключен в конфигурации SoundRequest", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SpotifyLinkResolvesMetadataAndPicksClosestYouTubeDuration()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        _youTubeApi
            .Setup(api =>
                api.SearchVideosAsync(
                    "Rick Astley - Never Gonna Give You Up",
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                new YouTubeVideoInfo(
                    "aaaaaaaaaaa",
                    "https://www.youtube.com/watch?v=aaaaaaaaaaa",
                    "Clip",
                    "Rick Astley",
                    TimeSpan.FromSeconds(60),
                    null
                ),
                new YouTubeVideoInfo(
                    "bbbbbbbbbbb",
                    "https://www.youtube.com/watch?v=bbbbbbbbbbb",
                    "Official",
                    "Rick Astley",
                    TimeSpan.FromSeconds(212),
                    null
                ),
            ]);
        var commands = CreateCommands(
            new SoundRequestConfiguration(),
            CreateSpotifyCredentials(),
            CreateSpotifyHandler()
        );

        var answer = await commands.AddTrackAsync(
            $"https://open.spotify.com/track/{SpotifyTestTrackId}",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer, StringComparison.Ordinal);
        var added = (await _queue.GetQueueAsync()).Single(item =>
            item.Track!.VideoId == $"spotify:{SpotifyTestTrackId}"
        );
        Assert.Equal("Never Gonna Give You Up", added.Track!.TrackName);
        Assert.Equal(["Rick Astley"], added.Track.Authors!);
        Assert.Equal("https://img.test/cover.jpg", added.Track.ArtworkUrl?.ToString());
        Assert.Contains("bbbbbbbbbbb", added.Track.Url.ToString(), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(212), added.Track.Duration);
        _youTubeCache.Verify(
            cache =>
                cache.EnsureAsync(
                    $"sp-{SpotifyTestTrackId}",
                    It.IsAny<string>(),
                    true,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SpotifyTrackFallsBackToFirstVideoWhenDurationsUnknown()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        _youTubeApi
            .Setup(api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                new YouTubeVideoInfo(
                    "aaaaaaaaaaa",
                    "https://www.youtube.com/watch?v=aaaaaaaaaaa",
                    "First",
                    "Rick Astley",
                    null,
                    null
                ),
                new YouTubeVideoInfo(
                    "bbbbbbbbbbb",
                    "https://www.youtube.com/watch?v=bbbbbbbbbbb",
                    "Second",
                    "Rick Astley",
                    null,
                    null
                ),
            ]);
        var commands = CreateCommands(
            new SoundRequestConfiguration(),
            CreateSpotifyCredentials(),
            CreateSpotifyHandler()
        );

        var answer = await commands.AddTrackAsync(
            $"https://open.spotify.com/track/{SpotifyTestTrackId}",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer, StringComparison.Ordinal);
        var added = (await _queue.GetQueueAsync()).Single(item =>
            item.Track!.VideoId == $"spotify:{SpotifyTestTrackId}"
        );
        Assert.Contains("aaaaaaaaaaa", added.Track!.Url.ToString(), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(213), added.Track.Duration);
    }

    [Fact]
    public async Task SpotifyTrackLinkWithoutCredentialsDoesNotReuseStoredTrack()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.Add(
                new BaseTrackInfo
                {
                    Id = Guid.CreateVersion7(DateTime.Now),
                    VideoId = $"spotify:{SpotifyTestTrackId}",
                    TrackName = "Stored Spotify track",
                    Url = new Uri("https://www.youtube.com/watch?v=bbbbbbbbbbb"),
                    Duration = TimeSpan.FromSeconds(213),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                }
            );
            await database.SaveChangesAsync(cancellationToken);
        }

        var answer = await _commands.AddTrackAsync(
            $"https://open.spotify.com/track/{SpotifyTestTrackId}",
            "viewer",
            cancellationToken
        );

        Assert.Equal("Spotify отключен в конфигурации SoundRequest", answer);
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SpotifyInvalidTrackLinkReportsResolveError()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var handler = CreateSpotifyHandler();
        var commands = CreateCommands(
            new SoundRequestConfiguration(),
            CreateSpotifyCredentials(),
            handler
        );

        var answer = await commands.AddTrackAsync(
            "https://open.spotify.com/track/short",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("не удалось распознать трек Spotify по ссылке", answer);
        Assert.Empty(handler.Requests);
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SpotifyTrackNotFoundReportsResolveError()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(
            new SoundRequestConfiguration(),
            CreateSpotifyCredentials(),
            CreateSpotifyHandler(HttpStatusCode.NotFound)
        );

        var answer = await commands.AddTrackAsync(
            $"https://open.spotify.com/track/{SpotifyTestTrackId}",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("не удалось распознать трек Spotify по ссылке", answer);
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SpotifyLinkWithoutCredentialsReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddTrackAsync(
            $"https://open.spotify.com/track/{SpotifyTestTrackId}",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Spotify отключен в конфигурации SoundRequest", answer);
        _youTubeApi.Verify(
            api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Theory]
    [InlineData("https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX")]
    [InlineData("https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M")]
    public async Task SpotifyAlbumAndPlaylistLinksAreRejected(string link)
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(new SoundRequestConfiguration(), CreateSpotifyCredentials());

        var answer = await commands.AddTrackAsync(
            link,
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Поддерживаются только ссылки на отдельные треки Spotify", answer);
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SpotifyPlaylistIsRejectedThroughPlaylistCommand()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(new SoundRequestConfiguration(), CreateSpotifyCredentials());

        var answer = await commands.AddPlaylistAsync(
            "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            "Плейлисты и альбомы Spotify не поддерживаются: используйте ссылку на отдельный трек",
            answer
        );
    }

    [Fact]
    public async Task SpotifyPlaylistWithoutCredentialsReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.AddPlaylistAsync(
            "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Spotify отключен в конфигурации SoundRequest", answer);
    }

    [Fact]
    public async Task DisabledYouTubePlaylistReportsConfigurationMessage()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(
            new SoundRequestConfiguration { EnabledPlatforms = ["SoundCloud", "YandexMusic"] }
        );

        var answer = await commands.AddPlaylistAsync(
            "https://youtube.com/playlist?list=PL1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("YouTube отключен в конфигурации SoundRequest", answer);
        _youTubeApi.Verify(
            api => api.GetPlaylistVideosAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task AllPlatformsDisabledPlaylistReportsServiceDisabled()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var commands = CreateCommands(new SoundRequestConfiguration { EnabledPlatforms = [] });

        var answer = await commands.AddPlaylistAsync(
            "https://music.yandex.ru/playlists/abc",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("SoundRequest отключен в конфигурации", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Theory]
    [InlineData("music.yandex.ru/playlists/abc")]
    [InlineData("music.yandex.ru/users/login/playlists/123")]
    public async Task YandexMusicPlaylistUrlsWithoutSchemeAreNormalized(string playlistUrl)
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var normalizedUrl = $"https://{playlistUrl}";
        _mediaApi
            .Setup(api => api.ResolvePlaylistAsync(normalizedUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<YouTubeResolvedMedia>());

        var answer = await _commands.AddPlaylistAsync(
            playlistUrl,
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Не удалось прочитать плейлист", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(normalizedUrl, It.IsAny<CancellationToken>()),
            Times.Once
        );
        Assert.Single(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task SingleYandexMusicTrackUrlIsNotPlaylist()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        _youTubeApi
            .Setup(api => api.GetPlaylistVideosAsync(YandexTrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<YouTubeVideoInfo>());

        var answer = await _commands.AddPlaylistAsync(
            YandexTrackUrl,
            "viewer",
            10,
            cancellationToken
        );

        Assert.Equal("Не удалось прочитать плейлист", answer);
        _mediaApi.Verify(
            api => api.ResolvePlaylistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _youTubeApi.Verify(
            api => api.GetPlaylistVideosAsync(YandexTrackUrl, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task GetCurrentSongWithoutTracksReportsNoInfo()
    {
        await InitializeAsync();

        var song = await _commands.GetCurrentSongAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Нет информации о текущей песне", song);
    }

    [Fact]
    public async Task GetCurrentSongReturnsLatestPlayedTrack()
    {
        await InitializeAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        var older = Track("Song A");
        older.LastTimePlays = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var newer = Track("Song B");
        newer.LastTimePlays = new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc);

        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.AddRange(older, newer);
            await database.SaveChangesAsync(cancellationToken);
        }

        var song = await _commands.GetCurrentSongAsync(cancellationToken);

        Assert.Equal("Сейчас: Song B", song);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetUserQueuePositionRejectsMissingViewer(string? viewerId)
    {
        await InitializeAsync();

        var position = await _commands.GetUserQueuePositionAsync(viewerId!);

        Assert.Equal("Не удалось определить пользователя", position);
    }

    [Fact]
    public async Task GetUserQueuePositionReportsViewerPlaceInQueue()
    {
        await InitializeAsync();
        await _queue.AddToQueueAsync(Track("first"), "other", DateTime.UtcNow);
        await _queue.AddToQueueAsync(Track("second"), "viewer", DateTime.UtcNow);

        var position = await _commands.GetUserQueuePositionAsync("viewer");

        Assert.Equal("Ваша позиция в очереди: 2", position);
    }

    [Fact]
    public async Task GetUserQueuePositionReportsViewerNotInQueue()
    {
        await InitializeAsync();
        await _queue.AddToQueueAsync(Track("first"), "other", DateTime.UtcNow);

        var position = await _commands.GetUserQueuePositionAsync("viewer");

        Assert.Equal("Вы не в очереди", position);
    }

    [Fact]
    public async Task ClearQueueOnEmptyQueueReportsAlreadyEmpty()
    {
        await InitializeAsync();

        var answer = await _commands.ClearQueueAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Очередь уже пуста", answer);
    }

    [Fact]
    public async Task ClearQueueWithActiveItemClearsQueue()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.ClearQueueAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Очередь очищена", answer);
        Assert.Empty(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task PausePlaybackWhilePlayingPausesAndReports()
    {
        await InitializeAsync();
        await StartPlayingAsync();

        var answer = await _commands.PausePlaybackAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Воспроизведение остановлено", answer);
        Assert.Equal(PlaybackState.Paused, _player.GetState().State);
    }

    [Fact]
    public async Task PausePlaybackWhileStoppedReportsRefusal()
    {
        await InitializeAsync();

        var answer = await _commands.PausePlaybackAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Нельзя поставить паузу", answer);
        Assert.Equal(PlaybackState.Stopped, _player.GetState().State);
    }

    [Fact]
    public async Task ResumePlaybackWhilePausedResumesPlayback()
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Paused, notify: false);

        var answer = await _commands.ResumePlaybackAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Воспроизведение возобновлено", answer);
        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
    }

    [Fact]
    public async Task ResumePlaybackWhileStoppedWithEmptyQueueReportsNoTracks()
    {
        await InitializeAsync();

        var answer = await _commands.ResumePlaybackAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Нет треков в очереди", answer);
    }

    [Fact]
    public async Task ResumePlaybackWhileAlreadyPlayingReportsAlreadyPlaying()
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

        var answer = await _commands.ResumePlaybackAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Уже воспроизводится", answer);
    }

    [Fact]
    public async Task ReorderQueueItemWithEmptyIdReturnsValidationMessage()
    {
        await InitializeAsync();

        var answer = await _commands.ReorderQueueItemAsync(
            Guid.Empty,
            0,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("❌ ID элемента не может быть пустым", answer);
    }

    [Fact]
    public async Task ReorderQueueItemWithUnknownIdReportsNotFound()
    {
        await InitializeAsync();

        var answer = await _commands.ReorderQueueItemAsync(
            Guid.NewGuid(),
            0,
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Элемент не найден", answer);
    }

    [Fact]
    public async Task ReorderQueueItemMovesItemAndReportsSuccess()
    {
        await InitializeAsync();
        var first = await _queue.AddToQueueAsync(Track("first"), "viewer", DateTime.UtcNow);
        var second = await _queue.AddToQueueAsync(Track("second"), "viewer", DateTime.UtcNow);

        var answer = await _commands.ReorderQueueItemAsync(
            first.Id,
            1,
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Позиция обновлена", answer);
        var queue = await _queue.GetQueueAsync();
        Assert.Equal(second.Id, queue[0].Id);
        Assert.Equal(first.Id, queue[1].Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CancelLastTrackWithMissingViewerReportsError(string? viewerId)
    {
        await InitializeAsync();

        var answer = await _commands.CancelLastTrackAsync(
            viewerId!,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Не удалось определить пользователя", answer);
    }

    [Fact]
    public async Task CancelLastTrackWithoutRequestsReportsNothingToCancel()
    {
        await InitializeAsync();

        var answer = await _commands.CancelLastTrackAsync(
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Нечего отменять", answer);
    }

    [Fact]
    public async Task PlayQueueItemNowUnknownIdReportsNotFound()
    {
        await InitializeAsync();

        var answer = await _commands.PlayQueueItemNowAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("❌ Трек не найден в очереди", answer);
    }

    [Fact]
    public async Task PlayQueueItemNowAtPositionZeroReportsAlreadyPlaying()
    {
        await InitializeAsync();
        var current = await _queue.AddToQueueAsync(Track("Current"), "viewer", DateTime.UtcNow);

        var answer = await _commands.PlayQueueItemNowAsync(
            current.Id,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("❌ Этот трек уже сейчас играет", answer);
    }

    [Fact]
    public async Task PlayQueueItemNowStartsQueuedItemAndAlignsState()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var next = await _queue.AddToQueueAsync(Track("Next"), "viewer", DateTime.UtcNow);
        var cancellationToken = TestContext.Current.CancellationToken;

        var answer = await _commands.PlayQueueItemNowAsync(next.Id, cancellationToken);

        Assert.Contains("Сейчас играет", answer);
        var state = await _stateManager.GetStateAsync();
        Assert.NotNull(state.CurrentQueueItem);
        Assert.NotNull(state.CurrentQueueItemId);
        Assert.Equal(state.CurrentQueueItem!.Id, state.CurrentQueueItemId);
        Assert.Equal("Next", state.CurrentQueueItem.Track!.TrackName);

        await using var database = await _factory.CreateDbContextAsync(cancellationToken);
        var storedCurrent = await database
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .SingleAsync(item => item.QueueOrder == 0, cancellationToken);
        Assert.Equal(next.Id, storedCurrent.Id);
        Assert.Equal("Next", storedCurrent.Track!.TrackName);
    }

    [Theory]
    [InlineData(PlaybackState.Playing)]
    [InlineData(PlaybackState.Paused)]
    [InlineData(PlaybackState.WaitingForTrack)]
    public async Task AddTrackAutoPlaysWhenQueueEmptyAndNoCurrentItem(PlaybackState state)
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(state, notify: false);

        var answer = await _commands.AddTrackAsync(
            Track("автозапуск"),
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer);
        var currentState = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, currentState.State);
        Assert.NotNull(currentState.CurrentQueueItem);
        Assert.Equal("автозапуск", currentState.CurrentQueueItem!.Track!.TrackName);
    }

    /// <summary>
    /// Пока плеер остановлен, приём реквестов закрыт и для трека из сущности:
    /// иначе треки копились бы в очереди и включались разом при запуске.
    /// </summary>
    [Fact]
    public async Task AddTrackEntityWithStoppedPlayerRefusesRequest()
    {
        await InitializeAsync();

        var answer = await _commands.AddTrackAsync(
            Track("стоп"),
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Прием реквестов приостановлен - плеер остановлен", answer);
        Assert.Empty(await _queue.GetQueueAsync());
    }

    [Theory]
    [InlineData(PlaybackState.Playing)]
    [InlineData(PlaybackState.Paused)]
    [InlineData(PlaybackState.WaitingForTrack)]
    public async Task AddTrackFromUrlAutoPlaysWhenNoCurrentItem(PlaybackState state)
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(state, notify: false);
        const string videoId = "dQw4w9WgXcQ";
        _youTubeApi
            .Setup(api =>
                api.GetVideoAsync($"https://youtu.be/{videoId}", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Video(videoId, "Автозапуск по ссылке"));

        var answer = await _commands.AddTrackAsync(
            $"https://youtu.be/{videoId}",
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer);
        var currentState = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, currentState.State);
        Assert.NotNull(currentState.CurrentQueueItem);
        Assert.Equal("Автозапуск по ссылке", currentState.CurrentQueueItem!.Track!.TrackName);
    }

    [Fact]
    public async Task AddTrackWithExistingCurrentItemDoesNotAutoPlay()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var before = await _stateManager.GetStateAsync();

        var answer = await _commands.AddTrackAsync(
            Track("второй"),
            "viewer",
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено", answer);
        var currentState = await _stateManager.GetStateAsync();
        Assert.Equal(before.CurrentQueueItemId, currentState.CurrentQueueItemId);
        Assert.Equal("первый", currentState.CurrentQueueItem!.Track!.TrackName);
        var queue = await _queue.GetQueueAsync();
        Assert.Equal(2, queue.Count);
        Assert.Equal("второй", queue[1].Track!.TrackName);
    }

    [Theory]
    [InlineData(PlaybackState.Playing)]
    [InlineData(PlaybackState.Paused)]
    [InlineData(PlaybackState.WaitingForTrack)]
    public async Task AddPlaylistAutoPlaysFirstTrackWhenNoCurrentItem(PlaybackState state)
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(state, notify: false);
        _youTubeApi
            .Setup(api =>
                api.GetPlaylistVideosAsync(
                    "https://youtube.com/playlist?list=PL1",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                Video("dQw4w9WgXcQ", "Первый плейлиста"),
                Video("9bZkp7q19f0", "Второй плейлиста"),
            ]);

        var answer = await _commands.AddPlaylistAsync(
            "https://youtube.com/playlist?list=PL1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено треков: 2", answer);
        var currentState = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, currentState.State);
        Assert.NotNull(currentState.CurrentQueueItem);
        Assert.Equal("Первый плейлиста", currentState.CurrentQueueItem!.Track!.TrackName);
        Assert.Equal(2, await _queue.GetQueueCountAsync());
    }

    [Fact]
    public async Task AddPlaylistWithExistingCurrentItemDoesNotAutoPlay()
    {
        await InitializeAsync();
        await StartPlayingAsync();
        var before = await _stateManager.GetStateAsync();
        _youTubeApi
            .Setup(api =>
                api.GetPlaylistVideosAsync(
                    "https://youtube.com/playlist?list=PL1",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                Video("dQw4w9WgXcQ", "Первый плейлиста"),
                Video("9bZkp7q19f0", "Второй плейлиста"),
            ]);

        var answer = await _commands.AddPlaylistAsync(
            "https://youtube.com/playlist?list=PL1",
            "viewer",
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Добавлено треков: 2", answer);
        var currentState = await _stateManager.GetStateAsync();
        Assert.Equal(before.CurrentQueueItemId, currentState.CurrentQueueItemId);
        Assert.Equal("первый", currentState.CurrentQueueItem!.Track!.TrackName);
        var queue = await _queue.GetQueueAsync();
        Assert.Equal(
            ["первый", "Первый плейлиста", "Второй плейлиста"],
            queue.Select(item => item.Track!.TrackName)
        );
    }

    [Fact]
    public async Task CachedSoundCloudUrlIsQueuedWithoutResolve()
    {
        await InitializeAsync();
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);
        const string soundCloudUrl = "https://soundcloud.com/tommy-enjoy/sets/aimer";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var database = await _factory.CreateDbContextAsync(cancellationToken))
        {
            database.Tracks.Add(
                new BaseTrackInfo
                {
                    Id = Guid.NewGuid(),
                    TrackName = "Aimer Cached",
                    Url = new Uri(soundCloudUrl),
                    Duration = TimeSpan.FromMinutes(2),
                }
            );
            await database.SaveChangesAsync(cancellationToken);
        }

        var answer = await _commands.AddTrackAsync(soundCloudUrl, "viewer", cancellationToken);

        Assert.Contains("Добавлено", answer);
        var queued = Assert.Single(await _queue.GetQueueAsync());
        Assert.Equal(soundCloudUrl, queued.Track!.Url.AbsoluteUri);
        _mediaApi.Verify(
            api => api.ResolveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, " через ~ 1 сек")]
    [InlineData(59, " через ~ 59 сек")]
    [InlineData(60, " через ~ минута")]
    [InlineData(61, " через ~ 1 мин 1 сек")]
    [InlineData(119, " через ~ 1 мин 59 сек")]
    [InlineData(120, " через ~ 2 мин")]
    [InlineData(125, " через ~ 2 мин 5 сек")]
    [InlineData(3600, " через ~ 1 ч")]
    [InlineData(3601, " через ~ 1 ч 1 сек")]
    [InlineData(3660, " через ~ 1 ч 1 мин")]
    [InlineData(3661, " через ~ 1 ч 1 мин 1 сек")]
    [InlineData(7200, " через ~ 2 ч")]
    public void FormatWaitTimeReturnsExpectedString(int totalSeconds, string expected)
    {
        var formatted = Invoke<string>("FormatWaitTime", [TimeSpan.FromSeconds(totalSeconds)]);

        Assert.Equal(expected, formatted);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/watch?v=9bZkp7q19f0", "9bZkp7q19f0")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/v/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData(
        "https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLrAXtmErZgOeiKm4sgNOknGvNjby9efdf",
        "dQw4w9WgXcQ"
    )]
    public void ExtractYouTubeVideoIdReturnsExpectedId(string url, string expectedId)
    {
        var extracted = Invoke<string?>("ExtractYouTubeVideoId", [url]);

        Assert.Equal(expectedId, extracted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("https://vimeo.com/12345")]
    public void ExtractYouTubeVideoIdInvalidInputReturnsNull(string? url)
    {
        var extracted = Invoke<string?>("ExtractYouTubeVideoId", [url]);

        Assert.Null(extracted);
    }

    [Theory]
    [InlineData(
        "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
        "https://www.youtube.com/watch?v=dQw4w9WgXcQ"
    )]
    [InlineData(
        "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC",
        "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC"
    )]
    [InlineData("http://example.com", "http://example.com")]
    public void NormalizeUrlWithSchemeReturnsSame(string input, string expected)
    {
        var normalized = Invoke<string>("NormalizeUrl", [input]);

        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(
        "www.youtube.com/watch?v=dQw4w9WgXcQ",
        "https://www.youtube.com/watch?v=dQw4w9WgXcQ"
    )]
    [InlineData("youtube.com/watch?v=dQw4w9WgXcQ", "https://youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("youtu.be/dQw4w9WgXcQ", "https://youtu.be/dQw4w9WgXcQ")]
    [InlineData(
        "open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC",
        "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC"
    )]
    public void NormalizeUrlWithoutSchemeAddsHttps(string input, string expected)
    {
        var normalized = Invoke<string>("NormalizeUrl", [input]);

        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("my search query", "my search query")]
    [InlineData("search query with space", "search query with space")]
    public void NormalizeUrlSearchTextReturnsSame(string input, string expected)
    {
        var normalized = Invoke<string>("NormalizeUrl", [input]);

        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("https://www.soundcloud.com/user/track", true)]
    [InlineData("https://snd.sc/abc", true)]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", false)]
    public void IsSoundCloudUrlReturnsExpected(string url, bool expected)
    {
        var isSoundCloud = Invoke<bool>("IsSoundCloudUrl", [url]);

        Assert.Equal(expected, isSoundCloud);
    }

    private static YouTubeVideoInfo Video(string id, string title) =>
        new(
            id,
            $"https://www.youtube.com/watch?v={id}",
            title,
            "Miku",
            TimeSpan.FromMinutes(3),
            "https://example.test/art.jpg"
        );

    private async Task<TimeSpan> InvokeAsync(
        string name,
        object?[] arguments,
        CancellationToken cancellationToken
    )
    {
        var method = typeof(SoundRequestCommandsService).GetMethod(
            name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;
        var lastArgument = method.GetParameters().Length - 1;

        if (method.GetParameters()[lastArgument].ParameterType == typeof(CancellationToken))
        {
            arguments = [.. arguments, cancellationToken];
        }

        return await (Task<TimeSpan>)method.Invoke(_commands, arguments)!;
    }

    private T Invoke<T>(string name, object?[] arguments)
    {
        var method = typeof(SoundRequestCommandsService).GetMethod(
            name,
            System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.NonPublic
        )!;

        return (T)method.Invoke(method.IsStatic ? null : _commands, arguments)!;
    }

    private const string SpotifyTestTrackId = "4uLU6hMCjMI75M1A2tKUQC";

    private const string SpotifyTokenJson = """{ "access_token": "token", "expires_in": 3600 }""";

    private const string SpotifyTrackJson = """
        {
          "name": "Never Gonna Give You Up",
          "duration_ms": 213000,
          "artists": [{ "name": "Rick Astley" }],
          "album": { "images": [{ "url": "https://img.test/cover.jpg", "width": 640 }] }
        }
        """;

    private static SpotifyConfiguration CreateSpotifyCredentials() =>
        new()
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            ApiBaseUrl = "https://api.spotify.test",
            AccountsBaseUrl = "https://accounts.spotify.test",
        };

    private static RecordingHttpMessageHandler CreateSpotifyHandler(
        HttpStatusCode trackStatus = HttpStatusCode.OK
    ) =>
        new(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal)
                ? RecordingHttpMessageHandler.Json(SpotifyTokenJson)
                : RecordingHttpMessageHandler.Json(
                    trackStatus == HttpStatusCode.OK ? SpotifyTrackJson : "{}",
                    trackStatus
                )
        );

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
            Duration = TimeSpan.FromMinutes(3),
        };

    private async Task StartPlayingAsync()
    {
        var queueItem = await _queue.AddToQueueAsync(Track("первый"), "viewer", DateTime.UtcNow);
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);
    }
}
