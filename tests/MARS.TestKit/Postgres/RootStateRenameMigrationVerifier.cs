using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace MARS.TestKit.Postgres;

/// <summary>
/// Результат проверки миграции переименования таблицы состояния.
/// </summary>
/// <param name="FreshMigrationWasNoOp">
/// На базе, где таблица уже носит новое имя, миграция ничего не меняет.
/// </param>
/// <param name="LegacyTableWasRenamed">Старая таблица переименована в новую.</param>
/// <param name="RowSurvivedRename">Данные старой таблицы остались на месте.</param>
/// <param name="RepeatedMigrationWasNoOp">
/// Повторный запуск той же миграции не падает и не меняет схему.
/// </param>
/// <param name="DownRestoredLegacyTable">Откат возвращает старое имя таблицы.</param>
public sealed record RootStateRenameVerification(
    bool FreshMigrationWasNoOp,
    bool LegacyTableWasRenamed,
    bool RowSurvivedRename,
    bool RepeatedMigrationWasNoOp,
    bool DownRestoredLegacyTable
);

/// <summary>
/// Проверяет миграцию, которая возвращает имя таблицы состояния, изменённое в
/// v0.0.3 задним числом в уже применённых миграциях.
///
/// База уже создана настоящими миграциями сервиса (см.
/// <see cref="PostgresTestDbContextFactory{TContext}"/>), поэтому здесь
/// воспроизводится ровно состояние существующего стенда: <c>__EFMigrationsHistory</c>
/// считает миграцию применённой, а физическая таблица всё ещё называется
/// <c>RootState</c>. SQL берётся из самой миграции, а не переписывается в тесте,
/// иначе тест проверял бы копию, а не то, что выполнится на стенде.
/// </summary>
public static class RootStateRenameMigrationVerifier
{
    private const string MigrationName = "RenameRootStateTables";
    private const string RowName = "root-state-rename-test";

    public static async Task<RootStateRenameVerification> VerifyAsync<TContext>(
        TContext context,
        string schema,
        string legacyTable,
        string currentTable,
        CancellationToken cancellationToken = default
    )
        where TContext : DbContext
    {
        var upSql = ReadSql(context, useUp: true);
        var downSql = ReadSql(context, useUp: false);

        var current = Quote(schema, currentTable);
        var legacy = Quote(schema, legacyTable);

        // Свежая база: таблица уже называется по-новому, миграция не должна её трогать.
        await context.Database.ExecuteSqlRawAsync(upSql, cancellationToken);
        var freshNoOp =
            await TableExistsAsync(context, current, cancellationToken)
            && !await TableExistsAsync(context, legacy, cancellationToken);

        // Существующая база: физически старое имя, хотя история миграций уже
        // считает InitialCreate применённой. Имена таблиц — константы теста,
        // поэтому DDL выполняется сырой командой: EF-анализатор справедливо
        // запрещает подставлять их в ExecuteSqlRaw.
        await ExecuteAsync(
            context,
            $"ALTER TABLE {current} RENAME TO \"{legacyTable}\"",
            cancellationToken
        );
        await ExecuteAsync(
            context,
            $"INSERT INTO {legacy} (\"Name\", \"Description\", \"TypeDescription\", \"Value\") "
                + $"VALUES ('{RowName}', 'description', 'type', 'value')",
            cancellationToken
        );

        await context.Database.ExecuteSqlRawAsync(upSql, cancellationToken);
        var renamed =
            await TableExistsAsync(context, current, cancellationToken)
            && !await TableExistsAsync(context, legacy, cancellationToken);
        var rowPreserved =
            await ScalarAsync(
                context,
                $"SELECT \"Value\" FROM {current} WHERE \"Name\" = '{RowName}'",
                cancellationToken
            ) == "value";

        // Повторный запуск должен быть no-op: обе таблицы одновременно не существуют.
        await context.Database.ExecuteSqlRawAsync(upSql, cancellationToken);
        var repeatedNoOp =
            await ScalarAsync(
                context,
                $"SELECT \"Value\" FROM {current} WHERE \"Name\" = '{RowName}'",
                cancellationToken
            ) == "value";

        await context.Database.ExecuteSqlRawAsync(downSql, cancellationToken);
        var downRestored =
            await TableExistsAsync(context, legacy, cancellationToken)
            && !await TableExistsAsync(context, current, cancellationToken);

        // Возвращаем базу в состояние после миграций: тест не должен оставлять
        // схему, на которую рассчитывают другие проверки в этом же классе.
        await context.Database.ExecuteSqlRawAsync(upSql, cancellationToken);

        return new RootStateRenameVerification(
            freshNoOp,
            renamed,
            rowPreserved,
            repeatedNoOp,
            downRestored
        );
    }

    private static string ReadSql(DbContext context, bool useUp)
    {
        var migrationType = context
            .GetService<IMigrationsAssembly>()
            .Migrations.Values.Single(type => type.Name == MigrationName);
        var migration = (Migration)Activator.CreateInstance(migrationType)!;
        var operations = useUp ? migration.UpOperations : migration.DownOperations;

        return operations.OfType<SqlOperation>().Single().Sql;
    }

    private static string Quote(string schema, string table) => $"{schema}.\"{table}\"";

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
        AddParameter(command, "table", qualifiedTable);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<string?> ScalarAsync(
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

        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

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

    private static void AddParameter(
        System.Data.Common.DbCommand command,
        string name,
        object value
    )
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
