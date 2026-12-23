using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Одна активация Эмодзи-рулетки: зритель, стоимость погашения и данные,
/// нужные для возврата баллов. У команды администратора погашения нет.
/// </summary>
public sealed record EmojiRouletteActivation(
    TwitchUserDto User,
    string? RewardId,
    string? MessageId,
    bool IsCommand,
    int Cost
);
