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
