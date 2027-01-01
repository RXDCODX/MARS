using System.Globalization;
using MARS.Shared.Constants.Steam;
using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Пересылает приглашения в лобби из ЛС Steam в Discord и Twitch-чат
/// подходящих целей.
/// </summary>
public sealed class SteamInviteProcessor(
    ISteamServiceSettingsRepository settings,
    ISteamTargetRepository targets,
    ISteamLobbyDetailsProvider lobbies,
    ISteamMessageSender sender,
    ISteamAppNameResolver appNames,
    IOutboundRateLimiter rateLimiter,
    IBusinessActivityLogger activity,
    TimeProvider timeProvider,
    ILogger<SteamInviteProcessor> logger
) : ISteamInviteProcessor
{
    public async Task ProcessAsync(
        IReadOnlyList<SteamIncomingInvite> invites,
        CancellationToken cancellationToken = default
    )
    {
        if (invites.Count == 0)
        {
            return;
        }

        var serviceSettings = await settings.GetAsync(cancellationToken);

        if (!serviceSettings.ForwardLobbyInvites)
        {
            return;
        }

        var enabledTargets = await targets.ListEnabledAsync(cancellationToken);

        if (enabledTargets.Count == 0)
        {
            return;
        }

        foreach (var invite in invites)
        {
            try
            {
                await ProcessInviteAsync(invite, enabledTargets, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Одно приглашение не должно останавливать остальные и воркер.
                LogFailure(invite, null, ex);
            }
        }
    }

    private async Task ProcessInviteAsync(
        SteamIncomingInvite invite,
        IReadOnlyList<SteamTarget> enabledTargets,
        CancellationToken cancellationToken
    )
    {
        var matching = enabledTargets
            .Where(target =>
                string.Equals(target.SteamId64, invite.SenderSteamId64, StringComparison.Ordinal)
                && target.AppIds.Contains(invite.AppId)
            )
            .ToList();

        if (matching.Count == 0)
        {
            return;
        }

        var details = await LoadDetailsAsync(invite, cancellationToken);
        var linkOwner = details?.OwnerSteamId64 ?? invite.OwnerSteamId64 ?? invite.SenderSteamId64;

        var context = await SteamMessageContextBuilder.BuildAsync(
            appNames,
            invite.AppId,
            invite.LobbyId,
            details,
            linkOwner,
            invite.SenderSteamId64,
            cancellationToken
        );

        foreach (var target in matching)
        {
            try
            {
                await ForwardToTargetAsync(invite, target, context, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogFailure(invite, target, ex);
            }
        }
    }

    private async Task<SteamLobbyDetails?> LoadDetailsAsync(
        SteamIncomingInvite invite,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await lobbies.GetAsync(invite.AppId, invite.LobbyId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Детали лобби — лучшим усилием: ссылка собирается и без них.
            logger.LogWarning(
                ex,
                "Не удалось получить данные лобби {LobbyId} игры {AppId}",
                invite.LobbyId,
                invite.AppId
            );

            return null;
        }
    }

    private async Task ForwardToTargetAsync(
        SteamIncomingInvite invite,
        SteamTarget target,
        SteamMessageContext context,
        CancellationToken cancellationToken
    )
    {
        var message = SteamMessageFormatter.Format(target.MessageTemplate, context);
        var now = timeProvider.GetUtcNow();
        var sends = new List<(string Destination, Task<bool> Task)>();

        var discordChannel = target.Streamer.DiscordChannelId;

        if (!string.IsNullOrWhiteSpace(discordChannel))
        {
            var key = string.Format(
                CultureInfo.InvariantCulture,
                SteamInviteConstants.DiscordRateLimitKeyFormat,
                discordChannel
            );

            if (rateLimiter.TryAcquire(key, now))
            {
                sends.Add(
                    (
                        "Discord",
                        SendWithGuardAsync(
                            () =>
                                sender.SendDiscordAsync(discordChannel, message, cancellationToken),
                            $"Discord {discordChannel}",
                            invite,
                            target
                        )
                    )
                );
            }
            else
            {
                logger.LogDebug(
                    "Антифлуд: приглашение в лобби {LobbyId} для Discord не отправлено",
                    invite.LobbyId
                );
            }
        }

        var twitchLogin = target.Streamer.TwitchLogin;

        if (!string.IsNullOrWhiteSpace(twitchLogin))
        {
            var key = string.Format(
                CultureInfo.InvariantCulture,
                SteamInviteConstants.TwitchRateLimitKeyFormat,
                twitchLogin
            );

            if (rateLimiter.TryAcquire(key, now))
            {
                sends.Add(
                    (
                        "Twitch",
                        SendWithGuardAsync(
                            () => sender.SendTwitchAsync(twitchLogin, message, cancellationToken),
                            $"Twitch {twitchLogin}",
                            invite,
                            target
                        )
                    )
                );
            }
            else
            {
                logger.LogDebug(
                    "Антифлуд: приглашение в лобби {LobbyId} для Twitch не отправлено",
                    invite.LobbyId
                );
            }
        }

        if (sends.Count == 0)
        {
            return;
        }

        var results = await Task.WhenAll(sends.Select(send => send.Task));
        var delivered = new List<string>();

        for (var index = 0; index < sends.Count; index++)
        {
            if (results[index])
            {
                delivered.Add(sends[index].Destination);
            }
        }

        if (delivered.Count == 0)
        {
            return;
        }

        activity.Log(
            new BusinessActivity
            {
                Category = SteamInviteConstants.ActivityCategory,
                Action = SteamInviteConstants.ForwardedAction,
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "system",
                SubjectType = "steam-target",
                SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                Summary =
                    $"Приглашение в лобби {invite.LobbyId} игры {invite.AppId} переслано: {string.Join(", ", delivered)}",
                Metadata = new Dictionary<string, string?>
                {
                    ["appId"] = invite.AppId.ToString(CultureInfo.InvariantCulture),
                    ["lobbyId"] = invite.LobbyId,
                    ["destination"] = string.Join(",", delivered),
                },
            }
        );
    }

    private async Task<bool> SendWithGuardAsync(
        Func<Task> send,
        string destination,
        SteamIncomingInvite invite,
        SteamTarget target
    )
    {
        try
        {
            await send();

            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Не удалось переслать приглашение в лобби {LobbyId} игры {AppId} в {Destination}",
                invite.LobbyId,
                invite.AppId,
                destination
            );

            activity.Log(
                new BusinessActivity
                {
                    Category = SteamInviteConstants.ActivityCategory,
                    Action = SteamInviteConstants.ForwardFailedAction,
                    Outcome = BusinessActivityOutcome.Failed,
                    Level = BusinessActivityLevel.Error,
                    ActorType = "system",
                    SubjectType = "steam-target",
                    SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                    Summary =
                        $"Не удалось переслать приглашение в лобби {invite.LobbyId} игры {invite.AppId} в {destination}",
                },
                ex
            );

            return false;
        }
    }

    private void LogFailure(SteamIncomingInvite invite, SteamTarget? target, Exception ex)
    {
        logger.LogError(
            ex,
            "Ошибка пересылки приглашения в лобби {LobbyId} игры {AppId}",
            invite.LobbyId,
            invite.AppId
        );

        activity.Log(
            new BusinessActivity
            {
                Category = SteamInviteConstants.ActivityCategory,
                Action = SteamInviteConstants.ForwardFailedAction,
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                ActorType = "system",
                SubjectType = target is null ? "steam-invite" : "steam-target",
                SubjectId =
                    target?.Id.ToString(CultureInfo.InvariantCulture) ?? invite.SenderSteamId64,
                Summary =
                    $"Не удалось переслать приглашение в лобби {invite.LobbyId} игры {invite.AppId}",
            },
            ex
        );
    }
}
