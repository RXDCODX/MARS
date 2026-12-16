using MARS.Tekken.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;

namespace MARS.Tekken.Tests;

internal sealed class TekkenTestDbContextFactory : PostgresTestDbContextFactory<TekkenDbContext>;
