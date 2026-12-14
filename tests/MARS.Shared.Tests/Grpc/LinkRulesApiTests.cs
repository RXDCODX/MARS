using Grpc.Core;
using Grpc.Net.ClientFactory;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Shared.Kernel.Text;
using Moq;
using ProtoLinkRules = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Shared.Tests.Grpc;

public class LinkRulesApiTests
{
    private static readonly Guid RuleId = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

    [Fact]
    public void ToSnapshot_MapsEveryField()
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            MasterEnabled = true,
            Rules =
            {
                new ProtoLinkRules.LinkRuleMessage
                {
                    Id = RuleId.ToString(),
                    Order = 7,
                    IsEnabled = true,
                    Pattern = @"https?://\S+",
                    Replacement = "[ссылка]",
                    Action = (int)LinkRuleAction.DeleteElseReply,
                    Platforms = (int)(LinkRulePlatform.Telegram | LinkRulePlatform.Discord),
                    ChatScope = (int)LinkRuleChatScope.Blacklist,
                    IgnoreBots = true,
                    Chats =
                    {
                        new ProtoLinkRules.LinkRuleChatRef
                        {
                            Platform = (int)LinkRulePlatform.Telegram,
                            ExternalId = "-100500",
                            Title = "Админы",
                        },
                        new ProtoLinkRules.LinkRuleChatRef
                        {
                            Platform = (int)LinkRulePlatform.Discord,
                            ExternalId = "42",
                            Title = "General",
                        },
                    },
                },
            },
        };

        var snapshot = LinkRulesApi.ToSnapshot(response);

        Assert.True(snapshot.MasterEnabled);

        var rule = Assert.Single(snapshot.Rules);
        Assert.Equal(RuleId, rule.Id);
        Assert.Equal(7, rule.Order);
        Assert.True(rule.IsEnabled);
        Assert.Equal(@"https?://\S+", rule.Pattern);
        Assert.Equal("[ссылка]", rule.Replacement);
        Assert.Equal(LinkRuleAction.DeleteElseReply, rule.Action);
        Assert.Equal(LinkRulePlatform.Telegram | LinkRulePlatform.Discord, rule.Platforms);
        Assert.Equal(LinkRuleChatScope.Blacklist, rule.ChatScope);
        Assert.True(rule.IgnoreBots);
        Assert.Equal(2, rule.Chats.Count);
        Assert.Equal(
            new LinkRuleChatRef(LinkRulePlatform.Telegram, "-100500", "Админы"),
            rule.Chats[0]
        );
        Assert.Equal(new LinkRuleChatRef(LinkRulePlatform.Discord, "42", "General"), rule.Chats[1]);
    }

    [Fact]
    public void ToSnapshot_EmptyRuleWithoutChatsIsKept()
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules = { MakeRule(rule => rule.Chats.Clear()) },
        };

        var rule = Assert.Single(LinkRulesApi.ToSnapshot(response).Rules);

        Assert.Empty(rule.Chats);
        Assert.False(rule.IgnoreBots);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    public void ToSnapshot_UnknownAction_DropsRule(int action)
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules = { MakeRule(rule => rule.Action = action) },
        };

        Assert.Empty(LinkRulesApi.ToSnapshot(response).Rules);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(1 | 4)]
    public void ToSnapshot_UnknownPlatformMask_DropsRule(int platforms)
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules = { MakeRule(rule => rule.Platforms = platforms) },
        };

        Assert.Empty(LinkRulesApi.ToSnapshot(response).Rules);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    public void ToSnapshot_UnknownChatScope_DropsRule(int scope)
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules = { MakeRule(rule => rule.ChatScope = scope) },
        };

        Assert.Empty(LinkRulesApi.ToSnapshot(response).Rules);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void ToSnapshot_UnknownChatPlatform_DropsRule(int platform)
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules =
            {
                MakeRule(rule =>
                    rule.Chats.Add(new ProtoLinkRules.LinkRuleChatRef { Platform = platform })
                ),
            },
        };

        Assert.Empty(LinkRulesApi.ToSnapshot(response).Rules);
    }

    [Fact]
    public void ToSnapshot_InvalidId_DropsRule()
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            Rules = { MakeRule(rule => rule.Id = "not-a-guid") },
        };

        Assert.Empty(LinkRulesApi.ToSnapshot(response).Rules);
    }

    [Fact]
    public async Task ReadAsync_NotFound_ReturnsEmptySnapshot()
    {
        var snapshot = await LinkRulesApi.ReadAsync(() =>
            Task.FromException<ProtoLinkRules.GetLinkRulesResponse>(
                new RpcException(new Status(StatusCode.NotFound, "no rules yet"))
            )
        );

        Assert.Same(LinkRulesSnapshot.Empty, snapshot);
        Assert.False(snapshot.MasterEnabled);
        Assert.Empty(snapshot.Rules);
    }

    [Fact]
    public async Task ReadAsync_OtherStatus_Propagates()
    {
        await Assert.ThrowsAsync<RpcException>(() =>
            LinkRulesApi.ReadAsync(() =>
                Task.FromException<ProtoLinkRules.GetLinkRulesResponse>(
                    new RpcException(new Status(StatusCode.Unavailable, "settings is down"))
                )
            )
        );
    }

    [Fact]
    public async Task GetLinkRulesAsync_CallsSettingsServiceAndMapsResponse()
    {
        var response = new ProtoLinkRules.GetLinkRulesResponse
        {
            MasterEnabled = true,
            Rules = { MakeRule(_ => { }) },
        };
        var invoker = new StubCallInvoker(response);
        var factory = new Mock<GrpcClientFactory>();
        factory
            .Setup(f =>
                f.CreateClient<ProtoLinkRules.LinkRulesService.LinkRulesServiceClient>("Settings")
            )
            .Returns(new ProtoLinkRules.LinkRulesService.LinkRulesServiceClient(invoker));

        var snapshot = await new LinkRulesApi(factory.Object).GetLinkRulesAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/mars.settings.LinkRulesService/GetLinkRules", invoker.MethodFullName);
        Assert.True(snapshot.MasterEnabled);
        Assert.Equal(RuleId, Assert.Single(snapshot.Rules).Id);
    }

    private static ProtoLinkRules.LinkRuleMessage MakeRule(
        Action<ProtoLinkRules.LinkRuleMessage> configure
    )
    {
        var rule = new ProtoLinkRules.LinkRuleMessage
        {
            Id = RuleId.ToString(),
            IsEnabled = true,
            Pattern = "https?://\\S+",
            Replacement = "[ссылка]",
            Action = (int)LinkRuleAction.Reply,
            Platforms = (int)LinkRulePlatform.Telegram,
            ChatScope = (int)LinkRuleChatScope.All,
        };

        configure(rule);
        return rule;
    }

    /// <summary>
    /// Подставной транспорт: отвечает заготовленным ответом и запоминает
    /// вызванный метод сервиса, не поднимая настоящий канал.
    /// </summary>
    private sealed class StubCallInvoker(ProtoLinkRules.GetLinkRulesResponse response) : CallInvoker
    {
        public string? MethodFullName { get; private set; }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        )
        {
            MethodFullName = method.FullName;

            return new AsyncUnaryCall<TResponse>(
                Task.FromResult((TResponse)(object)response),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }
            );
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        ) => throw new NotSupportedException();

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<
            TRequest,
            TResponse
        >(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        ) => throw new NotSupportedException();

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<
            TRequest,
            TResponse
        >(Method<TRequest, TResponse> method, string? host, CallOptions options) =>
            throw new NotSupportedException();

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<
            TRequest,
            TResponse
        >(Method<TRequest, TResponse> method, string? host, CallOptions options) =>
            throw new NotSupportedException();
    }
}
