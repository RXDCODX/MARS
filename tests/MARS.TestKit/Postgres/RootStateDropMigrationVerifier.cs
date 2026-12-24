using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.TestKit.Postgres;

/// <summary>
/// Проверяет миграцию, которая удаляет таблицу состояния: Up убирает таблицу,
/// Down создаёт её заново.
///
/// База своя на тест, поэтому проверка не задевает другие тесты сервиса; после
/// себя она удаляет базу. Строка, вставленная до Up, в Down не возвращается:
/// Down умеет только воссоздать пустую таблицу, и это осознанное поведение
/// удаляющей миграции.
/// </summary>
public static class RootStateDropMigrationVerifier
{
    public static async Task<RootStateDropVerification> VerifyAsync<TContext>(
        Func<string, TContext> createContext,
        string schema,
        string table,
        string migrationFragment,
        CancellationToken cancellationToken = default
    )
        where TContext : DbContext
    {
        var databaseName = "mars_test_migration_" + Guid.NewGuid().ToString("N");
        var connectionString = await MarsPostgres.CreateDatabaseAsync(
            databaseName,
            cancellationToken
        );

        try
        {
            await using var context = createContext(connectionString);
            var migrations = context.Database.GetMigrations().ToList();
            var targetIndex = migrations.FindIndex(name =>
                name.Contains(migrationFragment, StringComparison.Ordinal)
            );

            if (targetIndex <= 0)
            {
                throw new InvalidOperationException($"Миграция {migrationFragment} не найдена.");
            }

            var previousMigration = migrations[targetIndex - 1];
            var migrator = context.Database.GetService<IMigrator>();
            var qualifiedTable = $"{schema}.\"{table}\"";

            await migrator.MigrateAsync(previousMigration, cancellationToken);
            await ExecuteAsync(
                context,
                $"INSERT INTO {qualifiedTable} (\"Name\",\"Value\",\"Description\",\"TypeDescription\") "
                    + "VALUES ('kept', '42', '', 'long')",
                cancellationToken
            );

            await migrator.MigrateAsync(null, cancellationToken);
            var dropped = !await TableExistsAsync(context, qualifiedTable, cancellationToken);

            await migrator.MigrateAsync(previousMigration, cancellationToken);
            var restored = await TableExistsAsync(context, qualifiedTable, cancellationToken);

            return new RootStateDropVerification(dropped, restored);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }

    private static async Task<bool> TableExistsAsync(
        DbContext context,
        string qualifiedTable,
        CancellationToken cancellationToken
    )
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT to_regclass(@table) IS NOT NULL";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "table";
        parameter.Value = qualifiedTable;
        command.Parameters.Add(parameter);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>
    /// DDL с именем таблицы нельзя передать через EF: анализатор справедливо
    /// считает интерполяцию в ExecuteSqlRaw потенциальной инъекцией. Имена здесь
    /// константы теста, поэтому используется сырая команда.
    /// </summary>
    private static async Task ExecuteAsync(
        DbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
