using MARS.Settings.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;

namespace MARS.Settings.Tests;

/// <summary>
/// Контекст Settings поверх живой PostgreSQL: своя база на тест и схема из
/// миграций, а не из модели.
/// </summary>
internal sealed class SettingsTestDbContextFactory
    : PostgresTestDbContextFactory<SettingsDbContext>;
