using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Tests;

internal static class RuleInputs
{
    public static LinkRuleInput Valid(
        string name = "Twitter",
        int order = 1,
        bool isEnabled = true
    ) =>
        new(
            name,
            order,
            isEnabled,
            "https?://twitter\\.com/(\\w+)",
            "https://x.com/$1",
            LinkRuleAction.Reply,
            LinkRulePlatform.Telegram,
            LinkRuleChatScope.All,
            IgnoreBots: false,
            Chats: []
        );
}
