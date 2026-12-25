using MARS.SoundRequest.Api.Hubs;
using MARS.SoundRequest.Application.Mapping;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Поля медиа-кеша обязаны пережить два преобразования: домен → proto и
/// proto → форма хаба. Иначе браузер получил бы <c>cacheStatus=none</c> даже
/// после готовности видео.
/// </summary>
public class TrackMediaFieldsMappingTests
{
    [Fact]
    public void MediaFieldsSurviveDomainToHubMapping()
    {
        var track = new BaseTrackInfo
        {
            Id = Guid.NewGuid(),
            TrackName = "Начало",
            Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
            VideoId = "dQw4w9WgXcQ",
            MediaUrl = "/api/SoundRequest/cache/dQw4w9WgXcQ/video.mp4",
            MediaKind = "video",
            CacheStatus = "ready",
        };

        var payload = SoundRequestPayloadMapper.ToPayload(track);
        var dto = SoundRequestHubMapper.ToHubTrack(payload);

        Assert.NotNull(dto);
        Assert.Equal(track.MediaUrl, dto.MediaUrl);
        Assert.Equal(track.MediaKind, dto.MediaKind);
        Assert.Equal(track.CacheStatus, dto.CacheStatus);
    }

    [Fact]
    public void MissingMediaFieldsFallBackToNone()
    {
        var track = new BaseTrackInfo
        {
            TrackName = "Начало",
            Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
        };

        var payload = SoundRequestPayloadMapper.ToPayload(track);
        var dto = SoundRequestHubMapper.ToHubTrack(payload);

        Assert.NotNull(dto);
        Assert.Equal(string.Empty, dto.MediaUrl);
        Assert.Equal(string.Empty, dto.MediaKind);
        Assert.Equal("none", dto.CacheStatus);
    }

    /// <summary>
    /// Отсутствующий трек не должен превращаться в пустой <c>TrackInfo</c>:
    /// клиент рисует такой объект как трек без названия и с нулевой длительностью.
    /// </summary>
    [Fact]
    public void NullTrackStaysNull()
    {
        var payload = SoundRequestPayloadMapper.ToPayload(track: null);

        Assert.Null(payload);
    }

    /// <summary>
    /// Элемент очереди без связанного трека сохраняет <c>Track == null</c>.
    /// </summary>
    [Fact]
    public void QueueItemWithoutTrackKeepsTrackNull()
    {
        var queueItem = new QueueItem
        {
            Id = Guid.NewGuid(),
            TrackId = Guid.NewGuid(),
            Track = null,
            QueueOrder = 0,
            RequestedByTwitchId = "785975641",
        };

        var payload = SoundRequestPayloadMapper.ToPayload(queueItem);

        Assert.NotNull(payload);
        Assert.Null(payload.Track);
    }

    /// <summary>
    /// Состояние без текущего элемента не должно после маппинга в хаб получать
    /// пустой <c>CurrentQueueItem</c>.
    /// </summary>
    [Fact]
    public void MissingCurrentQueueItemStaysNullAfterStateMapping()
    {
        var state = new PlayerState();

        var payload = SoundRequestPayloadMapper.ToPayload(state);
        var hub = SoundRequestHubMapper.ToHubState(payload);

        Assert.Null(payload.CurrentQueueItem);
        Assert.Null(hub.CurrentQueueItem);
    }
}
