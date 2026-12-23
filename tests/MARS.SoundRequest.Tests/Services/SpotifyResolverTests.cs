using System.Net;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Spotify: распознавание ссылок, Client Credentials и отображение метаданных
/// трека. Звук в тестах не участвует — его играет YouTube.
/// </summary>
public sealed class SpotifyResolverTests
{
    private const string TrackId = "4uLU6hMCjMI75M1A2tKUQC";
    private const string TrackJson = """
        {
          "name": "Never Gonna Give You Up",
          "duration_ms": 213000,
          "artists": [{ "name": "Rick Astley" }],
          "album": {
            "images": [
              { "url": "https://img.test/small.jpg", "width": 64 },
              { "url": "https://img.test/large.jpg", "width": 640 }
            ]
          }
        }
        """;
    private const string TokenJson = """{ "access_token": "token-1", "expires_in": 3600 }""";

    [Theory]
    [InlineData($"https://open.spotify.com/track/{TrackId}")]
    [InlineData($"https://open.spotify.com/track/{TrackId}?si=0a1b2c3d")]
    [InlineData($"https://open.spotify.com/intl-ru/track/{TrackId}")]
    [InlineData($"http://open.spotify.com/track/{TrackId}/")]
    [InlineData($"spotify:track:{TrackId}")]
    public void ExtractsTrackIdFromTrackLinks(string value)
    {
        Assert.Equal(TrackId, SpotifyResolver.ExtractTrackId(value));
        Assert.True(SpotifyResolver.IsSpotifyUrl(value));
    }

    [Theory]
    [InlineData("https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX")]
    [InlineData("https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M")]
    [InlineData("https://open.spotify.com/artist/0gxyHStUsqpMadRV0Di1Qt")]
    [InlineData("spotify:album:1ATL5GLyefJaxhQzSPVrLX")]
    [InlineData("https://open.spotify.com/track/short")]
    public void DoesNotExtractTrackIdFromAlbumsPlaylistsOrInvalidIds(string value)
    {
        Assert.Null(SpotifyResolver.ExtractTrackId(value));
        Assert.True(SpotifyResolver.IsSpotifyUrl(value));
    }

    [Theory]
    [InlineData($"https://open.spotify.com/track/{TrackId}")]
    [InlineData($"https://open.spotify.com/intl-ru/track/{TrackId}")]
    [InlineData($"spotify:track:{TrackId}")]
    [InlineData("https://open.spotify.com/track/short")]
    public void RecognisesTrackLinksEvenWithInvalidId(string value)
    {
        Assert.True(SpotifyResolver.IsTrackLink(value));
    }

    [Theory]
    [InlineData("https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX")]
    [InlineData("https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M")]
    [InlineData("https://open.spotify.com/artist/0gxyHStUsqpMadRV0Di1Qt")]
    [InlineData("spotify:album:1ATL5GLyefJaxhQzSPVrLX")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    public void DoesNotTreatNonTrackLinksAsTrackLinks(string value)
    {
        Assert.False(SpotifyResolver.IsTrackLink(value));
    }

    [Theory]
    [InlineData("https://soundcloud.com/forss/flickermood")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("just a search query")]
    [InlineData("")]
    [InlineData(null)]
    public void IgnoresNonSpotifyValues(string? value)
    {
        Assert.False(SpotifyResolver.IsSpotifyUrl(value));
        Assert.Null(SpotifyResolver.ExtractTrackId(value));
    }

    [Fact]
    public async Task ResolveTrackMapsMetadataAndCachesToken()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal)
                ? RecordingHttpMessageHandler.Json(TokenJson)
                : RecordingHttpMessageHandler.Json(TrackJson)
        );
        var resolver = CreateResolver(handler, configured: true);

        var first = await resolver.ResolveTrackAsync(TrackId, cancellationToken);
        var second = await resolver.ResolveTrackAsync(TrackId, cancellationToken);

        Assert.NotNull(first);
        Assert.Equal(TrackId, first!.TrackId);
        Assert.Equal("Never Gonna Give You Up", first.TrackName);
        Assert.Equal(["Rick Astley"], first.Authors);
        Assert.Equal(TimeSpan.FromSeconds(213), first.Duration);
        Assert.Equal("https://img.test/large.jpg", first.ArtworkUrl?.ToString());
        Assert.NotNull(second);
        // Токен запрошен один раз: кеш живёт до истечения.
        Assert.Single(
            handler.Requests,
            request =>
                request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal)
        );
        var trackRequest = handler.Requests.First(request =>
            request.RequestUri!.AbsolutePath.StartsWith("/v1/tracks/", StringComparison.Ordinal)
        );
        Assert.Equal("Bearer token-1", trackRequest.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task ResolveTrackReturnsNullWhenTrackNotFound()
    {
        var handler = new RecordingHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal)
                ? RecordingHttpMessageHandler.Json(TokenJson)
                : RecordingHttpMessageHandler.Json("{}", HttpStatusCode.NotFound)
        );
        var resolver = CreateResolver(handler, configured: true);

        Assert.Null(
            await resolver.ResolveTrackAsync(TrackId, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task ResolveTrackReturnsNullWhenTokenIsRejected()
    {
        var handler = new RecordingHttpMessageHandler(_ =>
            RecordingHttpMessageHandler.Json("{}", HttpStatusCode.Unauthorized)
        );
        var resolver = CreateResolver(handler, configured: true);

        Assert.Null(
            await resolver.ResolveTrackAsync(TrackId, TestContext.Current.CancellationToken)
        );
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task RejectedAccessTokenIsDiscardedForNextRequest()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var trackRequests = 0;
        var handler = new RecordingHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal))
            {
                return RecordingHttpMessageHandler.Json(TokenJson);
            }

            trackRequests++;

            return trackRequests == 1
                ? RecordingHttpMessageHandler.Json("{}", HttpStatusCode.Unauthorized)
                : RecordingHttpMessageHandler.Json(TrackJson);
        });
        var resolver = CreateResolver(handler, configured: true);

        Assert.Null(await resolver.ResolveTrackAsync(TrackId, cancellationToken));
        var second = await resolver.ResolveTrackAsync(TrackId, cancellationToken);

        Assert.NotNull(second);
        Assert.Equal(
            2,
            handler.Requests.Count(request =>
                request.RequestUri!.AbsolutePath.EndsWith("/api/token", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void RejectsSpotifySubdomainsAndNestedTrackPaths()
    {
        Assert.False(SpotifyResolver.IsSpotifyUrl($"https://evil.spotify.com/track/{TrackId}"));
        Assert.Null(
            SpotifyResolver.ExtractTrackId(
                $"https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX/track/{TrackId}"
            )
        );
        Assert.False(
            SpotifyResolver.IsTrackLink(
                $"https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX/track/{TrackId}"
            )
        );
    }

    [Fact]
    public async Task ResolveTrackDoesNotCallHttpWithoutCredentials()
    {
        var handler = new RecordingHttpMessageHandler(_ =>
            throw new InvalidOperationException("HTTP не должен вызываться без ключей")
        );
        var resolver = CreateResolver(handler, configured: false);

        Assert.False(resolver.IsConfigured);
        Assert.Null(
            await resolver.ResolveTrackAsync(TrackId, TestContext.Current.CancellationToken)
        );
        Assert.Empty(handler.Requests);
    }

    private static SpotifyResolver CreateResolver(
        RecordingHttpMessageHandler handler,
        bool configured
    )
    {
        var configuration = new SpotifyConfiguration
        {
            ClientId = configured ? "client-id" : string.Empty,
            ClientSecret = configured ? "client-secret" : string.Empty,
            ApiBaseUrl = "https://api.spotify.test",
            AccountsBaseUrl = "https://accounts.spotify.test",
        };
        var client = new SpotifyApiClient(
            new HttpClient(handler),
            Options.Create(configuration),
            NullLogger<SpotifyApiClient>.Instance
        );

        return new SpotifyResolver(client);
    }
}
