namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>Итог одного прохода догона: каналы, подошедшие сообщения, ответы.</summary>
internal sealed record DiscordLinkRuleBackfillReport(int Channels, int Matched, int Answered);
