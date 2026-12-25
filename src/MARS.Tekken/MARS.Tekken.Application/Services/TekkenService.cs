using System.Globalization;
using MARS.Shared.Constants.Tekken;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace MARS.Tekken.Application.Services;

/// <summary>Сценарии слежки за Tekken ID и расчёт статистики за 24 часа.</summary>
public sealed class TekkenService(
    ITekkenRepository repository,
    ITekkenApiClient api,
    ISteamProfileClient steamProfiles,
    TekkenPollSignal signal,
    IBusinessActivityLogger activity,
    TimeProvider timeProvider,
    ILogger<TekkenService> logger
)
{
    private static readonly TimeSpan StatsWindow = TimeSpan.FromHours(24);
    private readonly SemaphoreSlim _mutationGate = new(1, 1);

    private sealed record SelectedCharacter(string CharaId, int Rank, int RankPoint);

    public async Task<TekkenStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var settings = await repository.GetSettingsAsync(cancellationToken);
        var target = await repository.GetTargetAsync(cancellationToken);

        return await BuildStatusAsync(settings, target, cancellationToken);
    }

    public async Task<TekkenOverlayDto> GetOverlayAsync(
        CancellationToken cancellationToken = default
    )
    {
        var target = await repository.GetTargetAsync(cancellationToken);

        if (target is null)
        {
            return new TekkenOverlayDto();
        }

        var stats = await BuildStatsAsync(target, cancellationToken);

        return new TekkenOverlayDto
        {
            IsTracking = true,
            Target = ToTargetDto(target),
            Stats = stats,
            ErrorMessage = target.LastError,
            LastSuccessAtUtc = target.LastSuccessAtUtc,
        };
    }

    public async Task<OperationResult<TekkenTargetPreviewDto>> PreviewAsync(
        string? tekkenId,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = TekkenId.Normalize(tekkenId);

        if (!TekkenId.IsValid(normalized))
        {
            return OperationResult<TekkenTargetPreviewDto>.Fail(
                "Tekken ID должен состоять из 12 букв и цифр (дефисы можно не вводить)."
            );
        }

        try
        {
            var preview = await BuildPreviewAsync(normalized, cancellationToken);

            return OperationResult<TekkenTargetPreviewDto>.Ok(preview);
        }
        catch (Exception ex) when (ex is TekkenApiException or TekkenSteamException)
        {
            return OperationResult<TekkenTargetPreviewDto>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<TekkenStatusDto>> ConfirmAsync(
        string? tekkenId,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = TekkenId.Normalize(tekkenId);

        if (!TekkenId.IsValid(normalized))
        {
            return OperationResult<TekkenStatusDto>.Fail(
                "Tekken ID должен состоять из 12 букв и цифр (дефисы можно не вводить)."
            );
        }

        await _mutationGate.WaitAsync(cancellationToken);
        try
        {
            TekkenTargetPreviewDto preview;

            try
            {
                preview = await BuildPreviewAsync(normalized, cancellationToken);
            }
            catch (Exception ex) when (ex is TekkenApiException or TekkenSteamException)
            {
                return OperationResult<TekkenStatusDto>.Fail(ex.Message);
            }

            await repository.ClearTargetAndDataAsync(cancellationToken);

            var now = timeProvider.GetUtcNow();
            var target = new TrackedTarget
            {
                PolarisId = preview.TekkenId,
                DisplayTekkenId = preview.DisplayTekkenId,
                PlayerName = preview.PlayerName,
                Platform = preview.Platform,
                PlatformLabel = preview.PlatformLabel,
                SteamId64 = preview.SteamId64,
                SteamNickname = preview.SteamNickname,
                AvatarUrl = preview.AvatarUrl,
                MainCharaId = preview.MainCharaId,
                MainCharaName = preview.MainCharaName,
                MainCharaRank = preview.MainCharaRank,
                MainCharaRankName = preview.MainCharaRankName,
                MainCharaRankPoint = preview.MainCharaRankPoint,
                TekkenPower = preview.TekkenPower,
                BaselineCharaId = preview.MainCharaId,
                BaselineRankPoint = preview.MainCharaRankPoint,
                TrackingStartedAtUtc = now,
                LastSuccessAtUtc = now,
            };

            await repository.SaveTargetAsync(target, cancellationToken);
            await PollCoreAsync(recordPoints: false, cancellationToken);

            activity.Log(
                new BusinessActivity
                {
                    Category = "tekken-tracking",
                    Action = "target-confirmed",
                    Summary = $"Слежка запущена за Tekken ID {target.DisplayTekkenId}",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "admin",
                    SubjectType = "target",
                    SubjectId = target.PolarisId,
                }
            );

            signal.Notify();

            var saved = await repository.GetTargetAsync(cancellationToken);
            var settings = await repository.GetSettingsAsync(cancellationToken);

            return OperationResult<TekkenStatusDto>.Ok(
                await BuildStatusAsync(settings, saved, cancellationToken)
            );
        }
        finally
        {
            _mutationGate.Release();
        }
    }

    public async Task<OperationResult<TekkenStatusDto>> DeleteTargetAsync(
        CancellationToken cancellationToken = default
    )
    {
        await _mutationGate.WaitAsync(cancellationToken);
        try
        {
            var target = await repository.GetTargetAsync(cancellationToken);
            await repository.ClearTargetAndDataAsync(cancellationToken);

            if (target is not null)
            {
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-tracking",
                        Action = "target-cleared",
                        Summary = $"Слежка остановлена, данные {target.DisplayTekkenId} очищены",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "admin",
                        SubjectType = "target",
                        SubjectId = target.PolarisId,
                    }
                );
            }

            signal.Notify();

            var settings = await repository.GetSettingsAsync(cancellationToken);
            return OperationResult<TekkenStatusDto>.Ok(
                await BuildStatusAsync(settings, null, cancellationToken)
            );
        }
        finally
        {
            _mutationGate.Release();
        }
    }

    public async Task<OperationResult<TekkenStatusDto>> SetPollIntervalAsync(
        int pollIntervalSeconds,
        CancellationToken cancellationToken = default
    )
    {
        if (
            pollIntervalSeconds < TrackerSettingsConstants.MinPollIntervalSeconds
            || pollIntervalSeconds > TrackerSettingsConstants.MaxPollIntervalSeconds
        )
        {
            return OperationResult<TekkenStatusDto>.Fail(
                $"Интервал опроса должен быть от {TrackerSettingsConstants.MinPollIntervalSeconds} до {TrackerSettingsConstants.MaxPollIntervalSeconds} секунд."
            );
        }

        var settings = await repository.GetSettingsAsync(cancellationToken);
        var previousInterval = settings.PollIntervalSeconds;
        settings.PollIntervalSeconds = pollIntervalSeconds;
        await repository.SaveSettingsAsync(settings, cancellationToken);
        signal.Notify();

        if (previousInterval != pollIntervalSeconds)
        {
            activity.Log(
                new BusinessActivity
                {
                    Category = "tekken-tracking",
                    Action = "poll-interval-changed",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "admin",
                    SubjectType = "settings",
                    SubjectId = "tekken",
                    Summary =
                        $"интервал опроса Tekken изменён с {previousInterval} на {pollIntervalSeconds} секунд",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["old"] = previousInterval.ToString(CultureInfo.InvariantCulture),
                        ["new"] = pollIntervalSeconds.ToString(CultureInfo.InvariantCulture),
                    },
                }
            );
        }

        return OperationResult<TekkenStatusDto>.Ok(await GetStatusAsync(cancellationToken));
    }

    public async Task<OperationResult<TekkenStatusDto>> RefreshAsync(
        CancellationToken cancellationToken = default
    )
    {
        await _mutationGate.WaitAsync(cancellationToken);
        try
        {
            var target = await repository.GetTargetAsync(cancellationToken);

            if (target is null)
            {
                return OperationResult<TekkenStatusDto>.Fail("Цель слежки ещё не выбрана.");
            }

            activity.Log(
                new BusinessActivity
                {
                    Category = "tekken-tracking",
                    Action = "refresh-requested",
                    Outcome = BusinessActivityOutcome.Accepted,
                    ActorType = "admin",
                    SubjectType = "target",
                    SubjectId = target.PolarisId,
                    Summary = "запрошено обновление статистики Tekken",
                }
            );

            await PollCoreAsync(recordPoints: true, cancellationToken);

            var settings = await repository.GetSettingsAsync(cancellationToken);
            var saved = await repository.GetTargetAsync(cancellationToken);

            return OperationResult<TekkenStatusDto>.Ok(
                await BuildStatusAsync(settings, saved, cancellationToken)
            );
        }
        finally
        {
            _mutationGate.Release();
        }
    }

    /// <summary>Один шаг опроса; вызывается фоновым воркером.</summary>
    public async Task PollAsync(CancellationToken cancellationToken = default)
    {
        await _mutationGate.WaitAsync(cancellationToken);
        try
        {
            var target = await repository.GetTargetAsync(cancellationToken);

            if (target is not null)
            {
                await PollCoreAsync(recordPoints: true, cancellationToken);
            }
        }
        finally
        {
            _mutationGate.Release();
        }
    }

    private async Task<TekkenTargetPreviewDto> BuildPreviewAsync(
        string polarisId,
        CancellationToken cancellationToken
    )
    {
        // 601 принимает только числовой userId, поэтому Tekken ID сначала резолвится.
        var userId = await api.ResolveUserIdAsync(polarisId, cancellationToken);
        var profile = await api.GetProfileAsync(userId, cancellationToken);
        var platform = profile.Platform ?? 0;
        var steamId = platform == 3 ? profile.PUserId ?? profile.OnlineId : null;
        SteamPublicProfile? steam = null;

        if (platform == 3 && !string.IsNullOrWhiteSpace(steamId))
        {
            steam = await steamProfiles.GetPublicProfileAsync(steamId, cancellationToken);
        }

        return new TekkenTargetPreviewDto
        {
            TekkenId = polarisId,
            DisplayTekkenId = TekkenId.Format(polarisId),
            PlayerName = string.IsNullOrWhiteSpace(profile.PlayerName)
                ? steam?.Nickname ?? polarisId
                : profile.PlayerName,
            Platform = platform,
            PlatformLabel = TekkenCatalog.PlatformLabel(platform),
            SteamId64 = steamId,
            SteamNickname = steam?.Nickname,
            AvatarUrl = steam?.AvatarUrl,
            MainCharaId = profile.MainCharaId,
            MainCharaName = TekkenCatalog.CharacterName(profile.MainCharaId),
            MainCharaRank = profile.MainCharaRank,
            MainCharaRankName = TekkenCatalog.RankName(profile.MainCharaRank),
            MainCharaRankPoint = profile.MainCharaRankPoint,
            TekkenPower = profile.TekkenPower,
        };
    }

    private async Task PollCoreAsync(bool recordPoints, CancellationToken cancellationToken)
    {
        var target = await repository.GetTargetAsync(cancellationToken);

        if (target is null)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var hadError = !string.IsNullOrWhiteSpace(target.LastError);
        target.LastPolledAtUtc = now;

        try
        {
            var history = await api.GetRankedHistoryAsync(target.PolarisId, cancellationToken);
            var userId = await api.ResolveUserIdAsync(target.PolarisId, cancellationToken);
            var profile = await api.GetProfileAsync(userId, cancellationToken);
            var known = await repository.GetKnownBattleIdsAsync(
                target.PolarisId,
                cancellationToken
            );
            var cutoff = now - StatsWindow;
            var effectiveProfile = await ResolveEffectiveProfileAsync(
                target,
                profile,
                history,
                cutoff,
                cancellationToken
            );

            var newBattles = history
                .Where(record => record.BattleAtUtc >= cutoff)
                .Where(record => !known.Contains(record.BattleId))
                .GroupBy(record => record.BattleId, StringComparer.Ordinal)
                .Select(group => group.First())
                .Select(record => new RankedBattle
                {
                    BattleId = record.BattleId,
                    PolarisId = target.PolarisId,
                    BattleAtUtc = record.BattleAtUtc,
                    IsWin = record.IsWin,
                    CharaId = record.CharaId,
                    OpponentPolarisId = record.OpponentPolarisId,
                    OpponentName = record.OpponentName,
                })
                .ToList();

            RankPointChange? pointChange = null;
            var previousCharacterId = target.BaselineCharaId;
            var characterChanged = false;

            if (recordPoints)
            {
                if (
                    !string.Equals(
                        target.BaselineCharaId,
                        effectiveProfile.MainCharaId,
                        StringComparison.Ordinal
                    )
                )
                {
                    // Персонаж сменился: разница между персонажами — не очки ранга.
                    characterChanged = true;
                    target.BaselineCharaId = effectiveProfile.MainCharaId;
                    target.BaselineRankPoint = effectiveProfile.MainCharaRankPoint;
                }
                else if (
                    target.BaselineRankPoint is not null
                    && effectiveProfile.MainCharaRankPoint is not null
                    && target.BaselineRankPoint != effectiveProfile.MainCharaRankPoint
                )
                {
                    var delta =
                        effectiveProfile.MainCharaRankPoint.Value - target.BaselineRankPoint.Value;

                    pointChange = new RankPointChange
                    {
                        PolarisId = target.PolarisId,
                        Delta = delta,
                        CharaId = effectiveProfile.MainCharaId,
                        ObservedAtUtc = now,
                        BattleId = newBattles.Count == 1 ? newBattles[0].BattleId : null,
                        Kind = newBattles.Count switch
                        {
                            1 => "single",
                            > 1 => "batch",
                            _ => "profile",
                        },
                    };

                    target.BaselineRankPoint = effectiveProfile.MainCharaRankPoint;
                }
            }
            else
            {
                target.BaselineCharaId = effectiveProfile.MainCharaId;
                target.BaselineRankPoint = effectiveProfile.MainCharaRankPoint;
            }

            ApplyProfile(target, effectiveProfile);
            target.LastSuccessAtUtc = now;
            target.LastError = null;

            await repository.SavePollResultAsync(
                target,
                newBattles,
                pointChange,
                cancellationToken
            );

            if (newBattles.Count > 0)
            {
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-tracking",
                        Action = "battles-recorded",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "target",
                        SubjectId = target.PolarisId,
                        Summary = $"записано новых боёв: {newBattles.Count}",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["count"] = newBattles.Count.ToString(CultureInfo.InvariantCulture),
                        },
                    }
                );
            }

            if (pointChange is not null)
            {
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-tracking",
                        Action = "rank-points-changed",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "target",
                        SubjectId = target.PolarisId,
                        Summary =
                            $"очки ранга изменились на {pointChange.Delta.ToString("+0;-0;0", CultureInfo.InvariantCulture)}",
                        Metadata = new Dictionary<string, string?> { ["kind"] = pointChange.Kind },
                    }
                );
            }

            if (characterChanged)
            {
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-tracking",
                        Action = "character-changed",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "target",
                        SubjectId = target.PolarisId,
                        Summary = "персонаж Tekken изменён",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["previous"] = previousCharacterId,
                            ["current"] = effectiveProfile.MainCharaId,
                        },
                    }
                );
            }

            if (hadError)
            {
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-tracking",
                        Action = "poll-recovered",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "target",
                        SubjectId = target.PolarisId,
                        Summary = "опрос Tekken ID восстановлен после ошибки",
                    }
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is TekkenApiException or TekkenSteamException)
        {
            target.LastError = ex.Message;
            await repository.SaveTargetAsync(target, CancellationToken.None);
            logger.LogWarning(ex, "Опрос Tekken ID {PolarisId} не выполнен", target.PolarisId);

            if (!hadError)
            {
                LogPollFailed(target, ex, "api");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            target.LastError = "Не удалось получить данные из Tekken API. Попробуйте позже.";
            await repository.SaveTargetAsync(target, CancellationToken.None);
            logger.LogError(ex, "Ошибка опроса Tekken ID {PolarisId}", target.PolarisId);

            if (!hadError)
            {
                LogPollFailed(target, ex, "system");
            }
        }
    }

    private void LogPollFailed(TrackedTarget target, Exception exception, string reason)
    {
        activity.Log(
            new BusinessActivity
            {
                Category = "tekken-tracking",
                Action = "poll-failed",
                Outcome = BusinessActivityOutcome.Failed,
                ActorType = "system",
                SubjectType = "target",
                SubjectId = target.PolarisId,
                Summary = "опрос Tekken ID завершился ошибкой",
                Level = BusinessActivityLevel.Error,
                Metadata = new Dictionary<string, string?> { ["reason"] = reason },
            },
            exception
        );
    }

    private async Task<TekkenProfile> ResolveEffectiveProfileAsync(
        TrackedTarget target,
        TekkenProfile profile,
        IReadOnlyList<TekkenBattleRecord> history,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken
    )
    {
        var lastBattle = history
            .Where(record =>
                record.BattleAtUtc >= cutoff && !string.IsNullOrWhiteSpace(record.CharaId)
            )
            .OrderByDescending(record => record.BattleAtUtc)
            .ThenByDescending(record => record.BattleId, StringComparer.Ordinal)
            .FirstOrDefault();
        var lastCharaId = lastBattle?.CharaId;

        if (
            string.IsNullOrWhiteSpace(lastCharaId)
            || string.Equals(lastCharaId, profile.MainCharaId, StringComparison.Ordinal)
        )
        {
            return profile;
        }

        var selected = await TryGetCharacterFromOwnSummaryAsync(
            target,
            profile,
            lastCharaId,
            cancellationToken
        );

        return selected is null
            ? profile
            : profile with
            {
                MainCharaId = selected.CharaId,
                MainCharaRank = selected.Rank,
                MainCharaRankPoint = selected.RankPoint,
            };
    }

    private async Task<SelectedCharacter?> TryGetCharacterFromOwnSummaryAsync(
        TrackedTarget target,
        TekkenProfile profile,
        string charaId,
        CancellationToken cancellationToken
    )
    {
        var pUserId = profile.PUserId ?? target.SteamId64;

        if (string.IsNullOrWhiteSpace(pUserId))
        {
            return null;
        }

        TekkenOwnSummary summary;

        try
        {
            summary = await api.GetOwnSummaryAsync(pUserId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось получить сводку персонажей Tekken для {PolarisId}",
                target.PolarisId
            );
            return null;
        }

        if (!string.Equals(summary.PolarisId, target.PolarisId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var character = summary.Characters.FirstOrDefault(item =>
            string.Equals(item.CharaId, charaId, StringComparison.Ordinal)
        );

        return character is { Rank: not null, RankPoint: not null }
            ? new SelectedCharacter(
                character.CharaId,
                character.Rank.Value,
                character.RankPoint.Value
            )
            : null;
    }

    private static void ApplyProfile(TrackedTarget target, TekkenProfile profile)
    {
        if (!string.IsNullOrWhiteSpace(profile.PlayerName))
        {
            target.PlayerName = profile.PlayerName;
        }

        target.MainCharaId = profile.MainCharaId;
        target.MainCharaName = TekkenCatalog.CharacterName(profile.MainCharaId);
        target.MainCharaRank = profile.MainCharaRank;
        target.MainCharaRankName = TekkenCatalog.RankName(profile.MainCharaRank);
        target.MainCharaRankPoint = profile.MainCharaRankPoint;
        target.TekkenPower = profile.TekkenPower;
    }

    private async Task<TekkenStatusDto> BuildStatusAsync(
        TrackerSettings settings,
        TrackedTarget? target,
        CancellationToken cancellationToken
    )
    {
        if (target is null)
        {
            return new TekkenStatusDto
            {
                PollIntervalSeconds = settings.PollIntervalSeconds,
                IsTracking = false,
            };
        }

        return new TekkenStatusDto
        {
            Target = ToTargetDto(target),
            PollIntervalSeconds = settings.PollIntervalSeconds,
            IsTracking = true,
            ErrorMessage = target.LastError,
            LastSuccessAtUtc = target.LastSuccessAtUtc,
            Stats = await BuildStatsAsync(target, cancellationToken),
        };
    }

    private async Task<TekkenStatsDto> BuildStatsAsync(
        TrackedTarget target,
        CancellationToken cancellationToken
    )
    {
        var cutoff = timeProvider.GetUtcNow() - StatsWindow;
        var battles = await repository.GetBattlesSinceAsync(
            target.PolarisId,
            cutoff,
            cancellationToken
        );
        var changes = await repository.GetPointChangesSinceAsync(
            target.PolarisId,
            cutoff,
            cancellationToken
        );

        var wins = battles.Count(battle => battle.IsWin);
        var losses = battles.Count - wins;
        var gained = changes.Where(change => change.Delta > 0).Sum(change => (long)change.Delta);
        var lost = changes.Where(change => change.Delta < 0).Sum(change => (long)-change.Delta);

        return new TekkenStatsDto
        {
            Wins = wins,
            Losses = losses,
            PointsGained = gained,
            PointsLost = lost,
            PointsBalance = gained - lost,
            CurrentRank = target.MainCharaRank,
            CurrentRankName = target.MainCharaRankName,
            CurrentRankPoint = target.MainCharaRankPoint,
        };
    }

    private static TekkenTargetDto ToTargetDto(TrackedTarget target) =>
        new()
        {
            TekkenId = target.PolarisId,
            DisplayTekkenId = target.DisplayTekkenId,
            PlayerName = target.PlayerName,
            SteamNickname = target.SteamNickname,
            Platform = target.Platform,
            PlatformLabel = target.PlatformLabel,
            AvatarUrl = target.AvatarUrl,
            MainCharaId = target.MainCharaId,
            MainCharaName = target.MainCharaName,
            MainCharaRank = target.MainCharaRank,
            MainCharaRankName = target.MainCharaRankName,
            MainCharaRankPoint = target.MainCharaRankPoint,
        };
}
