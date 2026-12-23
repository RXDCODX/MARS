using System.Net;
using System.Net.Sockets;
using System.Text;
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
/// Заказ Spotify-трека в SoundRequest: настоящий хост, настоящий MARS.YouTube
/// (поиск и загрузка звука с YouTube), PostgreSQL/RabbitMQ.
///
/// Детерминированный тест подменяет HTTP-границу Spotify Web API локальной
/// заглушкой (секрет Client Credentials в обычный прогон не попадает); живой
/// тест идёт в настоящий Spotify и пропускается без SPOTIFY_CLIENT_ID и
/// SPOTIFY_CLIENT_SECRET или без сети.
/// </summary>
public sealed class SpotifyPlaybackIntegrationTests
{
    private const string ApiKey = "integration-test-key";
    private const string SpotifyId = "4uLU6hMCjMI75M1A2tKUQC";
    private const string SpotifyUrl = $"https://open.spotify.com/track/{SpotifyId}";
    private const string ArtworkUrl = "https://i.scdn.co/image/spotify-test";

    [Fact]
    public async Task QueuesSpotifyTrackAndCachesAudioFromYouTube()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var spotify = SpotifyStub.Start();

        await RunQueuedSpotifyTrackAsync(
            spotify.BaseAddress,
            "integration-client",
            "integration-secret",
            ArtworkUrl,
            cancellationToken
        );
    }

    [Fact]
    public async Task LiveSpotifyTrackCachesAudioFromYouTube()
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

        await RunQueuedSpotifyTrackAsync(
            spotifyStubBaseAddress: null,
            clientId!,
            clientSecret!,
            expectedArtworkUrl: null,
            cancellationToken
        );
    }

    private static async Task RunQueuedSpotifyTrackAsync(
        Uri? spotifyStubBaseAddress,
        string clientId,
        string clientSecret,
        string? expectedArtworkUrl,
        CancellationToken cancellationToken
    )
    {
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://www.youtube.com/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"YouTube network is unavailable: {networkError}");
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
            "mars-soundrequest-spotify-" + Guid.NewGuid().ToString("N")
        );
        var youtubeWork = Path.Combine(root, "youtube-work");
        var cacheWork = Path.Combine(root, "cache-work");
        Directory.CreateDirectory(youtubeWork);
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

            await using var soundRequest = await ServiceHostScenario.StartAsync(
                "src/MARS.SoundRequest/MARS.SoundRequest.Host/MARS.SoundRequest.Host.csproj",
                usesDatabase: true,
                connectionName: "MediaDb",
                usesRabbitMq: true,
                extraArguments:
                [
                    $"--YouTube:BaseUrl={youtube.BaseAddress}",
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
            Assert.Equal("audio", mediaKind);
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
            Assert.Contains("/api/SoundRequest/cache/sp-", mediaUrl);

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
            Assert.True(bytes.Length > 100_000, $"Cached audio is too small: {bytes.Length}.");
        }
        finally
        {
            TryDeleteDirectory(root);
        }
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

    /// <summary>
    /// Spotify Web API на loopback: выдача токена и метаданные трека. Граница
    /// секрета (Client Credentials) заменена заглушкой, клиент и парсинг настоящие.
    /// </summary>
    private sealed class SpotifyStub : IAsyncDisposable
    {
        private const string TrackJson = """
            {
              "name": "Never Gonna Give You Up",
              "duration_ms": 212000,
              "artists": [{ "name": "Rick Astley" }],
              "album": { "images": [{ "url": "https://i.scdn.co/image/spotify-test", "width": 640 }] }
            }
            """;

        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _acceptLoop;

        private SpotifyStub(TcpListener listener, Uri baseAddress)
        {
            _listener = listener;
            BaseAddress = baseAddress;
            _acceptLoop = AcceptLoopAsync(_cts.Token);
        }

        public Uri BaseAddress { get; }

        public static SpotifyStub Start()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            return new SpotifyStub(listener, new Uri($"http://127.0.0.1:{port}"));
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            _listener.Stop();

            try
            {
                await _acceptLoop;
            }
            catch (OperationCanceledException) { }

            _cts.Dispose();
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                _ = HandleAsync(client, cancellationToken);
            }
        }

        private static async Task HandleAsync(TcpClient client, CancellationToken cancellationToken)
        {
            using (client)
            {
                try
                {
                    var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                    var requestLine = await reader.ReadLineAsync(cancellationToken);
                    if (requestLine is null)
                    {
                        return;
                    }

                    string? header;
                    do
                    {
                        header = await reader.ReadLineAsync(cancellationToken);
                    } while (!string.IsNullOrEmpty(header));

                    var parts = requestLine.Split(' ');
                    var method = parts[0];
                    var path = parts.Length > 1 ? parts[1] : "/";
                    var (status, body) = Respond(method, path.Split('?')[0]);
                    var payload = Encoding.UTF8.GetBytes(body);
                    var head =
                        $"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";

                    await stream.WriteAsync(Encoding.ASCII.GetBytes(head), cancellationToken);
                    await stream.WriteAsync(payload, cancellationToken);
                }
                catch (IOException) { }
                catch (OperationCanceledException) { }
            }
        }

        private static (string Status, string Body) Respond(string method, string path)
        {
            if (method == "POST" && path == "/api/token")
            {
                return (
                    "200 OK",
                    """{ "access_token": "integration-token", "expires_in": 3600 }"""
                );
            }

            if (method == "GET" && path.StartsWith("/v1/tracks/", StringComparison.Ordinal))
            {
                return ("200 OK", TrackJson);
            }

            return ("404 Not Found", "{}");
        }
    }
}
