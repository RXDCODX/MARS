using System.Data;
using MARS.Commands.Domain.Enums;
using MARS.Commands.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MARS.Commands.Integration.Tests;

/// <summary>
/// Реальная PostgreSQL-миграция Commands и ledger: InteractionCorrelationId
/// переживает запись/чтение, а старые записи без корреляции остаются валидными.
/// </summary>
public sealed class CommandsPersistenceIntegrationTests : IAsyncDisposable
{
    private readonly CommandsIntegrationDbContextFactory _factory = new();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task InteractionCorrelationIdRoundTripsThroughRealMigrationsAndIsNullable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            // RowVersion в существующей схеме — bytea NOT NULL без DB default,
            // поэтому старые/новые строки вставляются SQL, а читаются через EF.
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO commands."CommandExecutions"
                    ("Id", "RequestId", "Platform", "CommandName", "CallerId", "ReplyTo",
                     "SourceMessageId", "InteractionCorrelationId", "IsAdmin", "InputHash",
                     "Status", "AcceptedAtUtc", "NeedsReview", "RowVersion")
                VALUES
                    ({Guid.NewGuid()}, {"request-with-correlation"}, {"Discord"}, {"help"},
                     {"42"}, {"42"}, {string.Empty}, {"corr-integration-1"}, {false}, {"hash"},
                     {(int)
                    CommandExecutionStatus.Accepted}, {DateTimeOffset.UtcNow}, {false}, {new byte[]
                {
                    1,
                }})
                """,
                cancellationToken
            );
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO commands."CommandExecutions"
                    ("Id", "RequestId", "Platform", "CommandName", "CallerId", "ReplyTo",
                     "SourceMessageId", "InteractionCorrelationId", "IsAdmin", "InputHash",
                     "Status", "AcceptedAtUtc", "NeedsReview", "RowVersion")
                VALUES
                    ({Guid.NewGuid()}, {"request-without-correlation"}, {"Discord"}, {"help"},
                     {"43"}, {"42"}, {string.Empty}, {null}, {false}, {"hash"},
                     {(int)
                    CommandExecutionStatus.Accepted}, {DateTimeOffset.UtcNow}, {false}, {new byte[]
                {
                    1,
                }})
                """,
                cancellationToken
            );
        }

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var withCorrelation = await db
                .CommandExecutions.AsNoTracking()
                .SingleAsync(
                    execution => execution.RequestId == "request-with-correlation",
                    cancellationToken
                );
            var withoutCorrelation = await db
                .CommandExecutions.AsNoTracking()
                .SingleAsync(
                    execution => execution.RequestId == "request-without-correlation",
                    cancellationToken
                );

            Assert.Equal("corr-integration-1", withCorrelation.InteractionCorrelationId);
            Assert.Null(withoutCorrelation.InteractionCorrelationId);

            var connection = db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT is_nullable, character_maximum_length FROM information_schema.columns "
                + "WHERE table_schema = 'commands' AND table_name = 'CommandExecutions' "
                + "AND column_name = 'InteractionCorrelationId'";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            Assert.True(await reader.ReadAsync(cancellationToken));
            Assert.Equal("YES", reader.GetString(0));
            Assert.Equal(128, reader.GetInt32(1));
        }
    }

    private sealed class CommandsIntegrationDbContextFactory
        : PostgresTestDbContextFactory<CommandsDbContext>;
}
