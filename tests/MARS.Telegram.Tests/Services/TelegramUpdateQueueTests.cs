using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Logging.Abstractions;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Очередь обновлений развязывает колбэк UpdateManager и обработчиков: колбэк
/// должен возвращаться сразу, иначе менеджер не отпускает свой семафор.
/// </summary>
public class TelegramUpdateQueueTests
{
    [Fact]
    public async Task Enqueue_Возвращается_Не_Дожидаясь_Обработчика()
    {
        var ct = TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var queue = new TelegramUpdateQueue(
            async _ =>
            {
                started.TrySetResult();
                await release.Task;
            },
            NullLogger.Instance
        );
        queue.Start();

        await queue.EnqueueAsync(Update(1)).WaitAsync(TimeSpan.FromSeconds(5), ct);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.False(release.Task.IsCompleted);

        release.TrySetResult();
        Assert.True(await queue.WaitIdleAsync(TimeSpan.FromSeconds(5), TimeProvider.System, ct));
        await queue.StopAsync(ct);
    }

    [Fact]
    public async Task Воркер_Сохраняет_Порядок_И_Переживает_Ошибку_Обработчика()
    {
        var ct = TestContext.Current.CancellationToken;
        var processed = new List<int>();
        var concurrent = 0;
        var maxConcurrent = 0;
        using var queue = new TelegramUpdateQueue(
            async update =>
            {
                var id = ((UpdateNewMessage)update).message.ID;
                var current = Interlocked.Increment(ref concurrent);
                maxConcurrent = Math.Max(maxConcurrent, current);

                try
                {
                    await Task.Yield();
                    if (id == 2)
                    {
                        throw new InvalidOperationException("сбой обработчика");
                    }

                    processed.Add(id);
                }
                finally
                {
                    Interlocked.Decrement(ref concurrent);
                }
            },
            NullLogger.Instance
        );
        queue.Start();

        for (var id = 1; id <= 4; id++)
        {
            await queue.EnqueueAsync(Update(id));
        }

        Assert.True(await queue.WaitIdleAsync(TimeSpan.FromSeconds(5), TimeProvider.System, ct));
        Assert.Equal([1, 3, 4], processed);
        Assert.Equal(1, maxConcurrent);
        await queue.StopAsync(ct);
    }

    [Fact]
    public async Task WaitIdle_Возвращает_False_Пока_Очередь_Не_Опустела()
    {
        var ct = TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var queue = new TelegramUpdateQueue(
            async _ =>
            {
                started.TrySetResult();
                await release.Task;
            },
            NullLogger.Instance
        );
        queue.Start();

        await queue.EnqueueAsync(Update(1));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);

        var idle = await queue.WaitIdleAsync(
            TimeSpan.FromMilliseconds(50),
            TimeProvider.System,
            ct
        );
        Assert.False(idle);

        release.TrySetResult();
        Assert.True(await queue.WaitIdleAsync(TimeSpan.FromSeconds(5), TimeProvider.System, ct));
        await queue.StopAsync(ct);
    }

    private static UpdateNewMessage Update(int id) => new() { message = new Message { id = id } };
}
