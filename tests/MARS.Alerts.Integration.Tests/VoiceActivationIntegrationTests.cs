using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using LibGit2Sharp;
using MARS.MediaStorage.Infrastructure.Postgres.Data;
using MARS.MediaStorage.Models;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.TestKit.Hosting;
using MARS.TestKit.RabbitMq;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Сквозной путь голосовой активации: подтверждённый текст из
/// <c>POST /api/Alerts/speech/commits</c> проходит RabbitMQ, слушатель и
/// диспетчер Alerts и доходит до настоящего SignalR-клиента оверлея.
/// </summary>
/// <remarks>
/// Запущены настоящие host'ы MARS.Alerts и MARS.MediaStorage с PostgreSQL из
/// миграций и общим RabbitMQ. MARS.Twitch подменён на gRPC-границе
/// (<see cref="FakeTwitchControlHost"/>): живой Twitch требует OAuth-токена и
/// действия пользователя. Профиль стримера читается только из «базы» Twitch:
/// <c>EnsureUserByLogin</c> не вызывается, а при отсутствии строки диспетчер
/// подставляет резервные имя и цвет.
/// </remarks>
public sealed class VoiceActivationIntegrationTests
{
    private const string ApiKey = "integration-test-key";

    [Fact]
    public async Task SpeechCommitDispatchesVoiceActivatedAlertWithStoredStreamerProfileAndFallback()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var testRoot = Path.Combine(
            Path.GetTempPath(),
            "mars-voice-activation-" + Guid.NewGuid().ToString("N")
        );
        var webRoot = Path.Combine(testRoot, "wwwroot");
        var remote = Path.Combine(testRoot, "remote.git");
        Directory.CreateDirectory(webRoot);
        InitializeMediaRepository(webRoot, remote);

        try
        {
            await using var twitch = await FakeTwitchControlHost.StartAsync(cancellationToken);
            twitch.Service.StoredUser = new TwitchUser
            {
                TwitchId = TwitchConstants.ChannelId,
                UserLogin = TwitchConstants.Channel,
                DisplayName = "RX",
                ChatColor = "#123456",
            };

            await using var rabbitMq = await RabbitMqContainerScope.StartAsync(cancellationToken);
            await using var mediaStorage = await ServiceHostScenario.StartAsync(
                "src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj",
                usesDatabase: true,
                connectionName: "MediaStorageDb",
                usesRabbitMq: false,
                extraArguments:
                [
                    .. RabbitArguments(rabbitMq),
                    "--webroot=" + webRoot,
                    "--MediaGit:Enabled=false",
                    "--MediaGit:RepositoryUrl=" + remote,
                    "--MediaGit:Branch=master",
                    "--MediaGit:RemoteName=origin",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            await SeedAlertAsync(mediaStorage.ConnectionString!, cancellationToken);

            await using var alerts = await ServiceHostScenario.StartAsync(
                "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj",
                usesDatabase: true,
                connectionName: "AlertsDb",
                usesRabbitMq: false,
                extraArguments:
                [
                    .. RabbitArguments(rabbitMq),
                    $"--Grpc:Endpoints:TwitchCore={twitch.BaseAddress}",
                    $"--Grpc:Endpoints:MediaStorage={mediaStorage.GrpcBaseAddress}",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            var received = Channel.CreateUnbounded<JsonElement>();
            await using var overlay = new HubConnectionBuilder()
                .WithUrl(new Uri(alerts.BaseAddress, "hubs/overlay"))
                .Build();
            overlay.On<JsonElement>("Alert", payload => received.Writer.TryWrite(payload));
            await overlay.StartAsync(cancellationToken);

            using var http = new HttpClient { BaseAddress = alerts.BaseAddress };
            using var settingsResponse = await http.PutAsJsonAsync(
                "api/Alerts/voice-activation/settings",
                new
                {
                    globalCooldownSeconds = 0,
                    perAlertCooldownSeconds = 0,
                    transcriptWindowWords = 20,
                },
                cancellationToken
            );
            Assert.True(
                settingsResponse.IsSuccessStatusCode,
                await settingsResponse.Content.ReadAsStringAsync(cancellationToken)
            );

            // «звездопад» не встречается в триггерах legacy-сидов, иначе матчатся два алерта.
            var firstResponse = await http.PostAsJsonAsync(
                "api/Alerts/speech/commits",
                new { sessionId = "voice-session", text = "аяка звездопад" },
                cancellationToken
            );
            Assert.Equal(HttpStatusCode.Accepted, firstResponse.StatusCode);

            var firstAlert = await ReadAlertAsync(received.Reader, alerts.Host, cancellationToken);
            var firstText = firstAlert
                .GetProperty("media")
                .GetProperty("mediaInfo")
                .GetProperty("textInfo");
            Assert.Equal("RX: аяка звездопад", firstText.GetProperty("text").GetString());
            Assert.Equal("#123456", firstText.GetProperty("textColor").GetString());
            Assert.Equal("#123456", firstText.GetProperty("keyWordsColor").GetString());

            twitch.Service.StoredUser = null;
            var secondResponse = await http.PostAsJsonAsync(
                "api/Alerts/speech/commits",
                new { sessionId = "voice-session-fallback", text = "аяка" },
                cancellationToken
            );
            Assert.Equal(HttpStatusCode.Accepted, secondResponse.StatusCode);

            var secondAlert = await ReadAlertAsync(received.Reader, alerts.Host, cancellationToken);
            var secondText = secondAlert
                .GetProperty("media")
                .GetProperty("mediaInfo")
                .GetProperty("textInfo");
            Assert.Equal("rxdcodx: аяка", secondText.GetProperty("text").GetString());
            Assert.Equal("#FFFFFF", secondText.GetProperty("textColor").GetString());
            Assert.Equal("#FFFFFF", secondText.GetProperty("keyWordsColor").GetString());

            Assert.Equal(2, twitch.Service.StoredLookupRequests);
            Assert.Equal(0, twitch.Service.EnsureRequests);
        }
        finally
        {
            if (Directory.Exists(testRoot))
            {
                Directory.Delete(testRoot, recursive: true);
            }
        }
    }

    private static void InitializeMediaRepository(string webRoot, string remote)
    {
        Repository.Init(remote, isBare: true);
        Repository.Init(webRoot);
        using var repository = new Repository(webRoot);
        repository.Network.Remotes.Add("origin", remote);
    }

    private static string[] RabbitArguments(RabbitMqContainerScope rabbitMq) =>
        [
            $"--RabbitMq:Host={rabbitMq.Host}",
            $"--RabbitMq:Port={rabbitMq.Port}",
            $"--RabbitMq:UserName={rabbitMq.UserName}",
            $"--RabbitMq:Password={rabbitMq.Password}",
            "--RabbitMq:VirtualHost=/",
        ];

    private static async Task SeedAlertAsync(
        string connectionString,
        CancellationToken cancellationToken
    )
    {
        var options = new DbContextOptionsBuilder<MediaStorageDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var db = new MediaStorageDbContext(options);
        db.Alerts.Add(
            new MediaInfo
            {
                TextInfo = new MediaTextInfo
                {
                    TriggerWord = "аяка",
                    Text = "{user.name}: {user.text}",
                    TextColor = "{user.color}",
                    KeyWordsColor = "{user.color}",
                },
                FileInfo = new MediaFileInfo
                {
                    Type = MediaType.Audio,
                    FilePath = "memory/voice.mp3",
                    FileName = "voice",
                    Extension = ".mp3",
                },
                PositionInfo = new MediaPositionInfo(),
                MetaInfo = new MediaMetaInfo
                {
                    DisplayName = "Аяка",
                    IsEnabled = true,
                    IsVoiceActivationEnabled = true,
                    Priority = MediaAlertPriority.Normal,
                    Duration = 5,
                    Volume = 100,
                },
                StylesInfo = new MediaStylesInfo(),
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<JsonElement> ReadAlertAsync(
        ChannelReader<JsonElement> reader,
        HostProcess host,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await reader
                .ReadAsync(cancellationToken)
                .AsTask()
                .WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        }
        catch (TimeoutException)
        {
            var tail = string.Join(Environment.NewLine, host.Output.Split('\n').TakeLast(120));
            Assert.Fail(
                $"Оверлей не получил Alert за 30 с. Хвост лога хоста:{Environment.NewLine}{tail}"
            );
            throw;
        }
    }
}
