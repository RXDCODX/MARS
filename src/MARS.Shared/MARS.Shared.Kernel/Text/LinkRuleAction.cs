namespace MARS.Shared.Kernel.Text;

/// <summary>Что делает бот, когда правило сработало.</summary>
public enum LinkRuleAction
{
    Reply = 0,
    DeleteAndPost = 1,
    DeleteElseReply = 2,
}
