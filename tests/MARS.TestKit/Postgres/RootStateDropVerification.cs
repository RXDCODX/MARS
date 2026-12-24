namespace MARS.TestKit.Postgres;

/// <summary>
/// Результат проверки удаляющей миграции таблицы состояния.
/// </summary>
/// <param name="TableDropped">Up убрал таблицу.</param>
/// <param name="TableRestored">Down создал таблицу заново.</param>
public sealed record RootStateDropVerification(bool TableDropped, bool TableRestored);
