using System.Globalization;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Настройка сервиса из UI: аккаунт, стримеры, цели и разрешение ссылок.
/// </summary>
/// <remarks>
/// Контроллер остаётся тонким, а правила (существование стримера, формат
/// SteamID64, уникальность логина) собраны здесь и проверяются без HTTP.
/// </remarks>
public sealed class SteamSettingsService(
    ISteamAccountRepository accounts,
    ISteamStreamerRepository streamers,
    ISteamTargetRepository targets,
    ISteamProfileResolver profiles,
    ISteamSession session,
    ISteamServiceSettingsRepository serviceSettings,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<SteamSettingsService> logger
)
{
    public async Task<SteamSettingsDto> GetSettingsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var settings = await serviceSettings.GetAsync(cancellationToken);

        return new SteamSettingsDto(settings.ForwardLobbyInvites);
    }

    public async Task<SteamSettingsDto> UpdateSettingsAsync(
        SteamSettingsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.ForwardLobbyInvites is not bool forwardLobbyInvites)
        {
            throw new ArgumentException("Не указано поле forwardLobbyInvites.", nameof(request));
        }

        var settings = await serviceSettings.GetAsync(cancellationToken);

        settings.ForwardLobbyInvites = forwardLobbyInvites;
        await serviceSettings.SaveAsync(settings, cancellationToken);

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "settings-updated",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "steam-settings",
                SubjectId = settings.Id.ToString(CultureInfo.InvariantCulture),
                Summary = "настройки сервиса Steam обновлены",
            }
        );

        return new SteamSettingsDto(settings.ForwardLobbyInvites);
    }

    public async Task<SteamAccountDto?> GetAccountAsync(
        CancellationToken cancellationToken = default
    )
    {
        var account = await accounts.GetAsync(cancellationToken);

        return account is null ? null : SteamDtoMapper.ToDto(account);
    }

    public async Task<OperationResult> DeleteAccountAsync(
        CancellationToken cancellationToken = default
    )
    {
        await accounts.DeleteAsync(cancellationToken);

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-account",
                Action = "account-unlinked",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "steam-account",
                Summary = "учётная запись Steam отвязана",
            }
        );

        return OperationResult.Ok();
    }

    /// <summary>SteamID64 или ссылка на профиль — без Steam Web API key.</summary>
    public async Task<OperationResult<string>> ResolveAsync(
        string input,
        CancellationToken cancellationToken = default
    )
    {
        var steamId = await profiles.ResolveAsync(input, cancellationToken);

        return steamId is null
            ? OperationResult<string>.Fail(
                "Не удалось определить SteamID64 по введённому значению."
            )
            : OperationResult<string>.Ok(steamId);
    }

    public async Task<IReadOnlyList<SteamStreamerDto>> GetStreamersAsync(
        CancellationToken cancellationToken = default
    )
    {
        var list = await streamers.ListAsync(cancellationToken);

        return list.Select(SteamDtoMapper.ToDto).ToList();
    }

    public async Task<OperationResult<SteamStreamerDto>> CreateStreamerAsync(
        SteamStreamerRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.TwitchLogin))
        {
            return OperationResult<SteamStreamerDto>.Fail("Логин Twitch обязателен.");
        }

        var existing = await streamers.ListAsync(cancellationToken);

        if (
            existing.Any(item =>
                string.Equals(
                    item.TwitchLogin,
                    request.TwitchLogin,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
        {
            return OperationResult<SteamStreamerDto>.Fail(
                $"Стример {request.TwitchLogin} уже добавлен."
            );
        }

        var streamer = new SteamStreamer
        {
            TwitchLogin = request.TwitchLogin.Trim(),
            TwitchId = request.TwitchId,
            DiscordGuildId = request.DiscordGuildId,
            DiscordChannelId = request.DiscordChannelId,
            IsEnabled = request.IsEnabled,
        };

        var saved = await streamers.AddAsync(streamer, cancellationToken);

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "streamer-created",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "streamer",
                SubjectId = saved.Id.ToString(CultureInfo.InvariantCulture),
                Summary = "стример Steam добавлен",
            }
        );

        return OperationResult<SteamStreamerDto>.Ok(SteamDtoMapper.ToDto(saved));
    }

    public async Task<OperationResult<SteamStreamerDto>> UpdateStreamerAsync(
        long id,
        SteamStreamerRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var streamer = await streamers.GetAsync(id, cancellationToken);

        if (streamer is null)
        {
            return OperationResult<SteamStreamerDto>.Fail("Стример не найден.");
        }

        streamer.TwitchLogin = request.TwitchLogin.Trim();
        streamer.TwitchId = request.TwitchId;
        streamer.DiscordGuildId = request.DiscordGuildId;
        streamer.DiscordChannelId = request.DiscordChannelId;
        streamer.IsEnabled = request.IsEnabled;

        if (!await streamers.UpdateAsync(streamer, cancellationToken))
        {
            return OperationResult<SteamStreamerDto>.Fail("Стример не найден.");
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "streamer-updated",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "streamer",
                SubjectId = streamer.Id.ToString(CultureInfo.InvariantCulture),
                Summary = "настройки стримера Steam обновлены",
            }
        );

        return OperationResult<SteamStreamerDto>.Ok(SteamDtoMapper.ToDto(streamer));
    }

    public async Task<OperationResult> DeleteStreamerAsync(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        if (!await streamers.DeleteAsync(id, cancellationToken))
        {
            return OperationResult.Fail("Стример не найден.");
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "streamer-deleted",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "streamer",
                SubjectId = id.ToString(CultureInfo.InvariantCulture),
                Summary = "стример Steam удалён",
            }
        );

        return OperationResult.Ok();
    }

    public async Task<OperationResult<SteamTargetDto>> CreateTargetAsync(
        long streamerId,
        SteamTargetRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (await streamers.GetAsync(streamerId, cancellationToken) is null)
        {
            return OperationResult<SteamTargetDto>.Fail("Стример не найден.");
        }

        if (!IsSteamId64(request.SteamId64))
        {
            return OperationResult<SteamTargetDto>.Fail(
                "SteamID64 цели должен состоять из 17 цифр: разрешите ссылку через resolve."
            );
        }

        var target = new SteamTarget
        {
            StreamerId = streamerId,
            SteamId64 = request.SteamId64,
            DiscordUserId = request.DiscordUserId,
            AppIds = request.AppIds ?? [],
            IsEnabled = request.IsEnabled,
            MessageTemplate = request.MessageTemplate,
            SendNonJoinableLobbies = request.SendNonJoinableLobbies,
        };

        var saved = await targets.AddAsync(target, cancellationToken);

        logger.LogInformation(
            "Цель Steam {SteamId64} добавлена стримеру {StreamerId}",
            saved.SteamId64,
            streamerId
        );

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "target-created",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "target",
                SubjectId = saved.Id.ToString(CultureInfo.InvariantCulture),
                Summary = "цель Steam добавлена",
            }
        );

        ScheduleFriendInvite(saved);

        return OperationResult<SteamTargetDto>.Ok(SteamDtoMapper.ToDto(saved));
    }

    public async Task<OperationResult<SteamTargetDto>> UpdateTargetAsync(
        long id,
        SteamTargetRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var target = await targets.GetAsync(id, cancellationToken);

        if (target is null)
        {
            return OperationResult<SteamTargetDto>.Fail("Цель не найдена.");
        }

        if (!IsSteamId64(request.SteamId64))
        {
            return OperationResult<SteamTargetDto>.Fail(
                "SteamID64 цели должен состоять из 17 цифр: разрешите ссылку через resolve."
            );
        }

        var steamIdChanged = !string.Equals(
            target.SteamId64,
            request.SteamId64,
            StringComparison.Ordinal
        );

        target.SteamId64 = request.SteamId64;
        target.DiscordUserId = request.DiscordUserId;
        target.AppIds = request.AppIds ?? target.AppIds;
        target.IsEnabled = request.IsEnabled;
        target.MessageTemplate = request.MessageTemplate;
        target.SendNonJoinableLobbies = request.SendNonJoinableLobbies;
        target.UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime;

        if (!await targets.UpdateAsync(target, cancellationToken))
        {
            return OperationResult<SteamTargetDto>.Fail("Цель не найдена.");
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "target-updated",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "target",
                SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                Summary = "цель Steam обновлена",
            }
        );

        if (steamIdChanged)
        {
            ScheduleFriendInvite(target);
        }

        return OperationResult<SteamTargetDto>.Ok(SteamDtoMapper.ToDto(target));
    }

    public async Task<OperationResult<string>> InviteTargetAsync(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        var target = await targets.GetAsync(id, cancellationToken);

        if (target is null)
        {
            return OperationResult<string>.Fail("Цель не найдена.");
        }

        try
        {
            var result = await session.InviteFriendAsync(target.SteamId64, cancellationToken);
            LogFriendInvite(target, result, "admin");

            return result.Success
                ? OperationResult<string>.Ok(result.Message)
                : OperationResult<string>.Fail(result.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось отправить запрос в друзья Steam для цели {TargetId}",
                target.Id
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "steam-settings",
                    Action = "target-friend-invite",
                    Outcome = BusinessActivityOutcome.Failed,
                    Level = BusinessActivityLevel.Error,
                    ActorType = "admin",
                    SubjectType = "target",
                    SubjectId = target.Id.ToString(CultureInfo.InvariantCulture),
                    Summary = "не удалось отправить запрос в друзья Steam для цели",
                },
                ex
            );

            return OperationResult<string>.Fail("Не удалось отправить запрос в друзья.");
        }
    }

    public async Task<OperationResult> DeleteTargetAsync(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        if (!await targets.DeleteAsync(id, cancellationToken))
        {
            return OperationResult.Fail("Цель не найдена.");
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "target-deleted",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "target",
                SubjectId = id.ToString(CultureInfo.InvariantCulture),
                Summary = "цель Steam удалена",
            }
        );

        return OperationResult.Ok();
    }

    private void ScheduleFriendInvite(SteamTarget target)
    {
        var steamId64 = target.SteamId64;
        var targetId = target.Id;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await session.InviteFriendAsync(steamId64, CancellationToken.None);
                LogFriendInvite(targetId, steamId64, result, "system");
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Не удалось отправить запрос в друзья Steam для цели {TargetId}",
                    targetId
                );
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "steam-settings",
                        Action = "target-friend-invite",
                        Outcome = BusinessActivityOutcome.Failed,
                        Level = BusinessActivityLevel.Error,
                        ActorType = "system",
                        SubjectType = "target",
                        SubjectId = targetId.ToString(CultureInfo.InvariantCulture),
                        Summary = "не удалось отправить запрос в друзья Steam для цели",
                    },
                    ex
                );
            }
        });
    }

    private void LogFriendInvite(
        SteamTarget target,
        SteamFriendInviteResult result,
        string actorType
    ) => LogFriendInvite(target.Id, target.SteamId64, result, actorType);

    private void LogFriendInvite(
        long targetId,
        string steamId64,
        SteamFriendInviteResult result,
        string actorType
    )
    {
        if (result.Success)
        {
            logger.LogInformation(
                "Запрос в друзья Steam для цели {TargetId} ({SteamId64}): {Message}",
                targetId,
                steamId64,
                result.Message
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "steam-settings",
                    Action = "target-friend-invite",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = actorType,
                    SubjectType = "target",
                    SubjectId = targetId.ToString(CultureInfo.InvariantCulture),
                    Summary = $"запрос в друзья Steam для цели: {result.Message}",
                }
            );

            return;
        }

        logger.LogWarning(
            "Запрос в друзья Steam для цели {TargetId} ({SteamId64}) не отправлен: {Message}",
            targetId,
            steamId64,
            result.Message
        );
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-settings",
                Action = "target-friend-invite",
                Outcome = BusinessActivityOutcome.Rejected,
                ActorType = actorType,
                SubjectType = "target",
                SubjectId = targetId.ToString(CultureInfo.InvariantCulture),
                Summary = $"запрос в друзья Steam для цели не отправлен: {result.Message}",
            }
        );
    }

    private static bool IsSteamId64(string? value) =>
        value is { Length: 17 } && value.All(char.IsAsciiDigit);
}
