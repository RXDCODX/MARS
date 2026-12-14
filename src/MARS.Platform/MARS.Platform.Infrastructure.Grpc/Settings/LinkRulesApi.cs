using Grpc.Core;
using Grpc.Net.ClientFactory;
using MARS.Shared.Kernel.Text;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Platform.Infrastructure.Grpc.Settings;

internal sealed class LinkRulesApi(GrpcClientFactory clientFactory) : ILinkRulesApi
{
    /// <summary>
    /// Платформы, которые потребитель умеет проверять. Всё за пределами маски означает,
    /// что сервис настроек новее клиента, и такое правило молча менять поведение не должно.
    /// </summary>
    private static readonly int KnownPlatforms = (int)(
        LinkRulePlatform.Telegram | LinkRulePlatform.Discord
    );

    public Task<LinkRulesSnapshot> GetLinkRulesAsync(CancellationToken cancellationToken = default)
    {
        var client =
            clientFactory.CreateClient<ProtoSettings.LinkRulesService.LinkRulesServiceClient>(
                "Settings"
            );

        return ReadAsync(() =>
            client
                .GetLinkRulesAsync(
                    new ProtoSettings.GetLinkRulesRequest(),
                    cancellationToken: cancellationToken
                )
                .ResponseAsync
        );
    }

    internal static async Task<LinkRulesSnapshot> ReadAsync(
        Func<Task<ProtoSettings.GetLinkRulesResponse>> call
    )
    {
        try
        {
            return ToSnapshot(await call());
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.NotFound)
        {
            // Правил ещё нет — для потребителя это пустой набор, а не ошибка.
            return LinkRulesSnapshot.Empty;
        }
    }

    internal static LinkRulesSnapshot ToSnapshot(ProtoSettings.GetLinkRulesResponse response)
    {
        var rules = new List<LinkRuleDefinition>(response.Rules.Count);

        foreach (var rule in response.Rules)
        {
            var definition = ToDefinition(rule);

            if (definition is not null)
            {
                rules.Add(definition);
            }
        }

        return new LinkRulesSnapshot(response.MasterEnabled, rules);
    }

    private static LinkRuleDefinition? ToDefinition(ProtoSettings.LinkRuleMessage rule)
    {
        if ((rule.Platforms & ~KnownPlatforms) != 0)
        {
            return null;
        }

        if (
            !Guid.TryParse(rule.Id, out var id)
            || !Enum.IsDefined((LinkRuleAction)rule.Action)
            || !Enum.IsDefined((LinkRuleChatScope)rule.ChatScope)
        )
        {
            return null;
        }

        var chats = new List<LinkRuleChatRef>(rule.Chats.Count);

        foreach (var chat in rule.Chats)
        {
            // Потеря чата сузила бы или расширила область правила незаметно, поэтому
            // непонятный чат отбрасывает правило целиком.
            if (!Enum.IsDefined((LinkRulePlatform)chat.Platform))
            {
                return null;
            }

            chats.Add(
                new LinkRuleChatRef((LinkRulePlatform)chat.Platform, chat.ExternalId, chat.Title)
            );
        }

        return new LinkRuleDefinition(
            id,
            rule.Order,
            rule.IsEnabled,
            rule.Pattern,
            rule.Replacement,
            (LinkRuleAction)rule.Action,
            (LinkRulePlatform)rule.Platforms,
            (LinkRuleChatScope)rule.ChatScope,
            rule.IgnoreBots,
            chats
        );
    }
}
