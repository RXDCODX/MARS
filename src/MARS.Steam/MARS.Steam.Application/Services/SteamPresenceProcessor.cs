using System.Collections.Concurrent;
using System.Globalization;
using MARS.Shared.Constants.Steam;
using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Обработка снимка presence: фильтр, дедупликация, маршрут и отправка.
/// </summary>
/// <remarks>
/// Класс не знает ни Steam, ни gRPC: всё внешнее — порты. Поэтому правила
/// (фильтр приложения, дедуп, антифлуд, закрытие лобби) проверяются тестами
/// без сети и контейнеров.
/// </remarks>
public sealed class SteamPresenceProcessor(
    ISteamTargetRepository targets,
    ISteamMessageSender sender,
    ISteamAppNameResolver appNames,
    ISteamLobbyDetailsProvider lobbies,
    IOutboundRateLimiter rateLimiter,
    ISteamStateNotifier notifier,
    ISteamTargetStateFactory states,
    IBusinessActivityLogger activity,
    TimeProvider timeProvider,
    ILogger<SteamPresenceProcessor> logger
) : ISteamPresenceProcessor
{
    /// <summary>Пропущенные незаходимые лобби: ключ — цель, значение — lobby_id.</summary>
    private readonly ConcurrentDictionary<long, string> _skippedLobbies = new();

    /// <summary>Цели, у которых проверка голосового канала сейчас недоступна.</summary>
    private readonly ConcurrentDictionary<long, byte> _voiceUnavailable = new();

    public async Task ProcessAsync(
        IReadOnlyList<SteamTarget> targetsToProcess,
        IReadOnlyList<SteamPresence> presences,
        CancellationToken cancellationToken = default
    )
    {
        var known = presences
            .GroupBy(presence => presence.SteamId64, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);

        foreach (var target in targetsToProcess)
        {
            try
            {
                await ProcessTargetAsync(target, known, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Одна цель не должна останавливать остальные: лобби соседа
                // приходит в том же тике.
                logger.LogError(
                    ex,
                    "Ошибка обработки presence цели {SteamId64} ({TargetId})",
                    target.SteamId64,
                    target.Id
                );
            }
        }
    }

    private async Task ProcessTargetAsync(
        SteamTarget target,
        IReadOnlyDictionary<string, SteamPresence> known,
        CancellationToken cancellationToken
    )
    {
        if (!target.IsEnabled || !target.Streamer.IsEnabled || target.AppIds.Length == 0)
        {
            return;
        }

        if (!known.TryGetValue(target.SteamId64, out var presence))
        {
            // Steam ещё не сказал ничего об этой цели. Это «неизвестно», а не
            // «вышел»: иначе первый тик после старта слал бы «лобби закрыто».
            logger.LogDebug("Presence цели {SteamId64} неизвестен", target.SteamId64);

            return;
        }

        var inLobby =
            presence.AppId != 0
            && target.AppIds.Contains(presence.AppId)
            && !string.IsNullOrWhiteSpace(presence.LobbyId);

        if (!inLobby)
        {
            await CloseLobbyAsync(target, cancellationToken);

            return;
        }

        if (
            target.LastAppId == presence.AppId
            && string.Equals(target.LastLobbyId, presence.LobbyId, StringComparison.Ordinal)
        )
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var lobbyId = presence.LobbyId!;

        // Пропущенное незаходимое лобби второй раз у Steam не спрашиваем:
        // опрос каждые 5 секунд дал бы около 720 запросов в час на цель.
        // Смена lobby_id — новое лобби, и для него вопрос задаётся заново.
        if (_skippedLobbies.TryGetValue(target.Id, out var skipped))
        {
            if (string.Equals(skipped, lobbyId, StringComparison.Ordinal))
            {
                return;
            }

            _skippedLobbies.TryRemove(target.Id, out _);
        }

        var details = await lobbies.GetAsync(presence.AppId, lobbyId, cancellationToken);

        if (!target.SendNonJoinableLobbies && details?.Joinable == false)
        {
            _skippedLobbies[target.Id] = lobbyId;

            logger.LogInformation(
                "Лобби {LobbyId} игры {AppId} незаходимо, цель {TargetId} его пропускает",
                lobbyId,
                presence.AppId,
                target.Id
            );

            return;
        }

        var inVoice = SteamRoutePolicy.NeedsVoiceCheck(target.Streamer, target)
            ? await sender.IsUserInVoiceAsync(
                target.Streamer.DiscordGuildId!,
                target.DiscordUserId!,
                cancellationToken
            )
            : null;

        if (inVoice is not null && _voiceUnavailable.TryRemove(target.Id, out _))
        {
            logger.LogInformation(
                "Проверка голосового канала Discord снова доступна для цели {TargetId}",
                target.Id
            );
        }

        var route = SteamRoutePolicy.Resolve(target.Streamer, target, inVoice);

        switch (route.Outcome)
        {
            case SteamRouteOutcome.VoiceCheckFailed:
                // Согласованное поведение: без ответа Discord не угадываем
                // канал. Журнал пишется на переходе, а не каждый тик: иначе
                // недоступность Discord заливала бы лог каждые 5 секунд.
                if (_voiceUnavailable.TryAdd(target.Id, 0))
                {
                    logger.LogError(
                        "Проверка голосового канала недоступна для цели {TargetId}; сообщение не отправлено",
                        target.Id
                    );

                    activity.Log(
                        new BusinessActivity
                        {
                            Category = "steam-presence",
                            Action = "voice-check-failed",
                            Summary =
                                "Проверка голосового канала Discord недоступна, сообщение пропущено",
                            Outcome = BusinessActivityOutcome.Failed,
                            Level = BusinessActivityLevel.Error,
                            SubjectType = "steam-target",
                            SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                        }
                    );
                }

                return;

            case SteamRouteOutcome.Skip:
                logger.LogDebug("Для цели {TargetId} нет канала назначения", target.Id);

                return;
        }

        if (!rateLimiter.TryAcquire(route.Destination!, now))
        {
            logger.LogDebug("Антифлуд: сообщение в {Destination} отложено", route.Destination);

            return;
        }

        var context = await BuildContextAsync(
            target,
            presence.AppId,
            lobbyId,
            details,
            cancellationToken
        );

        await SendAsync(
            route,
            SteamMessageFormatter.Format(target.MessageTemplate, context),
            cancellationToken
        );

        await PersistAsync(
            target,
            presence.AppId,
            lobbyId,
            route.Destination,
            now,
            cancellationToken
        );

        activity.Log(
            new BusinessActivity
            {
                Category = "steam-presence",
                Action = "lobby-detected",
                Summary =
                    $"Лобби {lobbyId} игры {presence.AppId} найдено, ссылка отправлена в {route.Destination}",
                Outcome = BusinessActivityOutcome.Succeeded,
                SubjectType = "steam-target",
                SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                Metadata = new Dictionary<string, string?>
                {
                    ["appId"] = presence.AppId.ToString(CultureInfo.InvariantCulture),
                    ["lobbyId"] = lobbyId,
                    ["destination"] = route.Destination,
                },
            }
        );
    }

    /// <summary>
    /// Лобби больше нет: сообщение уходит в тот же канал, куда ушло прошлое.
    /// </summary>
    /// <remarks>
    /// Смена <c>lobby_id</c> сюда не попадает — это новое лобби, и оно
    /// обрабатывается как открытие.
    /// </remarks>
    private async Task CloseLobbyAsync(SteamTarget target, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(target.LastLobbyId))
        {
            return;
        }

        var lobbyId = target.LastLobbyId;
        var now = timeProvider.GetUtcNow();
        var route = SteamRoutePolicy.ParseDestination(target.LastDestination);

        _skippedLobbies.TryRemove(target.Id, out _);

        if (route is null || !route.CanSend)
        {
            // Предыдущее сообщение никуда не ушло (или канал неизвестен):
            // закрывать нечего, но состояние очистить нужно.
            await PersistAsync(target, null, null, null, now, cancellationToken);

            return;
        }

        if (!rateLimiter.TryAcquire(route.Destination!, now))
        {
            return;
        }

        var appId = target.LastAppId ?? 0;
        var game = await ResolveGameAsync(appId, cancellationToken);

        var context = new SteamMessageContext(
            game,
            appId == 0 ? string.Empty : appId.ToString(CultureInfo.InvariantCulture),
            lobbyId,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            "закрыто"
        );

        // Закрытие всегда рендерится своим текстом, без ссылки и без
        // пользовательского шаблона открытия: иначе «{game}: лобби открыто —
        // {link}» превращалось бы в «CS2: лобби открыто — ».
        var template = SteamMessageFormatterConstants.DefaultLobbyClosedTemplate;

        await SendAsync(route, SteamMessageFormatter.Format(template, context), cancellationToken);

        await PersistAsync(target, null, null, null, now, cancellationToken);

        activity.Log(
            new BusinessActivity
            {
                Category = "steam-presence",
                Action = "lobby-closed",
                Summary = $"Лобби {lobbyId} игры {appId} закрыто",
                Outcome = BusinessActivityOutcome.Succeeded,
                SubjectType = "steam-target",
                SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                Metadata = new Dictionary<string, string?> { ["destination"] = route.Destination },
            }
        );
    }

    private async Task<SteamMessageContext> BuildContextAsync(
        SteamTarget target,
        int appId,
        string lobbyId,
        SteamLobbyDetails? details,
        CancellationToken cancellationToken
    )
    {
        var game = await ResolveGameAsync(appId, cancellationToken);

        var role = details?.OwnerSteamId64 switch
        {
            null => string.Empty,
            var owner when string.Equals(owner, target.SteamId64, StringComparison.Ordinal) =>
                "владелец",
            _ => "участник",
        };

        var status = details?.Joinable switch
        {
            true => "открыто",
            false => "только для приглашённых",
            null => "неизвестен",
        };

        return new SteamMessageContext(
            game,
            appId.ToString(CultureInfo.InvariantCulture),
            lobbyId,
            SteamLobbyLink.Build(appId, lobbyId, details?.OwnerSteamId64 ?? target.SteamId64),
            role,
            details is null
                ? string.Empty
                : details.MemberCount.ToString(CultureInfo.InvariantCulture),
            details is null || details.MaxMembers <= 0
                ? string.Empty
                : details.MaxMembers.ToString(CultureInfo.InvariantCulture),
            status
        );
    }

    private async Task<string> ResolveGameAsync(int appId, CancellationToken cancellationToken)
    {
        if (appId == 0)
        {
            return string.Empty;
        }

        // Справочник не ответил — в сообщении остаётся appid: ссылка важнее
        // названия игры.
        return await appNames.ResolveAsync(appId, cancellationToken)
            ?? appId.ToString(CultureInfo.InvariantCulture);
    }

    private async Task SendAsync(
        SteamRoute route,
        string message,
        CancellationToken cancellationToken
    )
    {
        var destination = SteamRoutePolicy.Value(route.Destination!);

        if (route.Outcome == SteamRouteOutcome.Discord)
        {
            await sender.SendDiscordAsync(destination, message, cancellationToken);
        }
        else
        {
            await sender.SendTwitchAsync(destination, message, cancellationToken);
        }
    }

    private async Task PersistAsync(
        SteamTarget target,
        int? appId,
        string? lobbyId,
        string? destination,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        target.LastAppId = appId;
        target.LastLobbyId = lobbyId;
        target.LastDestination = destination;
        target.UpdatedAtUtc = now.UtcDateTime;

        await targets.UpdateAsync(target, cancellationToken);
        await notifier.TargetStateChangedAsync(states.Create(target), cancellationToken);
    }
}
