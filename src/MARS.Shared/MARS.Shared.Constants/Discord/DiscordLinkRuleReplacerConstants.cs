using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class DiscordLinkRuleReplacerConstants
{
    /// <summary>Предел длины сообщения Discord.</summary>
    public const int MaxReplyLength = 2000;

    /// <summary>Последние 50 сообщений канала — потолок одного прохода догона.</summary>
    public const int BackfillMessageLimit = 50;
}
