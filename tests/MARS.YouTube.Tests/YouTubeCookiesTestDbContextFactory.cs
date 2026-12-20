using MARS.TestKit.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Data;

namespace MARS.YouTube.Tests;

internal sealed class YouTubeCookiesTestDbContextFactory
    : PostgresTestDbContextFactory<YouTubeCookiesDbContext>;
