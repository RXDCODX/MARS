using MARS.Shared.Kernel;
using MARS.Telegram.Api.Rest.Controllers;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Telegram.Tests.Controllers;

/// <summary>
/// REST-панель правил замены ссылок: каталог переменных, чаты и предпросмотр.
/// </summary>
/// <remarks>
/// Чаты читаются из настоящего PostgreSQL: запрос фильтрует пользователей и
/// сортирует по названию, и на заглушке это не проверить. Контроллер видит
/// только порт <see cref="MARS.Telegram.Application.Services.ITelegramChatCatalog"/>,
/// поэтому инфраструктура в него не проникает.
/// </remarks>
public sealed class TelegramLinkRulesControllerTests : IDisposable
{
    private readonly ChatTestDbContextFactory _factory = new();

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Переменные_Возвращаются_Без_Фигурных_Скобок()
    {
        var result = Controller().GetVariables();
        var payload = Payload<IReadOnlyList<TelegramLinkRuleVariableDto>>(result.Result);

        Assert.True(payload.Success);
        Assert.NotEmpty(payload.Result!);
        Assert.All(payload.Result!, variable => Assert.DoesNotContain("{", variable.Name));
        Assert.Contains(payload.Result!, variable => variable.Name == "chatId");
        Assert.Contains(payload.Result!, variable => variable.Name == "messageLink");
        Assert.All(
            payload.Result!,
            variable => Assert.False(string.IsNullOrWhiteSpace(variable.Example))
        );
    }

    [Fact]
    public async Task Чаты_Содержат_Каналы_Без_Пользователей()
    {
        await SeedPeerAsync(-1001234567890, TelegramPeerKind.Channel, "Канал");
        await SeedPeerAsync(-1001234567891, TelegramPeerKind.Chat, "Группа");
        await SeedPeerAsync(42, TelegramPeerKind.User, null);

        var result = await Controller().GetChats(Token);
        var payload = Payload<IReadOnlyList<TelegramLinkRuleChatOptionDto>>(result.Result);

        Assert.True(payload.Success);
        Assert.Equal(new[] { "Группа", "Канал" }, payload.Result!.Select(chat => chat.Title));
        Assert.Equal(
            new[] { "-1001234567891", "-1001234567890" },
            payload.Result!.Select(chat => chat.Id)
        );
    }

    [Fact]
    public async Task Чаты_Без_Записей_Возвращают_Пустой_Список()
    {
        var result = await Controller().GetChats(Token);
        var payload = Payload<IReadOnlyList<TelegramLinkRuleChatOptionDto>>(result.Result);

        Assert.True(payload.Success);
        Assert.Empty(payload.Result!);
    }

    [Fact]
    public void Предпросмотр_Показывает_Заменённую_Ссылку()
    {
        var result = Controller()
            .Preview(
                new TelegramLinkRulePreviewRequest(
                    @"https?://(?:www\.)?x\.com(/[^\s]*)?",
                    "https://fixupx.com$1",
                    "смотри https://x.com/user/status/1"
                )
            );
        var payload = Payload<TelegramLinkRulePreviewDto>(result.Result);

        Assert.True(payload.Success);
        Assert.True(payload.Result!.Changed);
        Assert.Equal(new[] { "https://fixupx.com/user/status/1" }, payload.Result.Links);
    }

    [Fact]
    public void Предпросмотр_Без_Совпадений_Ничего_Не_Меняет()
    {
        var result = Controller()
            .Preview(
                new TelegramLinkRulePreviewRequest(
                    @"https?://(?:www\.)?x\.com(/[^\s]*)?",
                    "https://fixupx.com$1",
                    "смотри https://example.org/page"
                )
            );
        var payload = Payload<TelegramLinkRulePreviewDto>(result.Result);

        Assert.True(payload.Success);
        Assert.False(payload.Result!.Changed);
        Assert.Empty(payload.Result.Links);
    }

    [Fact]
    public void Предпросмотр_С_Битым_Regex_Возвращает_Ошибку()
    {
        var result = Controller()
            .Preview(
                new TelegramLinkRulePreviewRequest("(", "https://fixupx.com", "https://x.com/a")
            );
        var payload = Payload<TelegramLinkRulePreviewDto>(result.Result);

        Assert.False(payload.Success);
        Assert.Contains("регулярное", payload.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private TelegramLinkRulesController Controller() =>
        new(new TelegramChatCatalog(_factory), NullLogger<TelegramLinkRulesController>.Instance);

    private async Task SeedPeerAsync(long id, TelegramPeerKind kind, string? title)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.TelegramPeers.Add(
            new TelegramPeer
            {
                Id = id,
                PeerKind = (int)kind,
                AccessHash = 1,
                Title = title,
                UpdatedAt = DateTimeOffset.UnixEpoch,
            }
        );
        await db.SaveChangesAsync(Token);
    }

    private static OperationResult<T> Payload<T>(ActionResult? action)
    {
        var ok = Assert.IsType<OkObjectResult>(action);
        return Assert.IsType<OperationResult<T>>(ok.Value);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
