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
            MediaUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4",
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
        var payload = SoundRequestPayloadMapper.ToPayload(track: null);
        var dto = SoundRequestHubMapper.ToHubTrack(payload);

        Assert.NotNull(dto);
        Assert.Equal(string.Empty, dto.MediaUrl);
        Assert.Equal(string.Empty, dto.MediaKind);
        Assert.Equal("none", dto.CacheStatus);
    }
}
