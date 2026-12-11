using System.Collections.Concurrent;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Цикл подключения к Telegram: повторы, ожидание кода, проба живости и реакция
/// на сбой операции. Один и тот же цикл обслуживает пользовательский клиент и
/// бота, поэтому проверяется на заглушке канала.
/// </summary>
public class TelegramConnectionOwnerTests
{
    private static TelegramConnectionOptions FastOptions() =>
        new()
        {
            InitialDelaySeconds = 1,
            MaxDelaySeconds = 1,
            ProbeIntervalSeconds = 0,
        };

    [Fact]
    public async Task Сетевой_Сбой_Повторяется_И_Подключение_Появляется()
    {
        var attempts = 0;
        var client = new StubChannelClient();
        var connection = Create(async _ =>
        {
            if (Interlocked.Increment(ref attempts) == 1)
            {
                throw new IOException("прокси недоступен");
            }

            return await Task.FromResult<IWTelegramChannelClient>(client);
        });
        connection.Start();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(15));

            var connected = await connection.WaitForClientAsync(timeout.Token);

            Assert.Same(client, connected);
            Assert.Equal(TelegramConnectionState.Connected, connection.State);
            Assert.True(Volatile.Read(ref attempts) >= 2);
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Ошибка_Авторизации_Ждёт_ReLogin_И_Не_Повторяется()
    {
        var attempts = 0;
        var approved = false;
        var connected = new StubChannelClient();
        var connection = Create(
            async _ =>
            {
                Interlocked.Increment(ref attempts);

                if (!approved)
                {
                    throw new InvalidOperationException("400 PHONE_CODE_INVALID");
                }

                return await Task.FromResult<IWTelegramChannelClient>(connected);
            },
            exception => exception.Message.Contains("PHONE_CODE_", StringComparison.Ordinal)
        );
        connection.Start();

        try
        {
            await WaitUntilAsync(
                () => connection.State == TelegramConnectionState.AwaitingAuth,
                "служба не перешла в ожидание кода"
            );

            var before = Volatile.Read(ref attempts);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            Assert.Equal(before, Volatile.Read(ref attempts));

            approved = true;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(15));

            await connection.ReconnectAsync(timeout.Token);

            Assert.Equal(TelegramConnectionState.Connected, connection.State);
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Проба_Замечает_Мёртвое_Подключение_И_Переподключает()
    {
        var attempts = 0;
        var client = new StubChannelClient
        {
            ProbeFailure = () => new IOException("транспорт умер"),
        };
        var options = FastOptions();
        options.ProbeIntervalSeconds = 1;
        var connection = Create(
            async _ =>
            {
                Interlocked.Increment(ref attempts);

                return await Task.FromResult<IWTelegramChannelClient>(client);
            },
            options: options
        );
        connection.Start();

        try
        {
            await WaitUntilAsync(
                () => Volatile.Read(ref attempts) >= 2,
                "после сбоя пробы не было повторного входа"
            );
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Сбой_Операции_Переподключает_Сразу()
    {
        var attempts = 0;
        var client = new StubChannelClient();
        var connection = Create(async _ =>
        {
            Interlocked.Increment(ref attempts);

            return await Task.FromResult<IWTelegramChannelClient>(client);
        });
        connection.Start();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await connection.WaitForClientAsync(timeout.Token);

            connection.NotifyOperationFailed(new IOException("отправка не прошла"));

            await WaitUntilAsync(
                () => Volatile.Read(ref attempts) >= 2,
                "сбой операции не привёл к повторному входу"
            );
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Событие_Сообщает_О_Разрыве_И_Новом_Подключении()
    {
        var states = new ConcurrentQueue<TelegramConnectionState>();
        var client = new StubChannelClient();
        var connection = Create(async _ => await Task.FromResult<IWTelegramChannelClient>(client));
        connection.StateChanged += (state, _) => states.Enqueue(state);
        connection.Start();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await connection.WaitForClientAsync(timeout.Token);

            connection.NotifyOperationFailed(new IOException("отправка не прошла"));

            await WaitUntilAsync(
                () =>
                    states.Contains(TelegramConnectionState.Disconnected)
                    && states.Count(state => state == TelegramConnectionState.Connected) >= 2,
                "подписчик не увидел разрыв и повторное подключение"
            );
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task GetClientAsync_Ждёт_Подключения()
    {
        var connection = Create(_ => throw new IOException("Telegram недоступен"));
        connection.Start();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromMilliseconds(300));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                connection.WaitForClientAsync(timeout.Token)
            );

            await WaitUntilAsync(
                () => connection.LastFailure is not null,
                "последняя ошибка подключения не сохранилась"
            );
            Assert.Contains(
                "недоступен",
                connection.LastFailure!.Message,
                StringComparison.Ordinal
            );
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    /// <summary>
    /// Необработанная ошибка внутри цикла (здесь — падение классификатора)
    /// раньше убивала фоновую задачу: состояние оставалось Connected, а
    /// <see cref="TelegramConnectionOwner{TClient}.WaitForClientAsync"/> висел вечно.
    /// Теперь клиент освобождается, состояние переходит в Disconnected, а
    /// ожидающие получают исключение вместо бесконечного ожидания.
    /// </summary>
    [Fact]
    public async Task Необработанная_Ошибка_Цикла_Не_Оставляет_Ожидающих_Навсегда()
    {
        var client = new StubChannelClient();
        var connection = Create(
            async _ => await Task.FromResult<IWTelegramChannelClient>(client),
            _ => throw new InvalidOperationException("сломанная классификация")
        );
        connection.Start();

        try
        {
            using var connected = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            connected.CancelAfter(TimeSpan.FromSeconds(15));
            await connection.WaitForClientAsync(connected.Token);

            connection.NotifyOperationFailed(new IOException("транспорт умер"));

            await WaitUntilAsync(
                () => client.Disposed,
                "клиент не освобождён после падения цикла подключения"
            );
            Assert.Equal(TelegramConnectionState.Disconnected, connection.State);

            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            waiting.CancelAfter(TimeSpan.FromSeconds(15));

            var error = await Assert.ThrowsAnyAsync<Exception>(() =>
                connection.WaitForClientAsync(waiting.Token)
            );

            Assert.IsNotType<OperationCanceledException>(error);
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Остановка_Освобождает_Клиента()
    {
        var client = new StubChannelClient();
        var connection = Create(async _ => await Task.FromResult<IWTelegramChannelClient>(client));
        connection.Start();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await connection.WaitForClientAsync(timeout.Token);

        await connection.StopAsync();

        Assert.True(client.Disposed);
    }

    /// <summary>
    /// Зависшая проба приравнивается к мёртвому транспорту: клиент библиотеки не
    /// принимает токен, и без предела по времени владелец считал бы живым
    /// подключение, которое не отвечает.
    /// </summary>
    [Fact]
    public async Task Зависшая_Проба_Переподключает_По_Пределу_Времени()
    {
        var attempts = 0;
        var client = new StubChannelClient { HangProbe = true };
        var options = FastOptions();
        options.ProbeIntervalSeconds = 1;
        options.ProbeTimeoutSeconds = 1;
        var connection = Create(
            async _ =>
            {
                Interlocked.Increment(ref attempts);

                return await Task.FromResult<IWTelegramChannelClient>(client);
            },
            options: options
        );
        connection.Start();

        try
        {
            await WaitUntilAsync(
                () => Volatile.Read(ref attempts) >= 2,
                "зависшая проба не привела к повторному входу"
            );
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    [Fact]
    public async Task Проба_Без_Предела_Времени_Не_Рвёт_Подключение()
    {
        var attempts = 0;
        var client = new StubChannelClient();
        var options = FastOptions();
        options.ProbeIntervalSeconds = 1;
        options.ProbeTimeoutSeconds = 0;
        var connection = Create(
            async _ =>
            {
                Interlocked.Increment(ref attempts);

                return await Task.FromResult<IWTelegramChannelClient>(client);
            },
            options: options
        );
        connection.Start();

        try
        {
            await Task.Delay(1500, TestContext.Current.CancellationToken);

            Assert.Equal(1, Volatile.Read(ref attempts));
            Assert.Equal(TelegramConnectionState.Connected, connection.State);
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    private static TelegramConnectionOwner<IWTelegramChannelClient> Create(
        Func<CancellationToken, Task<IWTelegramChannelClient>> login,
        Func<Exception, bool>? isAuthorizationError = null,
        TelegramConnectionOptions? options = null,
        Func<IWTelegramChannelClient, CancellationToken, Task>? probe = null
    ) =>
        new(
            NullLogger<TelegramConnectionOwner<IWTelegramChannelClient>>.Instance,
            Options.Create(options ?? FastOptions()),
            TimeProvider.System,
            login,
            isAuthorizationError ?? (_ => false),
            probe ?? ((client, _) => client.Updates_GetState())
        );

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);

        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"Не наступило условие за 20 секунд: {what}");
    }

    private sealed class StubChannelClient : IWTelegramChannelClient
    {
        private readonly TaskCompletionSource _hang = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public Func<Exception>? ProbeFailure { get; set; }
        public bool HangProbe { get; set; }
        public bool Disposed { get; private set; }

        public event Func<UpdatesBase, Task> OnUpdates
        {
            add { }
            remove { }
        }

        public bool IsAuthorized => true;

        public Task Updates_GetState() =>
            ProbeFailure is { } failure ? Task.FromException(failure())
            : HangProbe ? _hang.Task
            : Task.CompletedTask;

        public Task<Messages_Chats> Messages_GetAllChats() => throw new NotSupportedException();

        public Task<Messages_MessagesBase?> Messages_GetHistory(
            InputPeer peer,
            int offset_id,
            int add_offset,
            int limit
        ) => throw new NotSupportedException();

        public Task Messages_SendMedia(
            InputPeer peer,
            InputMedia media,
            string message,
            long random_id
        ) => throw new NotSupportedException();

        public Task<bool> Messages_MarkDialogUnread(
            InputDialogPeerBase peer,
            bool unread = false
        ) => throw new NotSupportedException();

        public Task Channels_DeleteMessages(InputChannelBase channel, int[] messageIds) =>
            throw new NotSupportedException();

        public Task SendAlbumAsync(InputPeer peer, ICollection<InputMedia> album, string caption) =>
            throw new NotSupportedException();

        public Task<InputFileBase> UploadFileAsync(Stream stream, string fileName) =>
            throw new NotSupportedException();

        public Task<string> DownloadFileAsync(Document document, Stream output) =>
            throw new NotSupportedException();

        public Task<Storage_FileType> DownloadFileAsync(
            Photo photo,
            Stream output,
            PhotoSize size
        ) => throw new NotSupportedException();

        public void Dispose() => Disposed = true;
    }
}
