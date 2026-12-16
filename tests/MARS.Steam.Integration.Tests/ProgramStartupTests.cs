using MARS.Steam.Host;
using MARS.TestKit.Postgres;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Integration.Tests;

/// <summary>
/// Запуск хоста: <c>Program.Main</c> собирает приложение, применяет миграции и
/// поднимает Kestrel. Тест забирает собранный хост и останавливает его сам.
/// </summary>
/// <remarks>
/// База — пустая, из Testcontainers: хост применяет свои миграции так же, как в
/// production (история миграций в схеме <c>steam</c>). Порт эфемерный, сеть
/// наружу не нужна.
/// </remarks>
public sealed class ProgramStartupTests
{
    [Fact]
    public async Task MainStartsHostAndAppliesMigrations()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var databaseName = $"mars_test_steam_host_{Guid.NewGuid():N}";
        var connectionString = await MarsPostgres.CreateDatabaseAsync(
            databaseName,
            cancellationToken
        );

        var built = new TaskCompletionSource<WebApplication>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Program.ApplicationBuilt = application =>
        {
            application.Lifetime.ApplicationStarted.Register(() => started.TrySetResult());
            built.TrySetResult(application);
        };

        try
        {
            var run = Program.Main([
                "--urls=http://127.0.0.1:0",
                "--environment=Production",
                "--Grpc:HttpPort=0",
                "--Grpc:GrpcPort=0",
                $"--ConnectionStrings:SteamDb={connectionString}",
            ]);

            var first = await Task.WhenAny(built.Task, run)
                .WaitAsync(TimeSpan.FromSeconds(120), cancellationToken);

            if (first == run)
            {
                // Хост не собрался — отдаём исходную ошибку, а не таймаут.
                await run;
            }

            var app = await built.Task;

            var startOrExit = await Task.WhenAny(started.Task, run)
                .WaitAsync(TimeSpan.FromSeconds(120), cancellationToken);

            if (startOrExit == run)
            {
                // Хост завершился, не дойдя до ApplicationStarted: отдаём причину.
                await run;
            }

            app.Lifetime.StopApplication();

            await run.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);

            await using var context = new SteamVerificationContext(connectionString);
            Assert.True(await context.CanConnectAsync(cancellationToken));
            Assert.NotEmpty(context.AppliedMigrations());
        }
        finally
        {
            Program.ApplicationBuilt = null;
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }

    /// <summary>Чтение применённых миграций тем же контекстом сервиса.</summary>
    private sealed class SteamVerificationContext : IDisposable, IAsyncDisposable
    {
        private readonly Infrastructure.Postgres.Data.SteamDbContext _context;

        public SteamVerificationContext(string connectionString)
        {
            _context = new Infrastructure.Postgres.Data.SteamDbContext(
                new DbContextOptionsBuilder<Infrastructure.Postgres.Data.SteamDbContext>()
                    .UseNpgsql(
                        connectionString,
                        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "steam")
                    )
                    .Options
            );
        }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
            _context.Database.CanConnectAsync(cancellationToken);

        public IReadOnlyList<string> AppliedMigrations() =>
            _context.Database.GetAppliedMigrations().ToList();

        public void Dispose() => _context.Dispose();

        public ValueTask DisposeAsync() => _context.DisposeAsync();
    }
}
