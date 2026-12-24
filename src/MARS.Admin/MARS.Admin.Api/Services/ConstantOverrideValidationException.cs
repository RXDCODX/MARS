namespace MARS.Admin.Api.Services;

/// <summary>
/// Ошибка валидации или бизнес-правила записи переопределения константы.
/// Транспорт переводит её в отказ без изменения базы.
/// </summary>
internal sealed class ConstantOverrideValidationException : Exception
{
    public ConstantOverrideValidationException(string message)
        : base(message) { }
}
