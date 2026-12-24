using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.TestKit.Postgres;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Host;
using MARS.YouTube.Infrastructure.Postgres.Data;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.YouTube.Integration.Tests;

/// <summary>
/// Настоящий ASP.NET host MARS.YouTube с реальным PostgreSQL и подменённой
/// границей процесса yt-dlp: контроллеры, auth, Data Protection и tmpfs-файлы
/// работают как в production, сеть наружу не нужна.
/// </summary>
internal sealed class ManagedCookiesHostFixture : IAsyncDisposable
{
    public const string ApiKey = "integration-test-key";

    private readonly WebApplication _application;
    private readonly string _databaseName;
    private readonly string _rootDirectory;

    private ManagedCookiesHostFixture(
        WebApplication application,
        string baseUrl,
        string databaseName,
        string rootDirectory,
        string connectionString,
        FakeYtDlpProcessExecutor executor,
        StubNotificationSender notificationSender
    )
    {
        _application = application;
        _databaseName = databaseName;
        _rootDirectory = rootDirectory;
        ConnectionString = connectionString;
        Executor = executor;
        NotificationSender = notificationSender;
        BaseUrl = baseUrl;
    }

    public string BaseUrl { get; }

    public string ConnectionString { get; }

    public FakeYtDlpProcessExecutor Executor { get; }

    public StubNotificationSender NotificationSender { get; }

    public string ActiveManagedCookiesFile =>
        Path.Combine(_rootDirectory, "cookies", "private", "active-cookies.txt");

    public static async Task<ManagedCookiesHostFixture> StartAsync(
        CancellationToken cancellationToken,
        int syncPermitLimit = 10000,
        int clientLogPermitLimit = 10000,
        int heartbeatPermitLimit = 10000,
        int verificationIntervalHours = 24,
        long[]? telegramChatIds = null
    )
    {
        var databaseName = "mars_test_youtube_cookies_" + Guid.NewGuid().ToString("N");
        var connectionString = await MarsPostgres.CreateDatabaseAsync(
            databaseName,
            cancellationToken
        );
        var rootDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-youtube-cookies-host-" + Guid.NewGuid().ToString("N")
        );
        var binaryDirectory = Path.Combine(rootDirectory, "yt-dlp");
        var workDirectory = Path.Combine(rootDirectory, "work");
        var cookiesDirectory = Path.Combine(rootDirectory, "cookies");
        var keysDirectory = Path.Combine(rootDirectory, "dataprotection");
        var envCookiesFile = Path.Combine(rootDirectory, "env-cookies.txt");

        Directory.CreateDirectory(binaryDirectory);
        Directory.CreateDirectory(workDirectory);
        Directory.CreateDirectory(cookiesDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(binaryDirectory, "current"),
            "fake-yt-dlp",
            cancellationToken
        );
        await File.WriteAllTextAsync(
            envCookiesFile,
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tenv-cookie-value",
            cancellationToken
        );

        var port = ReserveFreePort();
        var baseUrl = $"http://127.0.0.1:{port}";
        var executor = new FakeYtDlpProcessExecutor();
        var notificationSender = new StubNotificationSender();
        var arguments = new List<string>
        {
            $"--urls={baseUrl}",
            "--environment=Production",
            $"--ServiceAuth:ApiKey={ApiKey}",
            $"--ConnectionStrings:YouTubeCookiesDb={connectionString}",
            $"--YouTube:BinaryDirectory={binaryDirectory}",
            $"--YouTube:WorkDirectory={workDirectory}",
            $"--YouTube:CookiesDirectory={cookiesDirectory}",
            $"--YouTube:CookiesFile={envCookiesFile}",
            "--YouTube:YandexMusicPluginUrl=",
            "--YouTube:UpdateIntervalHours=24",
            "--YouTube:CookieProbeTimeoutSeconds=5",
            "--YouTube:CookieStorageRetrySeconds=1",
            "--YouTube:CookieStorageRefreshSeconds=1",
            $"--YouTube:CookieVerificationIntervalHours={verificationIntervalHours}",
            $"--DataProtection:KeysPath={keysDirectory}",
            "--RabbitMq:Host=",
            $"--CookieRateLimiting:SyncPermitLimit={syncPermitLimit}",
            $"--CookieRateLimiting:ClientLogPermitLimit={clientLogPermitLimit}",
            $"--CookieRateLimiting:HeartbeatPermitLimit={heartbeatPermitLimit}",
            "--CookieRateLimiting:WindowSeconds=60",
        };

        if (telegramChatIds is not null)
        {
            for (var index = 0; index < telegramChatIds.Length; index++)
            {
                arguments.Add($"--Telegram:LogChatIds:{index}={telegramChatIds[index]}");
            }
        }

        var app = Program.CreateApplication(
            [.. arguments],
            services =>
            {
                services.RemoveAll<IYtDlpProcessExecutor>();
                services.AddSingleton<IYtDlpProcessExecutor>(executor);
                services.RemoveAll<ICookieNotificationSender>();
                services.AddSingleton<ICookieNotificationSender>(notificationSender);
            }
        );

        try
        {
            await app.StartAsync(cancellationToken);

            var fixture = new ManagedCookiesHostFixture(
                app,
                baseUrl,
                databaseName,
                rootDirectory,
                connectionString,
                executor,
                notificationSender
            );
            await fixture.WaitForDatabaseAsync(cancellationToken);

            return fixture;
        }
        catch
        {
            await app.StopAsync(CancellationToken.None);
            await app.DisposeAsync();
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
            TryDeleteDirectory(rootDirectory);
            throw;
        }
    }

    public HttpClient CreateClient()
    {
        var client = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);

        return client;
    }

    public async Task<CookieManagementStatusDto> GetStatusAsync(
        HttpClient client,
        CancellationToken cancellationToken
    )
    {
        var envelope = await client.GetFromJsonAsync<OperationResult<CookieManagementStatusDto>>(
            "api/YouTube/cookies",
            JsonOptions,
            cancellationToken
        );

        Assert.NotNull(envelope);
        Assert.True(envelope!.Success);
        Assert.NotNull(envelope.Result);

        return envelope.Result!;
    }

    public async Task<CookieOperationResultDto> UploadAsync(
        HttpClient client,
        string provider,
        string cookies,
        CancellationToken cancellationToken
    )
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Encoding.UTF8.GetBytes(cookies));
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "cookies.txt");

        using var response = await client.PutAsync(
            $"api/YouTube/cookies/{provider}",
            form,
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);

        return ParseOperation(body);
    }

    public async Task<CookieOperationResultDto> DeleteAsync(
        HttpClient client,
        string provider,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.DeleteAsync(
            $"api/YouTube/cookies/{provider}",
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);

        return ParseOperation(body);
    }

    public async Task<CookieOperationResultDto> VerifyAsync(
        HttpClient client,
        string provider,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.PostAsync(
            $"api/YouTube/cookies/{provider}/verify",
            content: null,
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);

        return ParseOperation(body);
    }

    public async Task<IReadOnlyList<YouTubeCookieEntity>> LoadRowsAsync(
        CancellationToken cancellationToken
    )
    {
        await using var context = CreateContext();

        return await context.CookieJars.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserscriptRevisionEntity>> LoadUserscriptRevisionsAsync(
        CancellationToken cancellationToken
    )
    {
        await using var context = CreateContext();

        return await context
            .UserscriptRevisions.AsNoTracking()
            .OrderBy(item => item.Revision)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CookieEventEntity>> LoadEventsAsync(
        CancellationToken cancellationToken
    )
    {
        await using var context = CreateContext();

        return await context
            .CookieEvents.AsNoTracking()
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync(CancellationToken.None);
        await _application.DisposeAsync();
        await MarsPostgres.DropDatabaseAsync(_databaseName, CancellationToken.None);
        TryDeleteDirectory(_rootDirectory);
    }

    private async Task WaitForDatabaseAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        using var client = CreateClient();

        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var status = await GetStatusAsync(client, cancellationToken);

            if (status.DatabaseAvailable)
            {
                return;
            }

            await Task.Delay(200, cancellationToken);
        }

        throw new TimeoutException("MARS.YouTube не применил миграции cookies за 60 секунд.");
    }

    private static CookieOperationResultDto ParseOperation(string body)
    {
        var envelope = JsonSerializer.Deserialize<OperationResult<CookieOperationResultDto>>(
            body,
            JsonOptions
        );

        Assert.NotNull(envelope);
        Assert.NotNull(envelope!.Result);

        return envelope.Result!;
    }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private YouTubeCookiesDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<YouTubeCookiesDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new YouTubeCookiesDbContext(options);
    }

    private static int ReserveFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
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
        catch (IOException)
        {
            // Временный каталог: best effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Временный каталог: best effort.
        }
    }
}
