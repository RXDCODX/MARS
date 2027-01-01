using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Api.Hubs;
using MARS.SoundRequest.Application.Mapping;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Tests.Hubs;

/// <summary>
/// Браузерный трек проходит через оба перевода состояния: домен → снимок
/// события/хаба и снимок → форма хаба.
/// </summary>
public class BrowserTrackHubMappingTests
{
    private static readonly BrowserTrackInfo Track = new()
    {
        Source = "youtube",
        Title = "Song",
        Artist = "Artist",
        Album = "Album",
        ArtworkUrl = "https://example.test/art.jpg",
        Url = "https://example.test/watch?v=1",
        DurationSeconds = 180.5,
        PositionSeconds = 12.25,
        ReportedAtUtc = "2026-03-15T10:30:00.0000000Z",
    };

    [Fact]
    public void Payload_mapper_includes_browser_track()
    {
        var payload = SoundRequestPayloadMapper.ToPayload(new PlayerState { BrowserTrack = Track });

        Assert.NotNull(payload.BrowserTrack);
        Assert.Equal("youtube", payload.BrowserTrack!.Source);
        Assert.Equal("Song", payload.BrowserTrack.Title);
        Assert.Equal("Artist", payload.BrowserTrack.Artist);
        Assert.Equal("Album", payload.BrowserTrack.Album);
        Assert.Equal("https://example.test/art.jpg", payload.BrowserTrack.ArtworkUrl);
        Assert.Equal("https://example.test/watch?v=1", payload.BrowserTrack.Url);
        Assert.Equal(180.5, payload.BrowserTrack.DurationSeconds);
        Assert.Equal(12.25, payload.BrowserTrack.PositionSeconds);
        Assert.Equal("2026-03-15T10:30:00.0000000Z", payload.BrowserTrack.ReportedAtUtc);
    }

    [Fact]
    public void Payload_mapper_keeps_missing_browser_track_null()
    {
        var payload = SoundRequestPayloadMapper.ToPayload(new PlayerState());

        Assert.Null(payload.BrowserTrack);
    }

    [Fact]
    public void Hub_mapper_includes_browser_track()
    {
        var hub = SoundRequestHubMapper.ToHubState(
            new PlayerStateSnapshot
            {
                BrowserTrack = new BrowserTrackSnapshot
                {
                    Source = "yandex-music",
                    Title = "Song",
                    Artist = "Artist",
                    Album = "Album",
                    ArtworkUrl = "https://example.test/art.jpg",
                    Url = "https://example.test/watch?v=1",
                    DurationSeconds = 180.5,
                    PositionSeconds = 12.25,
                    ReportedAtUtc = "2026-03-15T10:30:00.0000000Z",
                },
            }
        );

        Assert.NotNull(hub.BrowserTrack);
        Assert.Equal("yandex-music", hub.BrowserTrack!.Source);
        Assert.Equal("Song", hub.BrowserTrack.Title);
        Assert.Equal("Artist", hub.BrowserTrack.Artist);
        Assert.Equal("Album", hub.BrowserTrack.Album);
        Assert.Equal("https://example.test/art.jpg", hub.BrowserTrack.ArtworkUrl);
        Assert.Equal("https://example.test/watch?v=1", hub.BrowserTrack.Url);
        Assert.Equal(180.5, hub.BrowserTrack.DurationSeconds);
        Assert.Equal(12.25, hub.BrowserTrack.PositionSeconds);
        Assert.Equal("2026-03-15T10:30:00.0000000Z", hub.BrowserTrack.ReportedAtUtc);
    }

    [Fact]
    public void Hub_mapper_keeps_missing_browser_track_null()
    {
        var hub = SoundRequestHubMapper.ToHubState(new PlayerStateSnapshot());

        Assert.Null(hub.BrowserTrack);
    }

    [Fact]
    public void Hub_payload_serializes_browser_track_camel_case()
    {
        var hub = new PlayerStateHubDto
        {
            BrowserTrack = new BrowserTrackSnapshot
            {
                Source = "soundcloud",
                Title = "Song",
                PositionSeconds = 1,
                ReportedAtUtc = "2026-03-15T10:30:00.0000000Z",
            },
        };

        var json = JsonSerializer.Serialize(
            hub,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() },
            }
        );
        using var document = JsonDocument.Parse(json);
        var track = document.RootElement.GetProperty("browserTrack");

        Assert.Equal("soundcloud", track.GetProperty("source").GetString());
        Assert.Equal("Song", track.GetProperty("title").GetString());
        Assert.Equal(1, track.GetProperty("positionSeconds").GetDouble());
        Assert.Equal(
            "2026-03-15T10:30:00.0000000Z",
            track.GetProperty("reportedAtUtc").GetString()
        );
    }
}
