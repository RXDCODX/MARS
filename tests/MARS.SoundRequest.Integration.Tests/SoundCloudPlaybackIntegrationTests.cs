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
/// Живая проверка SoundCloud в SoundRequest: настоящий хост, настоящий
/// MARS.YouTube с yt-dlp, PostgreSQL/RabbitMQ, реальный кеш аудио и обложки.
/// </summary>
public sealed class SoundCloudPlaybackIntegrationTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://soundcloud.com/forss/flickermood";

    [Fact]
    public async Task QueuesSoundCloudTrackCachesAudioAndExposesArtwork()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://soundcloud.com/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"SoundCloud network is unavailable: {networkError}");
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
            "mars-soundrequest-soundcloud-" + Guid.NewGuid().ToString("N")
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
                track = await WaitForCachedSoundCloudTrackAsync(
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

            Assert.Equal("ready", cacheStatus);
            Assert.Equal("audio", mediaKind);
            Assert.StartsWith("soundcloud:", videoId);
            Assert.False(string.IsNullOrWhiteSpace(mediaUrl));
            Assert.Contains("/api/SoundRequest/cache/sc-", mediaUrl);
            Assert.EndsWith("/audio.m4a", mediaUrl);
            Assert.False(string.IsNullOrWhiteSpace(artworkUrl));
            Assert.Contains("sndcdn.com", artworkUrl, StringComparison.OrdinalIgnoreCase);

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
            Assert.Equal("audio/mp4", mediaResponse.Content.Headers.ContentType?.MediaType);
            Assert.True(bytes.Length > 100_000, $"Cached audio is too small: {bytes.Length}.");
            Assert.True(IsMp4Container(bytes), "Cached SoundCloud audio is not M4A.");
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
        // Миграции SoundRequest импортируют старую очередь YouTube; тест оставляет
        // только свой SoundCloud-трек, иначе окно кеша занято историческими
        // роликами и лезет за ними в сеть.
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

    private static async Task<JsonElement> WaitForCachedSoundCloudTrackAsync(
        HttpClient http,
        HostProcess host,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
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
                            track is { ValueKind: JsonValueKind.Object } trackElement
                            && ReadStringProperty(trackElement, "cacheStatus") == "ready"
                            && !string.IsNullOrWhiteSpace(
                                ReadStringProperty(trackElement, "mediaUrl")
                            )
                            && (
                                ReadStringProperty(trackElement, "videoId") ?? string.Empty
                            ).StartsWith("soundcloud:", StringComparison.Ordinal)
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
            $"SoundCloud track was not cached within 60 seconds. Last queue: {lastBody}"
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
