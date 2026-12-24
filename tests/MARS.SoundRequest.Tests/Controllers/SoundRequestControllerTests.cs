using System.Net;
using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Api.Controllers;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.SoundCloud;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using MARS.SoundRequest.Infrastructure.Services.YandexMusic;
using MARS.SoundRequest.Infrastructure.Services.YouTube;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Controllers;

/// <summary>
/// Контроллер запросов звука поверх настоящей очереди в памяти.
///
/// Проверяется не только «метод вернул результат» (это делает обход
/// <c>ControllerActionTests</c>), а смысл ответов: пустой id, отсутствующий
/// элемент и пустой запрос обязаны давать внятную ошибку, а не 200 с «готово».
/// </summary>
public class SoundRequestControllerTests : IDisposable
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly MainPlayer _player;
    private readonly SoundRequestController _controller;
    private readonly Mock<IYouTubeApi> _youTubeApi = new();
    private readonly Mock<IYouTubeMediaCache> _youTubeCache = new();
    private bool _started;

    public SoundRequestControllerTests()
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

        var notifier = new Mock<SoundRequestNotifier>(new EventBroadcaster<SoundRequestEvent>());
        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
        _queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        _player = new MainPlayer(
            _stateManager,
            notifier.Object,
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance,
            _youTubeCache.Object
        );

        _youTubeCache
            .Setup(cache => cache.GetStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((YouTubeCacheInfo?)null);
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
                        "queued",
                        null
                    )
            );

        var service = new SoundRequestCommandsService(
            _youTubeApi.Object,
            _youTubeCache.Object,
            new SoundCloudResolver(
                new Mock<IYtDlpMediaApi>().Object,
                NullLogger<SoundCloudResolver>.Instance
            ),
            new YandexMusicResolver(
                new Mock<IYtDlpMediaApi>().Object,
                NullLogger<YandexMusicResolver>.Instance
            ),
            new SpotifyResolver(
                new SpotifyApiClient(
                    new HttpClient(),
                    Options.Create(new SpotifyConfiguration()),
                    NullLogger<SpotifyApiClient>.Instance
                )
            ),
            _queue,
            _factory,
            _player,
            _stateManager,
            notifier.Object,
            Options.Create(new SoundRequestConfiguration()),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<SoundRequestCommandsService>.Instance
        );

        _controller = new SoundRequestController(
            _player,
            service,
            _queue,
            new YouTubeCatalogService(
                _youTubeApi.Object,
                _youTubeCache.Object,
                NullLogger<YouTubeCatalogService>.Instance
            ),
            NullLogger<SoundRequestController>.Instance
        );
    }

    public void Dispose()
    {
        if (_started)
        {
            ((IHostedService)_player).StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        _stateManager.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task StateIsReturnedAsSuccessfulEnvelope()
    {
        await StartAsync();

        var result = Unwrap(_controller.GetPlayerState());

        Assert.True(result.Success);
        Assert.Equal(PlaybackState.Stopped, result.Result!.State);
    }

    [Fact]
    public async Task QueueIsReturnedAsSuccessfulEnvelope()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");

        var result = Unwrap(await _controller.GetQueue(TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Single(result.Result!);
    }

    [Fact]
    public async Task HistoryIsReturnedForRequestedCount()
    {
        await StartAsync();

        var result = Unwrap(await _controller.GetHistory(5, TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Empty(result.Result!);
    }

    [Fact]
    public async Task HistoryQueueItemsAreReturnedAsEnvelope()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.GetHistoryQueueItems(5, TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
        Assert.Empty(result.Result!);
    }

    [Fact]
    public async Task CurrentSongIsReturnedAsEnvelope()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.GetCurrentSong(TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyQueryIsRejectedWithReason(string query)
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.AddTrack(query, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("URL или название", result.ErrorMessage);
    }

    /// <summary>
    /// Префикс команды из чата срезается: без этого в очередь ушёл бы трек с
    /// именем «!sr», а зритель получил бы ошибку про несуществующую ссылку.
    /// </summary>
    [Fact]
    public async Task CommandPrefixIsTrimmedBeforeParsing()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.AddTrack("!sr", TestContext.Current.CancellationToken)
        );

        Assert.DoesNotContain("!sr", result.Result);
        Assert.Contains("Неверные параметры запроса", result.Result);
    }

    [Fact]
    public async Task UnknownQueueItemIsReportedAsMissing()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.DeleteFromQueue(Guid.NewGuid(), TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("не найден", result.ErrorMessage);
    }

    [Fact]
    public async Task EmptyQueueItemIdIsRejected()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.DeleteFromQueue(Guid.Empty, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("Некорректный идентификатор", result.ErrorMessage);
    }

    [Fact]
    public async Task QueuedItemIsRemoved()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");

        var result = Unwrap(
            await _controller.DeleteFromQueue(queueItem.Id, TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
        Assert.Empty(await _queue.GetQueueAsync());
    }

    [Fact]
    public async Task PlayingQueueItemNowRejectsEmptyId()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.PlayQueueItemNow(Guid.Empty, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("Некорректный идентификатор", result.ErrorMessage);
    }

    [Fact]
    public async Task PlayingQueueItemNowReportsUnknownItem()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.PlayQueueItemNow(
                Guid.NewGuid(),
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains("не найден", result.Result);
    }

    [Fact]
    public async Task ReorderWithoutRequestIsRejected()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.ReorderQueueItem(null, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Некорректный запрос", result.ErrorMessage);
    }

    [Fact]
    public async Task ReorderWithEmptyIdIsRejected()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.ReorderQueueItem(
                new SoundRequestController.QueueReorderRequest
                {
                    QueueItemId = Guid.Empty,
                    NewPosition = 1,
                },
                TestContext.Current.CancellationToken
            )
        );

        Assert.False(result.Success);
        Assert.Equal("Некорректный запрос", result.ErrorMessage);
    }

    [Fact]
    public async Task ReorderOfUnknownItemFailsWithMessage()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.ReorderQueueItem(
                new SoundRequestController.QueueReorderRequest
                {
                    QueueItemId = Guid.NewGuid(),
                    NewPosition = 0,
                },
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains("не найден", result.Result);
    }

    [Fact]
    public async Task ReorderMovesQueuedItem()
    {
        await StartAsync();
        var first = await AddToQueueAsync("трек-1");
        await AddToQueueAsync("трек-2");

        var result = Unwrap(
            await _controller.ReorderQueueItem(
                new SoundRequestController.QueueReorderRequest
                {
                    QueueItemId = first.Id,
                    NewPosition = 1,
                },
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains("Позиция обновлена", result.Result);
        var queue = await _queue.GetQueueAsync();
        Assert.Equal(1, queue.ToList().FindIndex(item => item.Id == first.Id));
    }

    [Fact]
    public async Task SearchReturnsVideosFromYouTubeApi()
    {
        await StartAsync();
        _youTubeApi
            .Setup(api => api.SearchVideosAsync("miku", 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new YouTubeVideoInfo(
                    "dQw4w9WgXcQ",
                    "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                    "Начало",
                    "Miku",
                    TimeSpan.FromMinutes(3),
                    "https://example.test/art.jpg"
                ),
            ]);

        var result = Unwrap(
            await _controller.Search("miku", 10, TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
        var track = Assert.Single(result.Result!);
        Assert.Equal("dQw4w9WgXcQ", track.VideoId);
        Assert.Equal("Начало", track.Title);
        Assert.Equal(180, track.DurationSeconds);
    }

    [Fact]
    public async Task SearchWithoutQueryIsRejectedWithoutCallingApi()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.Search("  ", 10, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("поисковый запрос", result.ErrorMessage);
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

    [Fact]
    public async Task SearchFailureIsReturnedAsFailedEnvelope()
    {
        await StartAsync();
        _youTubeApi
            .Setup(api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("youtube down"));

        var result = Unwrap(
            await _controller.Search("miku", 10, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Contains("Ошибка при поиске", result.ErrorMessage);
    }

    [Fact]
    public async Task UnknownCacheStatusIsReturnedAsNone()
    {
        await StartAsync();

        var result = Unwrap(
            await _controller.GetCacheStatus("dQw4w9WgXcQ", TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
        Assert.Equal("none", result.Result!.Status);
    }

    [Fact]
    public async Task KnownCacheStatusIsReturned()
    {
        await StartAsync();
        _youTubeCache
            .Setup(cache => cache.GetStatusAsync("dQw4w9WgXcQ", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeCacheInfo(
                    "dQw4w9WgXcQ",
                    "downloading",
                    string.Empty,
                    string.Empty,
                    "downloading",
                    "none",
                    null
                )
            );

        var result = Unwrap(
            await _controller.GetCacheStatus("dQw4w9WgXcQ", TestContext.Current.CancellationToken)
        );

        Assert.True(result.Success);
        Assert.Equal("downloading", result.Result!.Status);
        Assert.Equal("dQw4w9WgXcQ", result.Result.VideoId);
    }

    [Fact]
    public async Task DeleteFromQueueWhenCurrentItemIsReferencedByPlayerStateDeletesItem()
    {
        await StartAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        var currentItem = await AddToQueueAsync("Current");
        await _player.PlayAsync(currentItem, cancellationToken);

        var result = Unwrap(await _controller.DeleteFromQueue(currentItem.Id, cancellationToken));

        Assert.True(result.Success);
        var state = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Null(state.CurrentQueueItemId);
        Assert.Empty(await _queue.GetQueueAsync());

        await using var database = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.False(
            await database.QueueItems.AnyAsync(item => item.Id == currentItem.Id, cancellationToken)
        );
    }

    [Fact]
    public void GetPlayerStateWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(CreateFailingController().GetPlayerState());

        Assert.False(result.Success);
        Assert.Equal("Ошибка при получении состояния плеера", result.ErrorMessage);
    }

    [Fact]
    public async Task GetQueueWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController().GetQueue(TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при получении очереди", result.ErrorMessage);
    }

    [Fact]
    public async Task GetHistoryWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController().GetHistory(20, TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при получении истории", result.ErrorMessage);
    }

    [Fact]
    public async Task GetCurrentSongWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController().GetCurrentSong(TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при получении текущей песни", result.ErrorMessage);
    }

    [Fact]
    public async Task DeleteFromQueueWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController()
                .DeleteFromQueue(Guid.NewGuid(), TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при удалении элемента из очереди", result.ErrorMessage);
    }

    [Fact]
    public async Task AddTrackWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController()
                .AddTrack("track name", TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при добавлении трека в очередь", result.ErrorMessage);
    }

    [Fact]
    public async Task PlayQueueItemNowWhenDependenciesFailReturnsFailedEnvelope()
    {
        var result = Unwrap(
            await CreateFailingController()
                .PlayQueueItemNow(Guid.NewGuid(), TestContext.Current.CancellationToken)
        );

        Assert.False(result.Success);
        Assert.Equal("Ошибка при воспроизведении трека", result.ErrorMessage);
    }

    private static SoundRequestController CreateFailingController() =>
        new(null!, null!, null!, null!, NullLogger<SoundRequestController>.Instance);

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
        };

    private static OperationResult<T> Unwrap<T>(ActionResult<OperationResult<T>> action)
    {
        var ok = Assert.IsType<OkObjectResult>(action.Result);
        return Assert.IsType<OperationResult<T>>(ok.Value);
    }

    private static OperationResult Unwrap(ActionResult<OperationResult> action)
    {
        var ok = Assert.IsType<OkObjectResult>(action.Result);
        return Assert.IsType<OperationResult>(ok.Value);
    }

    private Task<QueueItem> AddToQueueAsync(string name) =>
        _queue.AddToQueueAsync(Track(name), "viewer", DateTime.UtcNow);

    private async Task StartAsync()
    {
        if (_started)
        {
            return;
        }

        await _stateManager.InitializeAsync();
        await ((IHostedService)_player).StartAsync(TestContext.Current.CancellationToken);
        _started = true;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("{}"),
                }
            );
    }
}
