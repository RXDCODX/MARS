using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Одна активация Эмодзи-рулетки: зритель и данные погашения, нужные для
/// возврата баллов. У команды администратора погашения нет.
/// </summary>
public sealed record EmojiRouletteActivation(
    TwitchUserDto User,
    string? RewardId,
    string? MessageId,
    bool IsCommand
);
