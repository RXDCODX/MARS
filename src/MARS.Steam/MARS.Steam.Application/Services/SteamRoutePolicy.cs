using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Services;

/// <summary>Куда идёт сообщение.</summary>
public enum SteamRouteOutcome
{
    /// <summary>В Discord-канал стримера.</summary>
    Discord,

    /// <summary>В Twitch-чат стримера.</summary>
    Twitch,

    /// <summary>Отправлять некуда или незачем.</summary>
    Skip,

    /// <summary>Проверка голосового канала не удалась — не отправляем ничего.</summary>
    VoiceCheckFailed,
}

/// <summary>
/// Решение о канале. <see cref="Destination"/> — ключ антифлуда и то, что
/// запоминается в <see cref="SteamTarget.LastDestination"/>:
/// <c>discord:&lt;channelId&gt;</c> или <c>twitch:&lt;login&gt;</c>.
/// </summary>
public sealed record SteamRoute(SteamRouteOutcome Outcome, string? Destination)
{
    public bool CanSend => Outcome is SteamRouteOutcome.Discord or SteamRouteOutcome.Twitch;
}

/// <summary>
/// Маршрут сообщения: голосовой канал Discord решает, куда уходит ссылка.
/// </summary>
/// <remarks>
/// Правило простое и потому проверяемое юнит-тестами: если у стримера и цели
/// есть Discord-привязка, ссылка идёт в Discord только когда цель сидит в
/// голосовом канале. Вне голоса — в Twitch. Неудачная проверка голоса не
/// угадывает канал: сообщение не отправляется вовсе.
/// </remarks>
public static class SteamRoutePolicy
{
    /// <summary>Нужен ли запрос в Discord, чтобы выбрать канал.</summary>
    public static bool NeedsVoiceCheck(SteamStreamer streamer, SteamTarget target) =>
        !string.IsNullOrWhiteSpace(streamer.DiscordGuildId)
        && !string.IsNullOrWhiteSpace(streamer.DiscordChannelId)
        && !string.IsNullOrWhiteSpace(target.DiscordUserId);

    public static SteamRoute Resolve(SteamStreamer streamer, SteamTarget target, bool? inVoice)
    {
        if (!NeedsVoiceCheck(streamer, target))
        {
            return TwitchOrSkip(streamer);
        }

        if (inVoice is null)
        {
            return new SteamRoute(SteamRouteOutcome.VoiceCheckFailed, null);
        }

        if (inVoice.Value)
        {
            return new SteamRoute(
                SteamRouteOutcome.Discord,
                Destination(SteamRouteOutcome.Discord, streamer.DiscordChannelId)
            );
        }

        return TwitchOrSkip(streamer);
    }

    /// <summary>Разбирает записанный канал прошлого сообщения.</summary>
    public static SteamRoute? ParseDestination(string? destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            return null;
        }

        var separator = destination.IndexOf(':');

        if (separator <= 0 || separator == destination.Length - 1)
        {
            return null;
        }

        var scheme = destination[..separator];
        var value = destination[(separator + 1)..];

        return scheme switch
        {
            "discord" => new SteamRoute(SteamRouteOutcome.Discord, destination),
            "twitch" => new SteamRoute(SteamRouteOutcome.Twitch, destination),
            _ => null,
        };
    }

    /// <summary>Значение после схемы: id канала или логин.</summary>
    public static string Value(string destination) => destination[(destination.IndexOf(':') + 1)..];

    private static SteamRoute TwitchOrSkip(SteamStreamer streamer) =>
        string.IsNullOrWhiteSpace(streamer.TwitchLogin)
            ? new SteamRoute(SteamRouteOutcome.Skip, null)
            : new SteamRoute(
                SteamRouteOutcome.Twitch,
                Destination(SteamRouteOutcome.Twitch, streamer.TwitchLogin)
            );

    private static string Destination(SteamRouteOutcome outcome, string? value) =>
        $"{(outcome == SteamRouteOutcome.Discord ? "discord" : "twitch")}:{value}";
}
