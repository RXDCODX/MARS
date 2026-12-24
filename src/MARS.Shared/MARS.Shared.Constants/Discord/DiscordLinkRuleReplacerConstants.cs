using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class DiscordLinkRuleReplacerConstants
{
    /// <summary>
    /// Догон читает только сообщения за последние 72 часа: более старые ссылки
    /// уже не актуальны, а полный обход канала стоил бы запросов на каждое
    /// сообщение истории.
    /// </summary>
    public static readonly TimeSpan BackfillWindow = TimeSpan.FromHours(72);

    /// <summary>Предел длины сообщения Discord.</summary>
    public const int MaxReplyLength = 2000;

    /// <summary>Последние 50 сообщений канала — потолок одного прохода догона.</summary>
    public const int BackfillMessageLimit = 50;
}
