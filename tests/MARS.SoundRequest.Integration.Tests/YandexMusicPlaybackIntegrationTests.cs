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
/// Живая проверка Яндекс.Музыки в SoundRequest: настоящий хост, настоящий
/// MARS.YouTube с yt-dlp и плагином Яндекс.Музыки, PostgreSQL/RabbitMQ,
/// реальный кеш mp3-аудио и обложки.
/// </summary>
public sealed class YandexMusicPlaybackIntegrationTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";

    [Fact]
    public async Task QueuesYandexMusicTrackCachesAudioAndExposesArtwork()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://music.yandex.ru/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"Yandex Music network is unavailable: {networkError}");
        }

        var (binaryDirectory, binaryError) = await LiveDependencies.EnsureYtDlpBinaryAsync(
            cancellationToken
        );
        if (binaryDirectory is null)
        {
            Assert.Skip(binaryError ?? "yt-dlp binary is unavailable.");
        }

        var cookiesFile = LiveDependencies.GetLiveYtDlpCookiesFile();
        if (cookiesFile is null)
        {
            Assert.Skip(
                "Yandex Music requires a logged-in session: set MARS_LIVE_YTDLP_COOKIES_FILE to a Netscape cookies file with .yandex.ru Session_id."
            );
        }

        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-soundrequest-yandex-" + Guid.NewGuid().ToString("N")
        );
        var youtubeWork = Path.Combine(root, "youtube-work");
        var cacheWork = Path.Combine(root, "cache-work");
        Directory.CreateDirectory(youtubeWork);
        Directory.CreateDirectory(cacheWork);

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
                    $"--YouTube:CookiesFile={cookiesFile}",
                    "--YouTube:UpdateIntervalHours=24",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            var pluginError = await LiveDependencies.WaitForYandexMusicPluginAsync(
                binaryDirectory,
                cancellationToken
            );
            if (pluginError is not null)
            {
                Assert.Skip($"Yandex Music plugin is unavailable: {pluginError}");
            }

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
                $"api/SoundRequest/add-track?query={Uri.EscapeDataString(TrackUrl)}",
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
                track = await WaitForCachedYandexMusicTrackAsync(
                    http,
                    soundRequest.Host,
                    cancellationToken
                );
            }
            catch (Exception exception)
                when (exception is TimeoutException or InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"{exception.Message}{Environment.NewLine}Host output:{Environment.NewLine}{soundRequest.Host.Output}",
                    exception
                );
            }

            var mediaUrl = ReadStringProperty(track, "mediaUrl");
            var mediaKind = ReadStringProperty(track, "mediaKind");
            var cacheStatus = ReadStringProperty(track, "cacheStatus");
            var artworkUrl = ReadStringProperty(track, "artworkUrl");
            var videoId = ReadStringProperty(track, "videoId");

            Assert.Equal("ready", cacheStatus);
            Assert.Equal("audio", mediaKind);
            Assert.StartsWith("yandexmusic:", videoId);
            Assert.False(string.IsNullOrWhiteSpace(mediaUrl));
            Assert.Contains("/api/SoundRequest/cache/ym-", mediaUrl);
            Assert.EndsWith("/audio.mp3", mediaUrl);
            Assert.False(string.IsNullOrWhiteSpace(artworkUrl));
            Assert.Contains("yandex", artworkUrl, StringComparison.OrdinalIgnoreCase);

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
            Assert.Equal("audio/mpeg", mediaResponse.Content.Headers.ContentType?.MediaType);
            Assert.True(bytes.Length > 100_000, $"Cached audio is too small: {bytes.Length}.");
            Assert.False(IsMp4Container(bytes), "Cached Yandex Music audio is MP4, not MP3.");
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

    private static async Task<JsonElement> WaitForCachedYandexMusicTrackAsync(
        HttpClient http,
        HostProcess host,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(180);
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
                            ).StartsWith("yandexmusic:", StringComparison.Ordinal)
                        )
                        {
                            continue;
                        }

                        var cacheStatus = ReadStringProperty(trackElement, "cacheStatus");
                        if (cacheStatus == "failed")
                        {
                            throw new InvalidOperationException(
                                $"Yandex Music cache failed (likely smart_preview or invalid cookies). Queue: {lastBody}"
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
            $"Yandex Music track was not cached within 180 seconds. Last queue: {lastBody}"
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

    private static bool IsMp4Container(byte[] bytes) =>
        bytes.Length >= 12
        && bytes[4] == (byte)'f'
        && bytes[5] == (byte)'t'
        && bytes[6] == (byte)'y'
        && bytes[7] == (byte)'p';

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
