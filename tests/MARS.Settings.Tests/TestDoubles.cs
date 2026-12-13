using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Tests;

/// <summary>Заглушка журнала бизнес-активностей: считает записи, никуда не ходит.</summary>
internal sealed class RecordingActivityLogger : IBusinessActivityLogger
{
    public List<BusinessActivity> Activities { get; } = [];

    public void Log(BusinessActivity activity) => Activities.Add(activity);

    public void Log(BusinessActivity activity, Exception exception) =>
        Activities.Add(
            activity with
            {
                Metadata = new Dictionary<string, string?> { ["error"] = exception.Message },
            }
        );
}

/// <summary>Время, которое не идёт само: тест сдвигает его вручную.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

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
