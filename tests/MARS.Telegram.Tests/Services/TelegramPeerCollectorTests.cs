using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.Postgres.Services;
using Microsoft.Extensions.Logging.Abstractions;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Выгрузка пиров из in-memory кэша <c>UpdateManager</c> в постоянный реестр.
/// </summary>
/// <remarks>
/// База настоящая (PostgreSQL из Testcontainers): проверяется и форма id, в
/// которой запись попадает в реестр, и то, что её видит каталог панели.
/// </remarks>
public sealed class TelegramPeerCollectorTests : IDisposable
{
    /// <summary>Native id legacy-группы: положительный, без префикса канала.</summary>
    private const long NativeGroupId = 1234567;

    private readonly ChatTestDbContextFactory _factory = new();

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task LegacyGroupIsSavedInBotApiFormAndVisibleToCatalog()
    {
        var registry = new TelegramPeerRegistry(
            _factory,
            NullLogger<TelegramPeerRegistry>.Instance
        );
        var collector = new TelegramPeerCollector(registry, NullLogger.Instance);

        collector.Collect(
            new ChatBase[]
            {
                new Chat { id = NativeGroupId, title = "Дворовые" },
            }
        );
        await collector.FlushAsync(Token);

        var chat = Assert.Single(await new TelegramChatCatalog(_factory).GetChatsAsync(Token));
        Assert.Equal("-1234567", chat.Id);
        Assert.Equal("Дворовые", chat.Title);

        // У legacy-группы нет access_hash: реестр хранит её с нулевым хешем.
        Assert.Equal(0, await registry.GetAccessHashAsync(-NativeGroupId, Token));
    }

    /// <summary>
    /// Диалоги, полученные при входе бота, попадают в реестр сразу: иначе
    /// каталог чатов правил замены пуст до первого входящего обновления.
    /// </summary>
    [Fact]
    public async Task BotDialogsPopulateCatalogWithChannelsAndGroups()
    {
        const long nativeChannelId = 1234567890;
        var registry = new TelegramPeerRegistry(
            _factory,
            NullLogger<TelegramPeerRegistry>.Instance
        );
        var collector = new TelegramPeerCollector(registry, NullLogger.Instance);
        var dialogs = new Messages_Dialogs
        {
            users = new Dictionary<long, User>
            {
                [42] = new User
                {
                    id = 42,
                    access_hash = 999,
                    username = "someone",
                },
            },
            chats = new Dictionary<long, ChatBase>
            {
                [nativeChannelId] = new Channel
                {
                    id = nativeChannelId,
                    access_hash = 777,
                    title = "MARS",
                    username = "mars",
                },
                [NativeGroupId] = new Chat { id = NativeGroupId, title = "Дворовые" },
            },
        };

        await TelegramBotSession.ImportDialogsAsync(collector, dialogs, Token);

        var chats = await new TelegramChatCatalog(_factory).GetChatsAsync(Token);
        Assert.Equal(new[] { "MARS", "Дворовые" }, chats.Select(chat => chat.Title));
        Assert.Equal(new[] { "-1001234567890", "-1234567" }, chats.Select(chat => chat.Id));
        Assert.Equal(777, await registry.GetAccessHashAsync(-1001234567890, Token));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
