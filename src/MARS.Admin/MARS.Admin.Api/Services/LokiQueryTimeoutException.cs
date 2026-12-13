namespace MARS.Admin.Api.Services;

/// <summary>
/// Loki не ответил за отведённый таймаут. Отделён от отмены клиентом: дашборд
/// деградирует так же, но это повод для Warning, а не для Error в журнале.
/// </summary>
public sealed class LokiQueryTimeoutException : Exception
{
    public LokiQueryTimeoutException(string message, Exception innerException)
        : base(message, innerException) { }
}
