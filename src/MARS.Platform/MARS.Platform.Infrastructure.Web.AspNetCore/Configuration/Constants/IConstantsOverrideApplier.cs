namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Применение одного переопределения без перезапуска сервиса.
/// </summary>
public interface IConstantsOverrideApplier
{
    /// <param name="key">Ключ константы, UPPER_SNAKE.</param>
    /// <param name="value">Новое значение; для удаления не используется.</param>
    /// <param name="changeKind"><c>updated</c> или <c>deleted</c>.</param>
    void Apply(string key, string value, string changeKind);
}
