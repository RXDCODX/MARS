using Grpc.Core;
using MARS.Settings.Api.Grpc;
using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using MARS.Settings.Tests;
using MARS.Shared.Kernel.Text;
using Moq;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Settings.Tests.Grpc;

/// <summary>
/// gRPC-контракт потребителей: поля, строковый id, порядок и перечисления
/// числами, как объявлено в proto.
/// </summary>
public sealed class LinkRulesGrpcServiceTests : IDisposable
{
    private readonly SettingsTestDbContextFactory _factory = new();
    private readonly LinkRuleService _service;

    public LinkRulesGrpcServiceTests()
    {
        _service = new LinkRuleService(
            new LinkRuleRepository(_factory),
            new RecordingActivityLogger(),
            TimeProvider.System
        );
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GetLinkRulesMapsFieldsEnumsAndChats()
    {
        var ct = TestContext.Current.CancellationToken;

        await _service.CreateAsync(
            RuleInputs.Valid("Discord", order: 3) with
            {
                Action = LinkRuleAction.DeleteAndPost,
                Platforms = LinkRulePlatform.Telegram | LinkRulePlatform.Discord,
                ChatScope = LinkRuleChatScope.Blacklist,
                IgnoreBots = true,
                Chats = [new LinkRuleChatInput(LinkRulePlatform.Discord, "42", "Канал")],
            },
            ct
        );
        await _service.SetMasterEnabledAsync(false, ct);

        var context = Mock.Of<ServerCallContext>();
        var grpc = new LinkRulesGrpcService(_service);

        var response = await grpc.GetLinkRules(new ProtoSettings.GetLinkRulesRequest(), context);

        Assert.False(response.MasterEnabled);
        var rule = Assert.Single(response.Rules, item => item.Order == 3);
        Assert.True(Guid.TryParse(rule.Id, out _));
        Assert.Equal(3, rule.Order);
        Assert.Equal((int)LinkRuleAction.DeleteAndPost, rule.Action);
        Assert.Equal((int)(LinkRulePlatform.Telegram | LinkRulePlatform.Discord), rule.Platforms);
        Assert.Equal((int)LinkRuleChatScope.Blacklist, rule.ChatScope);
        Assert.True(rule.IgnoreBots);

        var chat = Assert.Single(rule.Chats);
        Assert.Equal((int)LinkRulePlatform.Discord, chat.Platform);
        Assert.Equal("42", chat.ExternalId);
        Assert.Equal("Канал", chat.Title);
    }
}
