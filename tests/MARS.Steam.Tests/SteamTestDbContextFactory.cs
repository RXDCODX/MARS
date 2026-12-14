using MARS.Steam.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;

namespace MARS.Steam.Tests;

internal sealed class SteamTestDbContextFactory : PostgresTestDbContextFactory<SteamDbContext>;
