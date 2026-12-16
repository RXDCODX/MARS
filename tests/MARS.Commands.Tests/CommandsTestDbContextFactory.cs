using MARS.Commands.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;

namespace MARS.Commands.Tests;

internal sealed class CommandsTestDbContextFactory
    : PostgresTestDbContextFactory<CommandsDbContext>;
