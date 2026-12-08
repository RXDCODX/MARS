using TL;

namespace MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;

/// <summary>
/// Классификация ошибок вызова Telegram: только обрыв связи требует
/// переподключения. Бизнес-отказ RPC и отмена — обычный результат операции,
/// после которого транспорт остаётся живым.
/// </summary>
/// <remarks>
/// Ошибка на любом вызове раньше считалась признаком мёртвого транспорта:
/// клиент разрывался, и пересылка начинала заново. Для
/// <c>MESSAGE_DELETE_FORBIDDEN</c> или <c>CHANNEL_PRIVATE</c> это означало
/// повторную отправку уже доставленного медиа после переподключения.
/// </remarks>
internal static class TelegramTransportFailure
{
    /// <summary>Код RPC, которым Telegram сообщает о потере авторизации.</summary>
    private const int UnauthorizedCode = 401;

    internal static bool IsTransportFailure(Exception exception) =>
        exception switch
        {
            // Отмена — это выбор вызывающего, а не мёртвое соединение.
            OperationCanceledException => false,
            // RpcException наследует WTException, поэтому проверяется раньше.
            // 400/420 — бизнес-ответы на конкретный вызов, включая FLOOD_WAIT.
            RpcException rpcException => rpcException.Code == UnauthorizedCode,
            // Сюда попадают обрывы чтения/записи и «нет подключения» из
            // библиотеки; бизнес-ошибки приходят как RpcException выше.
            global::WTelegram.WTException => true,
            IOException => true,
            TimeoutException => true,
            ObjectDisposedException => true,
            System.Net.Sockets.SocketException => true,
            System.Net.Http.HttpRequestException => true,
            _ => false,
        };
}
