using Grpc.Core;
using MARS.Settings.Application;
using MARS.Shared.Kernel.Text;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Settings.Api.Grpc;

/// <summary>Чтение правил потребителями (Telegram, Discord).</summary>
public sealed class LinkRulesGrpcService(LinkRuleService service)
    : ProtoSettings.LinkRulesService.LinkRulesServiceBase
{
    public override async Task<ProtoSettings.GetLinkRulesResponse> GetLinkRules(
        ProtoSettings.GetLinkRulesRequest request,
        ServerCallContext context
    )
    {
        var snapshot = await service.GetSnapshotAsync(context.CancellationToken);

        var response = new ProtoSettings.GetLinkRulesResponse
        {
            MasterEnabled = snapshot.MasterEnabled,
        };

        foreach (var rule in snapshot.Rules)
        {
            var message = new ProtoSettings.LinkRuleMessage
            {
                Id = rule.Id.ToString(),
                Order = rule.Order,
                IsEnabled = rule.IsEnabled,
                Pattern = rule.Pattern,
                Replacement = rule.Replacement,
                Action = (int)rule.Action,
                Platforms = (int)rule.Platforms,
                ChatScope = (int)rule.ChatScope,
                IgnoreBots = rule.IgnoreBots,
            };

            foreach (var chat in rule.Chats)
            {
                message.Chats.Add(
                    new ProtoSettings.LinkRuleChatRef
                    {
                        Platform = (int)chat.Platform,
                        ExternalId = chat.ExternalId,
                        Title = chat.Title,
                    }
                );
            }

            response.Rules.Add(message);
        }

        return response;
    }
}
