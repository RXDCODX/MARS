using MARS.Telegram.Infrastructure.MTProto.WTelegram;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Владение клиентом при входе: неудачная попытка не должна оставлять
/// недиспоузнутый <c>WTelegramClient</c> и хранилище сессии.
/// </summary>
public sealed class LoginAttemptTests
{
    [Fact]
    public async Task Неудачный_Вход_Освобождает_Клиента_И_Сессию()
    {
        var client = new FakeClient();
        var session = new FakeDisposable();

        var error = await Assert.ThrowsAsync<IOException>(() =>
            LoginAttempt.RunAsync(
                client,
                session,
                _ => Task.FromException(new IOException("прокси недоступен"))
            )
        );

        Assert.Equal("прокси недоступен", error.Message);
        Assert.True(client.Disposed);
        Assert.True(session.Disposed);
    }

    /// <summary>
    /// После успешного входа клиент принадлежит вызывающему коду: освобождать
    /// его здесь нельзя, иначе подключение пришло бы в сервис уже удалённым.
    /// </summary>
    [Fact]
    public async Task Удачный_Вход_Передаёт_Владение_Вызывающему()
    {
        var client = new FakeClient();
        var session = new FakeDisposable();

        var returned = await LoginAttempt.RunAsync(client, session, _ => Task.CompletedTask);

        Assert.Same(client, returned);
        Assert.False(client.Disposed);
        Assert.False(session.Disposed);
    }

    private sealed class FakeClient : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class FakeDisposable : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
