using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Решение о канале. <see cref="Destination"/> — ключ антифлуда и то, что
/// запоминается в <see cref="SteamTarget.LastDestination"/>:
/// <c>discord:&lt;channelId&gt;</c> или <c>twitch:&lt;login&gt;</c>.
/// </summary>
public sealed record SteamRoute(SteamRouteOutcome Outcome, string? Destination)
{
    public bool CanSend => Outcome is SteamRouteOutcome.Discord or SteamRouteOutcome.Twitch;
}
