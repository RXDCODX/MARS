using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Фасад бота: переживает переподключение, повторяет только отправку и не
/// закрывает общий клиент.
/// </summary>
/// <remarks>
/// Здесь проверяется ровно то, чего не хватило в проде: после обрыва транспорта
/// отправка должна уйти на новом клиенте, а не падать на мёртвом экземпляре до
/// перезапуска службы.
/// </remarks>
public class WTelegramBotConnectionTests
{
    [Fact]
    public async Task Транспортный_Сбой_Отправки_Повторяется_На_Новом_Клиенте()
    {
        var failed = new StubBotClient { FailFirstSend = true };
        var replacement = new StubBotClient();
        var logins = 0;
        var owner = await ConnectOwnerAsync(() =>
            Interlocked.Increment(ref logins) == 1 ? failed : replacement
        );
        var connection = CreateConnection(owner);
        var failedAttempts = 0;
        var replacementAttempts = 0;
        var failedDisposed = false;

        try
        {
            await connection.SendTextAsync(
                new InputPeerUser(1, 0),
                "текст",
                null,
                TestContext.Current.CancellationToken
            );

            failedAttempts = failed.SendAttempts;
            replacementAttempts = replacement.SendAttempts;
            failedDisposed = failed.Disposed;
        }
        finally
        {
            await owner.StopAsync();
        }

        Assert.Equal(1, failedAttempts);
        Assert.Equal(1, replacementAttempts);
        Assert.True(failedDisposed, "мёртвый клиент должен быть освобождён циклом");
    }

    [Fact]
    public async Task Бизнес_Отказ_Не_Повторяется_И_Не_Рвёт_Подключение()
    {
        var client = new StubBotClient { SendFailure = new RpcException(400, "CHANNEL_PRIVATE") };
        var owner = await ConnectOwnerAsync(client);
        var connection = CreateConnection(owner);
        var attemptsAfterSend = 0;
        var disposedBySend = false;

        try
        {
            await Assert.ThrowsAsync<RpcException>(() =>
                connection.SendTextAsync(
                    new InputPeerUser(1, 0),
                    "текст",
                    null,
                    TestContext.Current.CancellationToken
                )
            );

            attemptsAfterSend = client.SendAttempts;
            disposedBySend = client.Disposed;
        }
        finally
        {
            await owner.StopAsync();
        }

        Assert.Equal(1, attemptsAfterSend);
        Assert.False(disposedBySend, "бизнес-отказ не должен переподключать клиента");
    }

    [Fact]
    public async Task Зависшая_Отправка_Прерывается_По_Таймауту_Без_Повтора()
    {
        var client = new StubBotClient { HangSend = true };
        var options = FastOptions();
        options.CallTimeoutSeconds = 1;
        var owner = await ConnectOwnerAsync(client, options);
        var connection = CreateConnection(owner, options);
        var attemptsAfterSend = 0;

        try
        {
            await Assert.ThrowsAsync<TimeoutException>(() =>
                connection.SendTextAsync(
                    new InputPeerUser(1, 0),
                    "текст",
                    null,
                    TestContext.Current.CancellationToken
                )
            );

            attemptsAfterSend = client.SendAttempts;
        }
        finally
        {
            await owner.StopAsync();
        }

        // У таймаута результат неизвестен: повтор мог бы отправить сообщение дважды.
        Assert.Equal(1, attemptsAfterSend);
    }

    [Fact]
    public async Task Dispose_Не_Закрывает_Общий_Клиент()
    {
        var client = new StubBotClient();
        var owner = await ConnectOwnerAsync(client);
        var connection = CreateConnection(owner);
        var token = TestContext.Current.CancellationToken;

        try
        {
            // Заодно проверяется, что и остальные вызовы идут в текущий клиент и
            // не пытаются повторяться: повтор — только у отправок.
            using var document = new MemoryStream();

            await connection.ForwardAsync(
                new InputPeerUser(1, 0),
                10,
                new InputPeerUser(2, 0),
                token
            );
            await connection.SendReactionAsync(new InputPeerUser(1, 0), 10, "🔥", token);
            await connection.DownloadFileAsync(new Document { id = 1 }, document, token);
            await connection.DownloadFileAsync(
                new Photo { id = 2 },
                document,
                new PhotoSize { type = "y", size = 10 },
                token
            );
            await connection.UploadFileAsync(document, "file");
            await connection.SendMediaAsync(
                new InputPeerUser(1, 0),
                null!,
                "подпись",
                null,
                0,
                token
            );
            await connection.ResolveChannelAsync(1, token);
            await connection.GetUserAsync(1, token);
            await connection.DownloadProfilePhotoAsync(1, token);
            await connection.GetChannelParticipantsAsync(new InputPeerChannel(1, 0), token);

            Assert.Equal(10, client.Calls);

            connection.Dispose();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));

            var stillConnected = await owner.WaitForClientAsync(timeout.Token);

            Assert.Same(client, stillConnected);
            Assert.False(client.Disposed);
        }
        finally
        {
            await owner.StopAsync();
        }
    }

    [Fact]
    public async Task Ответ_И_Удаление_Передаются_В_Клиент()
    {
        var client = new StubBotClient();
        var owner = await ConnectOwnerAsync(client);
        var connection = CreateConnection(owner);
        var peer = new InputPeerUser(7, 0);

        try
        {
            await connection.SendReplyTextAsync(
                peer,
                "ответ",
                42,
                null,
                TestContext.Current.CancellationToken
            );
            await connection.DeleteMessagesAsync(
                peer,
                [41, 42],
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            await owner.StopAsync();
        }

        Assert.Equal(peer, client.LastReply?.Peer);
        Assert.Equal("ответ", client.LastReply?.Text);
        Assert.Equal(42, client.LastReply?.ReplyTo);
        Assert.Equal(peer, client.LastDelete?.Peer);
        Assert.Equal(new[] { 41, 42 }, client.LastDelete?.Ids);
    }

    [Fact]
    public async Task Транспортный_Сбой_Ответа_Повторяется_На_Новом_Клиенте()
    {
        var failed = new StubBotClient { FailFirstReply = true };
        var replacement = new StubBotClient();
        var logins = 0;
        var owner = await ConnectOwnerAsync(() =>
            Interlocked.Increment(ref logins) == 1 ? failed : replacement
        );
        var connection = CreateConnection(owner);

        try
        {
            await connection.SendReplyTextAsync(
                new InputPeerUser(1, 0),
                "ответ",
                42,
                null,
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            await owner.StopAsync();
        }

        Assert.Equal(1, failed.ReplyAttempts);
        Assert.Equal(1, replacement.ReplyAttempts);
    }

    private static TelegramConnectionOptions FastOptions() =>
        new()
        {
            InitialDelaySeconds = 1,
            MaxDelaySeconds = 1,
            ProbeIntervalSeconds = 0,
            CallTimeoutSeconds = 5,
            MediaCallTimeoutSeconds = 5,
        };

    private static async Task<TelegramConnectionOwner<IWTelegramBotClient>> ConnectOwnerAsync(
        IWTelegramBotClient client,
        TelegramConnectionOptions? options = null
    ) => await ConnectOwnerAsync(() => client, options);

    private static async Task<TelegramConnectionOwner<IWTelegramBotClient>> ConnectOwnerAsync(
        Func<IWTelegramBotClient> createClient,
        TelegramConnectionOptions? options = null
    )
    {
        var owner = new TelegramConnectionOwner<IWTelegramBotClient>(
            NullLogger<TelegramConnectionOwner<IWTelegramBotClient>>.Instance,
            Options.Create(options ?? FastOptions()),
            TimeProvider.System,
            _ => Task.FromResult(createClient()),
            _ => false,
            (candidate, _) => candidate.Updates_GetState()
        );
        owner.Start();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await owner.WaitForClientAsync(timeout.Token);

        return owner;
    }

    private static WTelegramBotConnection CreateConnection(
        TelegramConnectionOwner<IWTelegramBotClient> owner,
        TelegramConnectionOptions? options = null
    ) =>
        new(
            owner,
            Options.Create(options ?? FastOptions()),
            NullLogger<WTelegramBotConnection>.Instance
        );

    private sealed class StubBotClient : IWTelegramBotClient
    {
        private int _sendAttempts;
        private int _replyAttempts;
        private int _calls;
        private bool _failed;
        private bool _replyFailed;

        public bool FailFirstSend { get; set; }

        public bool FailFirstReply { get; set; }

        public Exception? SendFailure { get; set; }

        public bool HangSend { get; set; }

        public bool Disposed { get; private set; }

        public int SendAttempts => Volatile.Read(ref _sendAttempts);

        public int ReplyAttempts => Volatile.Read(ref _replyAttempts);

        public (InputPeer Peer, string Text, int ReplyTo)? LastReply { get; private set; }

        public (InputPeer Peer, IReadOnlyList<int> Ids)? LastDelete { get; private set; }

        public int Calls => Volatile.Read(ref _calls);

        public Task Updates_GetState() => Task.CompletedTask;

        public async Task SendTextAsync(
            InputPeer peer,
            string text,
            MessageEntity[]? entities,
            CancellationToken cancellationToken = default
        )
        {
            Interlocked.Increment(ref _sendAttempts);

            if (HangSend)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);

                return;
            }

            if (!_failed && FailFirstSend)
            {
                _failed = true;

                throw new IOException("Unable to read data from the transport connection");
            }

            if (SendFailure is { } failure)
            {
                throw failure;
            }
        }

        public Task DownloadFileAsync(
            Document document,
            Stream output,
            CancellationToken cancellationToken = default
        ) => Counted();

        public Task<Storage_FileType> DownloadFileAsync(
            Photo photo,
            Stream output,
            PhotoSize size,
            CancellationToken cancellationToken = default
        ) => Counted(Storage_FileType.jpeg);

        public Task SendReplyTextAsync(
            InputPeer peer,
            string text,
            int replyToMessageId,
            MessageEntity[]? entities = null,
            CancellationToken cancellationToken = default
        )
        {
            Interlocked.Increment(ref _replyAttempts);
            LastReply = (peer, text, replyToMessageId);

            if (!_replyFailed && FailFirstReply)
            {
                _replyFailed = true;

                throw new IOException("Unable to read data from the transport connection");
            }

            return Counted();
        }

        public Task DeleteMessagesAsync(
            InputPeer peer,
            IReadOnlyList<int> messageIds,
            CancellationToken cancellationToken = default
        )
        {
            LastDelete = (peer, messageIds);

            return Counted();
        }

        public Task ForwardAsync(
            InputPeer from,
            int messageId,
            InputPeer to,
            CancellationToken cancellationToken = default
        ) => Counted();

        public Task<InputFileBase> UploadFileAsync(Stream stream, string fileName) =>
            Counted<InputFileBase>(
                new InputFile
                {
                    id = 1,
                    parts = 1,
                    name = fileName,
                }
            );

        public Task SendMediaAsync(
            InputPeer peer,
            InputMedia media,
            string caption,
            MessageEntity[]? entities,
            long replyToMessageId,
            CancellationToken cancellationToken = default
        ) => Counted();

        public Task<InputPeerChannel?> ResolveChannelAsync(
            long channelId,
            CancellationToken cancellationToken = default
        ) => Counted<InputPeerChannel?>(new InputPeerChannel(channelId, 0));

        public Task<TelegramUserProfile?> GetUserAsync(
            long userId,
            CancellationToken cancellationToken = default
        ) => Counted<TelegramUserProfile?>(null);

        public Task<byte[]?> DownloadProfilePhotoAsync(
            long userId,
            CancellationToken cancellationToken = default
        ) => Counted<byte[]?>(null);

        public Task<IReadOnlyList<TelegramUserProfile>> GetChannelParticipantsAsync(
            InputPeerChannel channel,
            CancellationToken cancellationToken = default
        ) => Counted<IReadOnlyList<TelegramUserProfile>>([]);

        public Task SendReactionAsync(
            InputPeer peer,
            int messageId,
            string emoji,
            CancellationToken cancellationToken = default
        ) => Counted();

        public Task SetInlineResults(
            long queryId,
            InputBotInlineResultBase[] results,
            int cacheTimeSeconds
        ) => Counted();

        public void Dispose() => Disposed = true;

        private Task Counted()
        {
            Interlocked.Increment(ref _calls);

            return Task.CompletedTask;
        }

        private Task<T> Counted<T>(T result)
        {
            Interlocked.Increment(ref _calls);

            return Task.FromResult(result);
        }
    }
}
