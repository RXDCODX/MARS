using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.SoundRequest.Application.Models;
using MARS.TestKit.Hosting;
using MARS.TestKit.Live;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MARS.SoundRequest.Integration.Tests;

/// <summary>
/// Заказ Spotify-трека в SoundRequest: настоящий хост, PostgreSQL/RabbitMQ,
/// медиакеш. Детерминированный тест заменяет заглушками на loopback HTTP-границу
/// Spotify Web API и MARS.YouTube (поиск и файл аудио), поэтому не зависит от
/// сети. Живой тест идёт в настоящие Spotify и MARS.YouTube с yt-dlp и
/// пропускается без SPOTIFY_CLIENT_ID/SPOTIFY_CLIENT_SECRET или без сети.
/// </summary>
public sealed class SpotifyPlaybackIntegrationTests
{
    private const string ApiKey = "integration-test-key";
    private const string SpotifyId = "4uLU6hMCjMI75M1A2tKUQC";
    private const string SpotifyUrl = $"https://open.spotify.com/track/{SpotifyId}";
    private const string ArtworkUrl = "https://i.scdn.co/image/spotify-test";

    private const string SpotifyTrackJson = """
        {
          "name": "Never Gonna Give You Up",
          "duration_ms": 212000,
          "artists": [{ "name": "Rick Astley" }],
          "album": { "images": [{ "url": "https://i.scdn.co/image/spotify-test", "width": 640 }] }
        }
        """;

    private const string YouTubeSearchJson = """
        [
          {
            "videoId": "aaaaaaaaaaa",
            "title": "Rick Astley - Never Gonna Give You Up",
            "author": "Rick Astley",
            "durationSeconds": 212,
            "thumbnailUrl": null,
            "url": "https://www.youtube.com/watch?v=aaaaaaaaaaa"
          }
        ]
        """;

    private const string YouTubeFormatsJson = """
        {
          "audio": [
            {
              "formatId": "140",
              "container": "m4a",
              "bitsPerSecond": 128000,
              "width": 0,
              "height": 0,
              "isAudioOnly": true,
              "hasAudio": true,
              "hasVideo": false
            }
          ],
          "video": [
            {
              "formatId": "137",
              "container": "mp4",
              "bitsPerSecond": 5000000,
              "width": 1920,
              "height": 1080,
              "isAudioOnly": false,
              "hasAudio": false,
              "hasVideo": true
            }
          ]
        }
        """;

    private const int StubAudioSizeBytes = 120_000;
    private const int StubVideoSizeBytes = 180_000;

    [Fact]
    public async Task QueuesSpotifyTrackAndCachesVideoFromYouTube()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var spotify = LoopbackHttpStub.Start(RespondSpotify);
        await using var youtube = LoopbackHttpStub.Start(CreateYouTubeResponder());

        await RunQueuedSpotifyTrackAsync(
            youtube.BaseAddress,
            spotify.BaseAddress,
            "integration-client",
            "integration-secret",
            ArtworkUrl,
            expectedMediaKind: "video",
            cancellationToken
        );
    }

    [Fact]
    public async Task LiveSpotifyTrackCachesMediaFromYouTube()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var clientId = Environment.GetEnvironmentVariable("SPOTIFY_CLIENT_ID")?.Trim();
        var clientSecret = Environment.GetEnvironmentVariable("SPOTIFY_CLIENT_SECRET")?.Trim();
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            Assert.Skip(
                "Spotify requires a Developer app: set SPOTIFY_CLIENT_ID and SPOTIFY_CLIENT_SECRET."
            );
        }

        var spotifyNetworkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://open.spotify.com/",
            cancellationToken
        );
        if (spotifyNetworkError is not null)
        {
            Assert.Skip($"Spotify network is unavailable: {spotifyNetworkError}");
        }

        var youtubeNetworkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://www.youtube.com/",
            cancellationToken
        );
        if (youtubeNetworkError is not null)
        {
            Assert.Skip($"YouTube network is unavailable: {youtubeNetworkError}");
        }

        var (binaryDirectory, binaryError) = await LiveDependencies.EnsureYtDlpBinaryAsync(
            cancellationToken
        );
        if (binaryDirectory is null)
        {
            Assert.Skip(binaryError ?? "yt-dlp binary is unavailable.");
        }

        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-soundrequest-spotify-youtube-" + Guid.NewGuid().ToString("N")
        );
        var youtubeWork = Path.Combine(root, "youtube-work");
        Directory.CreateDirectory(youtubeWork);

        try
        {
            await using var youtube = await ServiceHostScenario.StartAsync(
                "src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj",
                usesDatabase: false,
                connectionName: null,
                usesRabbitMq: false,
                extraArguments:
                [
                    $"--YouTube:BinaryDirectory={binaryDirectory}",
                    $"--YouTube:WorkDirectory={youtubeWork}",
                    "--YouTube:UpdateIntervalHours=24",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            await RunQueuedSpotifyTrackAsync(
                youtube.BaseAddress,
                spotifyStubBaseAddress: null,
                clientId!,
                clientSecret!,
                expectedArtworkUrl: null,
                expectedMediaKind: null,
                cancellationToken
            );
        }
        finally
        {
            TryDeleteDirectory(root);
        }
    }

    private static async Task RunQueuedSpotifyTrackAsync(
        Uri youtubeBaseAddress,
        Uri? spotifyStubBaseAddress,
        string clientId,
        string clientSecret,
        string? expectedArtworkUrl,
        string? expectedMediaKind,
        CancellationToken cancellationToken
    )
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-soundrequest-spotify-" + Guid.NewGuid().ToString("N")
        );
        var cacheWork = Path.Combine(root, "cache-work");
        Directory.CreateDirectory(cacheWork);

        List<string> spotifyArguments =
        [
            $"--Spotify:ClientId={clientId}",
            $"--Spotify:ClientSecret={clientSecret}",
        ];
        if (spotifyStubBaseAddress is not null)
        {
            spotifyArguments.Add($"--Spotify:ApiBaseUrl={spotifyStubBaseAddress}");
            spotifyArguments.Add($"--Spotify:AccountsBaseUrl={spotifyStubBaseAddress}");
        }

        try
        {
            await using var soundRequest = await ServiceHostScenario.StartAsync(
                "src/MARS.SoundRequest/MARS.SoundRequest.Host/MARS.SoundRequest.Host.csproj",
                usesDatabase: true,
                connectionName: "MediaDb",
                usesRabbitMq: true,
                extraArguments:
                [
                    $"--YouTube:BaseUrl={youtubeBaseAddress}",
                    "--YouTube:TimeoutMinutes=3",
                    $"--YouTubeCache:WorkDirectory={cacheWork}",
                    "--YouTubeCache:PersistentWindowTracks=1",
                    "--YouTubeCache:MemoryWindowTracks=1",
                    .. spotifyArguments,
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            Assert.True(await soundRequest.IsReadyAsync(cancellationToken));
            await ClearLegacySeedAsync(soundRequest, cancellationToken);

            await using var hub = BuildHubConnection(soundRequest.BaseAddress);
            await hub.StartAsync(cancellationToken);
            await hub.InvokeAsync(
                "FrontStateChange",
                new PlayerStateHubDto
                {
                    Id = Guid.NewGuid().ToString(),
                    State = PlayerStateStateEnum.Playing,
                    VideoState = PlayerStateVideoStateEnum.Video,
                    IsMuted = false,
                    Volume = 100f,
                    CurrentTrackProgress = "00:00:00",
                },
                cancellationToken
            );

            using var http = new HttpClient { BaseAddress = soundRequest.BaseAddress };
            using var addResponse = await http.PostAsync(
                $"api/SoundRequest/add-track?query={Uri.EscapeDataString(SpotifyUrl)}",
                content: null,
                cancellationToken
            );
            var addBody = await addResponse.Content.ReadAsStringAsync(cancellationToken);
            Assert.True(addResponse.IsSuccessStatusCode, addBody);
            Assert.Contains(
                "Добавлено",
                ReadStringProperty(addBody, "result") ?? string.Empty,
                StringComparison.Ordinal
            );

            JsonElement track;
            try
            {
                track = await WaitForCachedSpotifyTrackAsync(
                    http,
                    soundRequest.Host,
                    expectedMediaKind,
                    cancellationToken
                );
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(
                    $"{exception.Message}{Environment.NewLine}Host output:{Environment.NewLine}{soundRequest.Host.Output}",
                    exception
                );
            }

            var mediaUrl = ReadStringProperty(track, "mediaUrl");
            var mediaKind = ReadStringProperty(track, "mediaKind");
            var cacheStatus = ReadStringProperty(track, "cacheStatus");
            var artworkUrl = ReadStringProperty(track, "artworkUrl");
            var videoId = ReadStringProperty(track, "videoId");
            var url = ReadStringProperty(track, "url");
            var trackName = ReadStringProperty(track, "trackName");

            Assert.Equal("ready", cacheStatus);
            Assert.Contains(mediaKind, new[] { "audio", "video" });
            if (expectedMediaKind is not null)
            {
                Assert.Equal(expectedMediaKind, mediaKind);
            }
            Assert.Equal($"spotify:{SpotifyId}", videoId);
            Assert.Equal("Never Gonna Give You Up", trackName);
            if (expectedArtworkUrl is null)
            {
                Assert.False(string.IsNullOrWhiteSpace(artworkUrl));
            }
            else
            {
                Assert.Equal(expectedArtworkUrl, artworkUrl);
            }

            Assert.Contains("youtube.com", url, StringComparison.OrdinalIgnoreCase);
            Assert.False(string.IsNullOrWhiteSpace(mediaUrl));
            Assert.DoesNotContain("/cache/sp-", mediaUrl);
            Assert.Contains(
                mediaKind == "video" ? "/video." : "/audio.",
                mediaUrl,
                StringComparison.Ordinal
            );
            if (expectedMediaKind == "video")
            {
                Assert.Contains("/api/SoundRequest/cache/aaaaaaaaaaa/video.mp4", mediaUrl);
            }

            using var mediaResponse = await http.GetAsync(
                mediaUrl!.TrimStart('/'),
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );
            var bytes = await mediaResponse.Content.ReadAsByteArrayAsync(cancellationToken);

            Assert.True(
                mediaResponse.IsSuccessStatusCode,
                $"Cache HTTP {(int)mediaResponse.StatusCode}"
            );
            Assert.True(
                bytes.Length > 100_000,
                $"Cached {mediaKind} is too small: {bytes.Length}."
            );
        }
        finally
        {
            TryDeleteDirectory(root);
        }
    }

    private static LoopbackHttpStub.Response RespondSpotify(string method, string path)
    {
        if (method == "POST" && path == "/api/token")
        {
            return LoopbackHttpStub.Response.Json(
                """{ "access_token": "integration-token", "expires_in": 3600 }"""
            );
        }

        if (method == "GET" && path.StartsWith("/v1/tracks/", StringComparison.Ordinal))
        {
            return LoopbackHttpStub.Response.Json(SpotifyTrackJson);
        }

        return LoopbackHttpStub.Response.NotFound();
    }

    private static Func<string, string, LoopbackHttpStub.Response> CreateYouTubeResponder()
    {
        var fileRequests = 0;

        return (method, path) =>
        {
            if (method == "GET" && path == "/api/YouTube/search")
            {
                return LoopbackHttpStub.Response.Json(YouTubeSearchJson);
            }

            if (method == "GET" && path == "/api/YouTube/videos/aaaaaaaaaaa/formats")
            {
                return LoopbackHttpStub.Response.Json(YouTubeFormatsJson);
            }

            if (method == "GET" && path == "/api/YouTube/videos/aaaaaaaaaaa/file")
            {
                var isAudio = Interlocked.Increment(ref fileRequests) % 2 == 1;

                return new LoopbackHttpStub.Response(
                    200,
                    "OK",
                    isAudio ? "audio/mp4" : "video/mp4",
                    new byte[isAudio ? StubAudioSizeBytes : StubVideoSizeBytes]
                );
            }

            return LoopbackHttpStub.Response.NotFound();
        };
    }

    private static async Task ClearLegacySeedAsync(
        ServiceHostScenario scenario,
        CancellationToken cancellationToken
    )
    {
        await using var connection = new NpgsqlConnection(scenario.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM media.\"QueueItems\"; DELETE FROM media.\"Tracks\";";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static HubConnection BuildHubConnection(Uri baseAddress)
    {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(baseAddress, "hubs/soundrequest"))
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .Build();
    }

    private static async Task<JsonElement> WaitForCachedSpotifyTrackAsync(
        HttpClient http,
        HostProcess host,
        string? expectedMediaKind,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(300);
        var lastBody = string.Empty;

        while (DateTime.UtcNow < deadline)
        {
            using var response = await http.GetAsync("api/SoundRequest/queue", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            lastBody = body;

            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(body);
                var result = GetProperty(document.RootElement, "result");
                if (result is { ValueKind: JsonValueKind.Array } array)
                {
                    foreach (var item in array.EnumerateArray())
                    {
                        var track = GetProperty(item, "track");
                        if (
                            track is not { ValueKind: JsonValueKind.Object } trackElement
                            || !(
                                ReadStringProperty(trackElement, "videoId") ?? string.Empty
                            ).StartsWith("spotify:", StringComparison.Ordinal)
                        )
                        {
                            continue;
                        }

                        var cacheStatus = ReadStringProperty(trackElement, "cacheStatus");
                        if (cacheStatus == "failed")
                        {
                            throw new InvalidOperationException(
                                $"Spotify media cache failed. Queue: {lastBody}"
                            );
                        }

                        if (
                            cacheStatus == "ready"
                            && !string.IsNullOrWhiteSpace(
                                ReadStringProperty(trackElement, "mediaUrl")
                            )
                            && (
                                expectedMediaKind is null
                                || ReadStringProperty(trackElement, "mediaKind")
                                    == expectedMediaKind
                            )
                        )
                        {
                            return trackElement.Clone();
                        }
                    }
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        throw new TimeoutException(
            $"Spotify track was not cached within 300 seconds. Last queue: {lastBody}"
        );
    }

    private static string? ReadStringProperty(string json, string propertyName)
    {
        using var document = JsonDocument.Parse(json);

        return ReadStringProperty(document.RootElement, propertyName);
    }

    private static string? ReadStringProperty(JsonElement element, string propertyName)
    {
        var property = GetProperty(element, propertyName);

        return property is { ValueKind: JsonValueKind.String } ? property.Value.GetString() : null;
    }

    private static JsonElement? GetProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
