using System.Reflection;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Logging.Abstractions;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Регрессия исходного зависания: <c>UpdateManager</c> с <c>reentrant: false</c>
/// держит свой семафор, пока ждёт колбэк, а <c>State</c> синхронно ждёт тот же
/// семафор. Колбэк, который только кладёт обновление в очередь, развязывает
/// это ожидание; чтение состояния из воркера после возврата колбэка безопасно.
/// </summary>
/// <remarks>
/// Тест поднимает событие <c>OnUpdates</c> у настоящего <c>WTelegram.Client</c>
/// через reflection: сеть и секреты не нужны, сессия в памяти. Привязка к
/// приватному имени события проверяется на версии WTelegramClient 4.4.6.
/// </remarks>
public class WTelegramUpdateManagerRegressionTests
{
    [Fact]
    public async Task Обработка_Через_Очередь_Не_Блокирует_UpdateManager()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = new WTelegram.Client(
            what =>
                what switch
                {
                    "api_id" => "1",
                    "api_hash" => "0123456789abcdef0123456789abcdef",
                    _ => null,
                },
            new MemoryStream()
        );
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processed = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        global::WTelegram.UpdateManager? manager = null;
        var stateCount = -1;

        var queue = new TelegramUpdateQueue(
            async update =>
            {
                await release.Task;
                if (update is UpdateNewMessage)
                {
                    stateCount = manager!.State.Count;
                    processed.TrySetResult();
                }
            },
            NullLogger.Instance
        );
        queue.Start();

        manager = new global::WTelegram.UpdateManager(
            client,
            update => queue.EnqueueAsync(update),
            null,
            null,
            false
        )
        {
            Log = (_, _) => { },
        };

        var raise = RaiseOnUpdatesAsync(client, NewMessageUpdate());
        await raise.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.False(processed.Task.IsCompleted);

        release.TrySetResult();
        await processed.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.True(stateCount >= 0);

        Assert.True(await queue.WaitIdleAsync(TimeSpan.FromSeconds(5), TimeProvider.System, ct));
        await queue.StopAsync(ct);
    }

    private static Task RaiseOnUpdatesAsync(WTelegram.Client client, UpdatesBase updates)
    {
        var field = typeof(WTelegram.Client).GetField(
            "OnUpdates",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        Assert.NotNull(field);

        var handler = Assert.IsType<Func<UpdatesBase, Task>>(field.GetValue(client));
        return handler(updates);
    }

    private static Updates NewMessageUpdate() =>
        new()
        {
            updates =
            [
                new UpdateNewMessage
                {
                    pts = 1,
                    pts_count = 1,
                    message = new Message
                    {
                        id = 1,
                        date = DateTime.UtcNow,
                        peer_id = new PeerUser { user_id = 42 },
                        message = "тест",
                    },
                },
            ],
            users = new Dictionary<long, User>(),
            chats = new Dictionary<long, ChatBase>(),
            date = DateTime.UtcNow,
            seq = 0,
        };
}
