using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Классификация ошибок вызова Telegram: только обрыв связи переподключает
/// клиента. Бизнес-отказ RPC (удаление запрещено, канал приватен) и отмена —
/// обычный результат операции, после которого транспорт остаётся живым.
/// </summary>
public sealed class TelegramTransportFailureTests
{
    [Fact]
    public void Транспортные_Ошибки_Считаются_Обрывом()
    {
        Assert.True(TelegramTransportFailure.IsTransportFailure(new IOException("обрыв")));
        Assert.True(TelegramTransportFailure.IsTransportFailure(new TimeoutException("таймаут")));
        Assert.True(
            TelegramTransportFailure.IsTransportFailure(new ObjectDisposedException("клиент"))
        );
        Assert.True(
            TelegramTransportFailure.IsTransportFailure(
                new System.Net.Sockets.SocketException(10054)
            )
        );
        Assert.True(
            TelegramTransportFailure.IsTransportFailure(new System.Net.Http.HttpRequestException())
        );
        Assert.True(
            TelegramTransportFailure.IsTransportFailure(new WTelegram.WTException("связь"))
        );
    }

    [Fact]
    public void Бизнес_Ошибки_Rpc_Не_Считаются_Обрывом()
    {
        Assert.False(
            TelegramTransportFailure.IsTransportFailure(
                new RpcException(403, "MESSAGE_DELETE_FORBIDDEN")
            )
        );
        Assert.False(
            TelegramTransportFailure.IsTransportFailure(new RpcException(400, "CHANNEL_PRIVATE"))
        );
        Assert.False(
            TelegramTransportFailure.IsTransportFailure(new RpcException(420, "FLOOD_WAIT_30"))
        );
    }

    /// <summary>
    /// Потерянная авторизация — не бизнес-отказ: без повторного входа клиент
    /// отвечает ошибкой на каждый вызов, поэтому его нужно пересоздать.
    /// </summary>
    [Fact]
    public void Ошибка_Авторизации_Rpc_Считается_Обрывом()
    {
        Assert.True(
            TelegramTransportFailure.IsTransportFailure(
                new RpcException(401, "AUTH_KEY_UNREGISTERED")
            )
        );
    }

    [Fact]
    public void Отмена_Не_Считается_Обрывом()
    {
        Assert.False(TelegramTransportFailure.IsTransportFailure(new OperationCanceledException()));
        Assert.False(TelegramTransportFailure.IsTransportFailure(new TaskCanceledException()));
    }

    [Fact]
    public void Неизвестная_Ошибка_Не_Считается_Обрывом()
    {
        Assert.False(
            TelegramTransportFailure.IsTransportFailure(
                new InvalidOperationException("ошибка в данных")
            )
        );
    }
}
