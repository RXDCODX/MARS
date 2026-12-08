namespace MARS.Telegram.Infrastructure.MTProto.WTelegram;

/// <summary>
/// Выполняет вход в клиент с передачей владения: на успехе клиент остаётся
/// вызывающему, на ошибке освобождается вместе с хранилищем сессии.
/// </summary>
/// <remarks>
/// <para>
/// <c>WTelegramClient</c> создаётся до входа, а вход ходит в сеть и падает.
/// Без этого освобождения каждая неудачная попытка оставляла живой клиент с
/// сокетом и реактором, а бесконечный цикл повторов делал утечку постоянной.
/// </para>
/// <para>
/// Клиент освобождается первым: он владеет потоком сессии и освобождает его
/// сам, поэтому повторное освобождение хранилища безопасно.
/// </para>
/// </remarks>
internal static class LoginAttempt
{
    internal static async Task<TClient> RunAsync<TClient>(
        TClient client,
        IDisposable session,
        Func<TClient, Task> login
    )
        where TClient : IDisposable
    {
        try
        {
            await login(client);

            return client;
        }
        catch
        {
            try
            {
                client.Dispose();
            }
            finally
            {
                session.Dispose();
            }

            throw;
        }
    }
}
