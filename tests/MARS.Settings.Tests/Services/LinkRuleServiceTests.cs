using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using MARS.Settings.Tests;
using MARS.Shared.Kernel.Text;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MARS.Settings.Tests.Services;

/// <summary>
/// CRUD, порядок выдачи и общий выключатель — на живой PostgreSQL и настоящих
/// миграциях: каскад чатов и порядок проверяет база, а не собранная модель.
/// </summary>
public sealed class LinkRuleServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    private readonly SettingsTestDbContextFactory _factory = new();
    private readonly FixedTimeProvider _time = new(Now);
    private readonly RecordingActivityLogger _activity = new();
    private readonly LinkRuleService _service;

    public LinkRuleServiceTests()
    {
        _service = new LinkRuleService(new LinkRuleRepository(_factory), _activity, _time);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task CreateReturnsRuleWithChatsAndSnapshotOrdersThem()
    {
        var ct = TestContext.Current.CancellationToken;

        var second = await _service.CreateAsync(RuleInputs.Valid("Second", order: 2), ct);
        var first = await _service.CreateAsync(
            RuleInputs.Valid("First", order: 1) with
            {
                ChatScope = LinkRuleChatScope.Whitelist,
                Chats = [new LinkRuleChatInput(LinkRulePlatform.Telegram, "-100", "Чат")],
            },
            ct
        );

        Assert.True(second.Success);
        Assert.True(first.Success);
        Assert.NotEqual(second.Result!.Id, first.Result!.Id);

        var snapshot = await _service.GetSnapshotAsync(ct);

        Assert.True(snapshot.MasterEnabled);
        var createdIds = new[] { first.Result!.Id, second.Result!.Id };
        var createdRules = snapshot.Rules.Where(rule => createdIds.Contains(rule.Id)).ToList();
        Assert.Equal(["First", "Second"], createdRules.Select(rule => rule.Name));
        Assert.Equal("-100", createdRules[0].Chats.Single().ExternalId);
        Assert.Equal("Чат", createdRules[0].Chats.Single().Title);
        Assert.Equal(LinkRulePlatform.Telegram, createdRules[0].Chats.Single().Platform);
    }

    [Fact]
    public async Task SnapshotReturnsChatsInStableOrderIndependentlyOfInsertion()
    {
        var ct = TestContext.Current.CancellationToken;

        var created = await _service.CreateAsync(
            RuleInputs.Valid() with
            {
                ChatScope = LinkRuleChatScope.Whitelist,
                Chats =
                [
                    new LinkRuleChatInput(LinkRulePlatform.Telegram, "-300", "charlie"),
                    new LinkRuleChatInput(LinkRulePlatform.Discord, "-100", "alpha"),
                    new LinkRuleChatInput(LinkRulePlatform.Telegram, "-200", "bravo"),
                    new LinkRuleChatInput(LinkRulePlatform.Discord, "-400", "alpha"),
                ],
            },
            ct
        );

        Assert.True(created.Success);

        var id = created.Result!.Id;
        var first = (await _service.GetSnapshotAsync(ct)).Rules.Single(rule => rule.Id == id).Chats;
        var second = (await _service.GetSnapshotAsync(ct))
            .Rules.Single(rule => rule.Id == id)
            .Chats;

        Assert.Equal(["-100", "-400", "-200", "-300"], first.Select(chat => chat.ExternalId));
        Assert.Equal(first.Select(chat => chat.ExternalId), second.Select(chat => chat.ExternalId));
    }

    [Fact]
    public async Task UpdateReplacesChatsAndKeepsCreationTime()
    {
        var ct = TestContext.Current.CancellationToken;

        var created = await _service.CreateAsync(
            RuleInputs.Valid() with
            {
                ChatScope = LinkRuleChatScope.Whitelist,
                Chats =
                [
                    new LinkRuleChatInput(LinkRulePlatform.Telegram, "-100", "Первый"),
                    new LinkRuleChatInput(LinkRulePlatform.Discord, "-200", "Второй"),
                ],
            },
            ct
        );
        var id = created.Result!.Id;

        _time.Now = Now.AddMinutes(5);

        var updated = await _service.UpdateAsync(
            id,
            RuleInputs.Valid("Обновлено", order: 7) with
            {
                ChatScope = LinkRuleChatScope.Blacklist,
                Chats = [new LinkRuleChatInput(LinkRulePlatform.Discord, "-300", "Третий")],
            },
            ct
        );

        Assert.True(updated.Success);
        Assert.Equal(id, updated.Result!.Id);
        Assert.Equal("Обновлено", updated.Result.Name);
        Assert.Equal(7, updated.Result.Order);
        Assert.Equal(LinkRuleChatScope.Blacklist, updated.Result.ChatScope);
        Assert.Equal(Now.UtcDateTime, updated.Result.CreatedAtUtc);
        Assert.Equal(Now.AddMinutes(5).UtcDateTime, updated.Result.UpdatedAtUtc);
        Assert.Equal("-300", Assert.Single(updated.Result.Chats).ExternalId);
    }

    [Fact]
    public async Task DeleteRemovesRuleAndItsChatsByCascade()
    {
        var ct = TestContext.Current.CancellationToken;

        var created = await _service.CreateAsync(
            RuleInputs.Valid() with
            {
                ChatScope = LinkRuleChatScope.Whitelist,
                Chats = [new LinkRuleChatInput(LinkRulePlatform.Telegram, "-100", "Чат")],
            },
            ct
        );

        var deleted = await _service.DeleteAsync(created.Result!.Id, ct);

        Assert.True(deleted.Success);

        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.DoesNotContain(
            await context.LinkRules.ToListAsync(ct),
            rule => rule.Id == created.Result!.Id
        );
        Assert.Empty(await context.LinkRuleChats.ToListAsync(ct));
    }

    [Fact]
    public async Task MissingRuleIsABusinessFailureNotAnException()
    {
        var ct = TestContext.Current.CancellationToken;

        var updated = await _service.UpdateAsync(Guid.CreateVersion7(), RuleInputs.Valid(), ct);
        var deleted = await _service.DeleteAsync(Guid.CreateVersion7(), ct);

        Assert.False(updated.Success);
        Assert.False(deleted.Success);
        Assert.Equal("Правило не найдено.", deleted.ErrorMessage);
    }

    [Fact]
    public async Task MasterSwitchPersistsAndLogsOnlyOnTransition()
    {
        var ct = TestContext.Current.CancellationToken;

        Assert.True((await _service.GetSnapshotAsync(ct)).MasterEnabled);

        var disabled = await _service.SetMasterEnabledAsync(false, ct);
        var repeated = await _service.SetMasterEnabledAsync(false, ct);

        Assert.True(disabled.Success);
        Assert.True(repeated.Success);
        Assert.False((await _service.GetSnapshotAsync(ct)).MasterEnabled);

        var record = Assert.Single(_activity.Activities);
        Assert.Equal("link-rules", record.Category);
        Assert.Equal("master-switch", record.Action);
        Assert.Contains("выключен", record.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RuleCrudLogsOnlySuccessfulChanges()
    {
        var ct = TestContext.Current.CancellationToken;

        var created = await _service.CreateAsync(RuleInputs.Valid("Logged"), ct);
        var updated = await _service.UpdateAsync(
            created.Result!.Id,
            RuleInputs.Valid("Logged updated"),
            ct
        );
        var deleted = await _service.DeleteAsync(created.Result.Id, ct);

        Assert.True(updated.Success);
        Assert.True(deleted.Success);
        Assert.Contains(
            _activity.Activities,
            entry =>
                entry.Action == "rule-created" && entry.SubjectId == created.Result!.Id.ToString()
        );
        Assert.Contains(
            _activity.Activities,
            entry =>
                entry.Action == "rule-updated" && entry.SubjectId == created.Result!.Id.ToString()
        );
        Assert.Contains(
            _activity.Activities,
            entry =>
                entry.Action == "rule-deleted" && entry.SubjectId == created.Result!.Id.ToString()
        );
    }

    [Fact]
    public async Task WhitelistWithoutChatsIsRejectedBeforeSaving()
    {
        var ct = TestContext.Current.CancellationToken;

        var result = await _service.CreateAsync(
            RuleInputs.Valid() with
            {
                ChatScope = LinkRuleChatScope.Whitelist,
            },
            ct
        );

        Assert.False(result.Success);
        Assert.Contains("хотя бы один чат", result.ErrorMessage!, StringComparison.Ordinal);

        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.Equal(3, await context.LinkRules.CountAsync(ct));
    }

    [Fact]
    public void ValidateRejectsBrokenPatternAndUnpairedBraces()
    {
        var service = new LinkRuleService(
            Mock.Of<ILinkRuleRepository>(),
            new RecordingActivityLogger(),
            TimeProvider.System
        );

        var broken = service.Validate("(", "https://x.com/$1");
        var unpaired = service.Validate("x", "https://x.com/{chatId");
        var empty = service.Validate("x", "https://x.com/{}");
        var overlong = service.Validate("x", new string('a', 2001));

        Assert.False(broken.IsValid);
        Assert.Contains(
            broken.Errors,
            error => error.Contains("Некорректное", StringComparison.Ordinal)
        );
        Assert.False(unpaired.IsValid);
        Assert.Contains("{", unpaired.Errors.Single(), StringComparison.Ordinal);
        Assert.False(empty.IsValid);
        Assert.Contains("пустое", empty.Errors.Single(), StringComparison.Ordinal);
        Assert.False(overlong.IsValid);
        Assert.Contains("длиннее 2000", overlong.Errors.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateAcceptsPlatformVariablesAndEscapedBraces()
    {
        var service = new LinkRuleService(
            Mock.Of<ILinkRuleRepository>(),
            new RecordingActivityLogger(),
            TimeProvider.System
        );

        var valid = service.Validate(
            "^https?://x\\.com/\\w+$",
            "https://y.com/{chatId}/{{literal}}/{messageLink}"
        );

        Assert.True(valid.IsValid);
        Assert.Empty(valid.Errors);
    }

    [Fact]
    public async Task CreateAcceptsPlatformVariablesThatAreNotInAnyLocalCatalog()
    {
        var ct = TestContext.Current.CancellationToken;

        var created = await _service.CreateAsync(
            RuleInputs.Valid() with
            {
                Replacement = "https://y.com/{chatId}/{messageLink}",
            },
            ct
        );

        Assert.True(created.Success);
        Assert.Equal("https://y.com/{chatId}/{messageLink}", created.Result!.Replacement);
    }

    [Fact]
    public async Task InitialMigrationSeedsSingleMasterStateRow()
    {
        var ct = TestContext.Current.CancellationToken;

        await using var context = await _factory.CreateDbContextAsync(ct);

        Assert.Contains(
            await context.Database.GetAppliedMigrationsAsync(ct),
            migration => migration.EndsWith("_InitialCreate", StringComparison.Ordinal)
        );

        var state = await context.LinkRuleGlobalStates.SingleAsync(ct);
        Assert.Equal(1, state.Id);
        Assert.True(state.IsEnabled);
    }
}
