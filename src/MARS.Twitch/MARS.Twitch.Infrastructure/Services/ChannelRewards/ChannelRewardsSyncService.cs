using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Grpc.Core;
using MARS.Alerts.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TwitchLib.Api.Helix.Models.ChannelPoints;
using TwitchLib.Api.Helix.Models.ChannelPoints.CreateCustomReward;

namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

[ExcludeFromCodeCoverage]
public class ChannelRewardsSyncService(
    ChannelRewardsService channelRewardsService,
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IMarsGrpcClient grpcClient,
    IOptions<TwitchRewardsOptions> options,
    ITelegramRewardNotifier? telegramNotifier,
    IBusinessActivityLogger businessActivity,
    ILogger<ChannelRewardsSyncService> logger
) : BackgroundService
{
    private readonly SemaphoreSlim _syncSemaphore = new(1, 1);
    private bool _hasAppliedReconcile;

    // Состояние троттлинга повторных уведомлений (in-memory, сбрасывается при рестарте).
    private readonly object _notifyLock = new();
    private string? _lastIssueSignature;
    private DateTimeOffset _lastNotifyAt = DateTimeOffset.MinValue;
    private int _repeatCount;

    public async Task<RewardSyncResult> SyncNow(
        CancellationToken cancellationToken = default,
        IReadOnlySet<string>? rewardCodes = null,
        bool fullReconcile = true,
        bool forceDelete = false
    )
    {
        await _syncSemaphore.WaitAsync(cancellationToken);
        try
        {
            var result = await SyncOnce(cancellationToken, rewardCodes, fullReconcile, forceDelete);

            var hasErrors = result.Errors.Count > 0;
            var hasChanges = result.Created + result.Updated + result.Deleted > 0;
            if (hasErrors || (!result.DryRun && hasChanges))
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "channel-rewards",
                        Action = "rewards-synced",
                        Outcome = hasErrors
                            ? BusinessActivityOutcome.Failed
                            : BusinessActivityOutcome.Succeeded,
                        ActorType = hasErrors ? "service" : "system",
                        ActorDisplayName = "MARS.Twitch",
                        Platform = "Twitch",
                        SubjectType = "channel-reward-sync",
                        Summary = hasErrors
                            ? "синхронизировал награды канала с ошибками"
                            : "синхронизировал награды канала",
                        Level = hasErrors
                            ? BusinessActivityLevel.Error
                            : BusinessActivityLevel.Information,
                        Metadata = new Dictionary<string, string?>
                        {
                            ["created"] = result.Created.ToString(),
                            ["updated"] = result.Updated.ToString(),
                            ["deleted"] = result.Deleted.ToString(),
                            ["skipped"] = result.Skipped.ToString(),
                            ["errors"] = result.Errors.Count.ToString(),
                            ["dryRun"] = result.DryRun.ToString(),
                        },
                    }
                );
            }

            return result;
        }
        catch (Exception ex)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "channel-rewards",
                    Action = "rewards-synced",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "channel-reward-sync",
                    Summary = "не удалось синхронизировать награды канала",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
            throw;
        }
        finally
        {
            _syncSemaphore.Release();
        }
    }

    public Task<RewardSyncResult> SyncRewardAsync(
        string rewardCode,
        CancellationToken cancellationToken = default
    ) =>
        SyncNow(
            cancellationToken,
            new HashSet<string>(StringComparer.Ordinal) { rewardCode },
            false
        );

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.SyncIntervalMinutes));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncNow(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogException(ex);
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<RewardSyncResult> SyncOnce(
        CancellationToken cancellationToken,
        IReadOnlySet<string>? rewardCodes = null,
        bool fullReconcile = true,
        bool forceDelete = false
    )
    {
        var result = new RewardSyncResult { DryRun = !_hasAppliedReconcile };

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var local = await db.ChannelRewards.AsNoTracking().ToListAsync(cancellationToken);

        var remoteResult = await channelRewardsService.GetRewardsAsync();
        if (remoteResult is null)
        {
            result.Errors.Add("Не удалось получить список наград Twitch");
            await NotifyIssuesAsync(result, cancellationToken);
            return result;
        }

        var remote = remoteResult.ToList();

        List<RewardDefinitionSnapshot> definitions;
        try
        {
            var response = await grpcClient.Alerts.GetRewardDefinitionsAsync(cancellationToken);
            definitions =
            [
                .. response.Definitions.Select(d => new RewardDefinitionSnapshot(
                    d.Cost,
                    d.Title,
                    d.Prompt,
                    d.BackgroundColor,
                    d.IsUserInputRequired,
                    d.IsActive,
                    string.IsNullOrWhiteSpace(d.RewardCode) ? string.Empty : d.RewardCode,
                    d.HasIsMaxPerStreamEnabled ? d.IsMaxPerStreamEnabled : null,
                    d.HasMaxPerStream ? d.MaxPerStream : null,
                    d.HasIsMaxPerUserPerStreamEnabled ? d.IsMaxPerUserPerStreamEnabled : null,
                    d.HasMaxPerUserPerStream ? d.MaxPerUserPerStream : null,
                    d.HasIsGlobalCooldownEnabled ? d.IsGlobalCooldownEnabled : null,
                    d.HasGlobalCooldownSeconds ? d.GlobalCooldownSeconds : null,
                    d.HasShouldRedemptionsSkipRequestQueue
                        ? d.ShouldRedemptionsSkipRequestQueue
                        : null
                )),
            ];
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "Не удалось получить определения наград из MARS.Alerts по gRPC");
            result.Errors.Add(RewardSyncErrorMessages.ForRewardDefinitions(ex));
            await NotifyIssuesAsync(result, cancellationToken);
            return result;
        }

        if (rewardCodes is not null && rewardCodes.Count > 0)
        {
            definitions = [.. definitions.Where(d => rewardCodes.Contains(d.RewardCode))];
        }

        var dryRun = result.DryRun;
        var dirtyRecords = new HashSet<ChannelRewardRecord>();
        var protectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var desiredRemoteIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toDelete = new List<CustomReward>();
        var toUpdate =
            new List<(
                ChannelRewardRecord Record,
                CustomReward Remote,
                RewardDefinitionSnapshot Definition
            )>();
        var toCreate =
            new List<(ChannelRewardRecord Record, RewardDefinitionSnapshot Definition)>();

        // Backfill and merge definitions into local records.
        foreach (var def in definitions)
        {
            if (string.IsNullOrWhiteSpace(def.RewardCode))
            {
                result.Errors.Add($"Определение \"{def.Title}\" не содержит RewardCode");
                result.Skipped++;
                continue;
            }

            if (!ValidateDefinition(def, result))
            {
                result.Skipped++;
                continue;
            }

            var record = FindOrCreateLocalRecord(db, local, def, out var created);
            if (record is null)
            {
                result.Errors.Add($"Не удалось подготовить локальную запись для {def.RewardCode}");
                result.Skipped++;
                continue;
            }

            var recordChanged = ChannelRewardUpdateDiff.ApplyDefinitionMetadata(
                record,
                def,
                preserveMetadata: !created
            );
            if (MergeSettings(record, def))
            {
                recordChanged = true;
            }

            if (recordChanged)
            {
                dirtyRecords.Add(record);
            }

            if (!def.IsActive || !record.IsEnabled)
            {
                if (!string.IsNullOrWhiteSpace(record.TwitchRewardId))
                {
                    var remoteMatch = remote.FirstOrDefault(r =>
                        string.Equals(
                            r.Id,
                            record.TwitchRewardId,
                            StringComparison.OrdinalIgnoreCase
                        )
                    );
                    if (remoteMatch is not null)
                    {
                        toDelete.Add(remoteMatch);
                    }
                }

                continue;
            }

            var candidates = remote
                .Where(r =>
                    r.Cost == def.Cost
                    && (
                        string.Equals(
                            NormalizeTitle(r.Title),
                            NormalizeTitle(def.Title),
                            StringComparison.Ordinal
                        )
                        || (
                            string.IsNullOrWhiteSpace(record.TwitchRewardId)
                            && string.Equals(
                                NormalizeTitle(r.Title),
                                NormalizeTitle(record.Title),
                                StringComparison.Ordinal
                            )
                        )
                    )
                )
                .ToList();

            CustomReward? match = null;
            if (!string.IsNullOrWhiteSpace(record.TwitchRewardId))
            {
                match = remote.FirstOrDefault(r =>
                    string.Equals(r.Id, record.TwitchRewardId, StringComparison.OrdinalIgnoreCase)
                );
            }

            if (match is null)
            {
                if (candidates.Count > 1)
                {
                    result.Ambiguities++;
                    foreach (var candidate in candidates)
                    {
                        protectedIds.Add(candidate.Id);
                    }

                    var ambiguityMessage =
                        $"Неоднозначное сопоставление награды {def.RewardCode} ({def.Title}, cost {def.Cost}): "
                        + string.Join(", ", candidates.Select(c => $"{c.Title} [{c.Id}]"));
                    result.Errors.Add(ambiguityMessage);
                    result.Skipped++;
                    continue;
                }

                if (candidates.Count == 1)
                {
                    match = candidates[0];
                }
            }
            else if (
                candidates.Count > 0
                && !candidates.Any(c =>
                    string.Equals(c.Id, match.Id, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                // Stored ID points to a reward with another title/cost; treat as ambiguous.
                result.Ambiguities++;
                foreach (var candidate in candidates)
                {
                    protectedIds.Add(candidate.Id);
                }

                protectedIds.Add(match.Id);
                var ambiguityMessage =
                    $"Неоднозначное сопоставление награды {def.RewardCode}: "
                    + $"сохранённый ID {match.Id} не совпадает с кандидатами "
                    + string.Join(", ", candidates.Select(c => $"{c.Title} [{c.Id}]"));
                result.Errors.Add(ambiguityMessage);
                result.Skipped++;
                continue;
            }

            if (match is null)
            {
                toCreate.Add((record, def));
            }
            else
            {
                desiredRemoteIds.Add(match.Id);
                toUpdate.Add((record, match, def));
            }
        }

        if (fullReconcile)
        {
            foreach (var reward in remote)
            {
                if (!desiredRemoteIds.Contains(reward.Id) && !protectedIds.Contains(reward.Id))
                {
                    toDelete.Add(reward);
                }
            }
        }

        toDelete = [.. toDelete.DistinctBy(r => r.Id, StringComparer.OrdinalIgnoreCase)];

        if (dryRun)
        {
            logger.LogInformation(
                "Dry-run синхронизации наград: create={Create}, update={Update}, delete={Delete}, skipped={Skipped}, ambiguities={Ambiguities}",
                toCreate.Count,
                toUpdate.Count,
                toDelete.Count,
                result.Skipped,
                result.Ambiguities
            );

            _hasAppliedReconcile = true;
            await NotifyIssuesAsync(result, cancellationToken);
            return result;
        }

        // Delete first to free capacity.
        if (!forceDelete && remote.Count > 0 && toDelete.Count > remote.Count / 2)
        {
            result.Errors.Add(
                $"Заблокировано массовое удаление наград Twitch: запрошено {toDelete.Count} из {remote.Count} "
                    + "(более 50% живых наград). Для принудительного удаления используйте forceDelete."
            );
            toDelete.Clear();
        }

        var effectiveRewards = remote.Select(r => (Cost: r.Cost, RewardId: (string?)r.Id)).ToList();
        var deletedRewardIds = new List<string>();
        var upsertedRewards = new List<(int Cost, string? RewardId)>();

        foreach (var reward in toDelete)
        {
            var deleted = await channelRewardsService.DeleteRewardAsync(reward.Id);
            if (deleted)
            {
                result.Deleted++;
                deletedRewardIds.Add(reward.Id);
                await channelRewardsService.RewardsCacheService.InvalidateCacheAsync();
            }
            else
            {
                result.Errors.Add(
                    $"Не удалось удалить награду Twitch: {reward.Title} [{reward.Id}]"
                );
            }
        }

        var unchanged = 0;
        foreach (var (record, remoteReward, def) in toUpdate)
        {
            var updateRequest = ChannelRewardUpdateDiff.BuildUpdateRequest(
                record,
                remoteReward,
                def
            );
            if (updateRequest is null)
            {
                unchanged++;
                if (
                    !string.Equals(
                        record.TwitchRewardId,
                        remoteReward.Id,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    record.TwitchRewardId = remoteReward.Id;
                    dirtyRecords.Add(record);
                }

                if (dirtyRecords.Remove(record) || db.Entry(record).State == EntityState.Modified)
                {
                    if (db.Entry(record).State != EntityState.Added)
                    {
                        db.ChannelRewards.Update(record);
                    }

                    await db.SaveChangesAsync(cancellationToken);
                }

                continue;
            }

            var updated = await channelRewardsService.UpdateRewardAsync(
                remoteReward.Id,
                updateRequest
            );
            if (updated)
            {
                result.Updated++;
                upsertedRewards.Add((record.Cost, remoteReward.Id));
                record.TwitchRewardId = remoteReward.Id;
                record.IsEnabled = record.IsEnabled && def.IsActive;
                if (db.Entry(record).State != EntityState.Added)
                {
                    db.ChannelRewards.Update(record);
                }

                await db.SaveChangesAsync(cancellationToken);
                dirtyRecords.Remove(record);
                await channelRewardsService.RewardsCacheService.InvalidateCacheAsync();
            }
            else
            {
                result.Errors.Add(
                    $"Не удалось обновить награду Twitch: {def.Title} [{remoteReward.Id}]"
                );
            }
        }

        if (unchanged > 0)
        {
            logger.LogDebug("Награды Twitch без изменений: {Count}", unchanged);
        }

        foreach (var (record, def) in toCreate)
        {
            var createRequest = BuildCreateRequest(record, def);
            var id = await channelRewardsService.CreateRewardAsync(createRequest);
            if (!string.IsNullOrWhiteSpace(id))
            {
                result.Created++;
                upsertedRewards.Add((record.Cost, id));
                record.TwitchRewardId = id;
                record.IsEnabled = record.IsEnabled && def.IsActive;
                record.BindingStatus = "Bound";
                if (db.Entry(record).State != EntityState.Added)
                {
                    db.ChannelRewards.Update(record);
                }

                await db.SaveChangesAsync(cancellationToken);
                dirtyRecords.Remove(record);
                await channelRewardsService.RewardsCacheService.InvalidateCacheAsync();
            }
            else
            {
                result.Errors.Add($"Не удалось создать награду Twitch: {def.Title}");
            }
        }

        var reconciledRewards = TwitchRewardAlertBindings.ApplyChanges(
            effectiveRewards,
            deletedRewardIds,
            upsertedRewards
        );

        _hasAppliedReconcile = true;
        await SyncRewardAlertBindingsAsync(reconciledRewards, cancellationToken);
        await NotifyIssuesAsync(result, cancellationToken);
        return result;
    }

    private async Task SyncRewardAlertBindingsAsync(
        IReadOnlyList<(int Cost, string? RewardId)> rewards,
        CancellationToken cancellationToken
    )
    {
        var plan = TwitchRewardAlertBindings.Build(rewards);

        if (plan.AmbiguousCosts.Count > 0)
        {
            logger.LogInformation(
                "Неоднозначные стоимости наград пропущены при привязке алертов: {Costs}",
                string.Join(", ", plan.AmbiguousCosts)
            );
        }

        if (plan.Bindings.Count == 0)
        {
            return;
        }

        try
        {
            var updated = await grpcClient.MediaStorage.SyncTwitchRewardBindingsAsync(
                plan.Bindings,
                cancellationToken
            );
            logger.LogInformation(
                "Привязка алертов к наградам по стоимости: обновлено {Updated} из {Count}",
                updated,
                plan.Bindings.Count
            );
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Привязка best-effort: ошибка MediaStorage не валит синк наград и повторится на следующем цикле.
            logger.LogWarning(ex, "Не удалось привязать алерты к наградам Twitch по стоимости");
        }
    }

    private ChannelRewardRecord? FindOrCreateLocalRecord(
        TwitchDbContext db,
        List<ChannelRewardRecord> local,
        RewardDefinitionSnapshot def,
        out bool created
    )
    {
        created = false;
        var record = local.FirstOrDefault(r =>
            !r.IsDeleted && string.Equals(r.RewardCode, def.RewardCode, StringComparison.Ordinal)
        );

        if (record is not null)
        {
            return record;
        }

        var legacyCandidates = local
            .Where(r =>
                string.IsNullOrWhiteSpace(r.RewardCode)
                && string.Equals(
                    NormalizeTitle(r.Title),
                    NormalizeTitle(def.Title),
                    StringComparison.Ordinal
                )
                && r.Cost == def.Cost
            )
            .ToList();

        if (legacyCandidates.Count == 1)
        {
            var legacy = legacyCandidates[0];
            legacy.RewardCode = def.RewardCode;
            legacy.BindingStatus = "NeedsBackfill";
            db.ChannelRewards.Update(legacy);
            return legacy;
        }

        var newRecord = new ChannelRewardRecord
        {
            Title = def.Title,
            Cost = def.Cost,
            IsEnabled = true,
            Prompt = def.Prompt,
            BackgroundColor = def.BackgroundColor,
            IsUserInputRequired = def.IsUserInputRequired,
            RewardCode = def.RewardCode,
            BindingStatus = "Unknown",
            IsDeleted = false,
        };

        db.ChannelRewards.Add(newRecord);
        local.Add(newRecord);
        created = true;
        return newRecord;
    }

    private static bool MergeSettings(ChannelRewardRecord record, RewardDefinitionSnapshot def)
    {
        var changed = false;

        if (
            def.IsMaxPerStreamEnabled.HasValue
            && record.IsMaxPerStreamEnabled != def.IsMaxPerStreamEnabled.Value
        )
        {
            record.IsMaxPerStreamEnabled = def.IsMaxPerStreamEnabled.Value;
            changed = true;
        }

        if (def.MaxPerStream.HasValue && record.MaxPerStream != def.MaxPerStream)
        {
            record.MaxPerStream = def.MaxPerStream;
            changed = true;
        }

        if (
            def.IsMaxPerUserPerStreamEnabled.HasValue
            && record.IsMaxPerUserPerStreamEnabled != def.IsMaxPerUserPerStreamEnabled.Value
        )
        {
            record.IsMaxPerUserPerStreamEnabled = def.IsMaxPerUserPerStreamEnabled.Value;
            changed = true;
        }

        if (
            def.MaxPerUserPerStream.HasValue
            && record.MaxPerUserPerStream != def.MaxPerUserPerStream
        )
        {
            record.MaxPerUserPerStream = def.MaxPerUserPerStream;
            changed = true;
        }

        if (
            def.IsGlobalCooldownEnabled.HasValue
            && record.IsGlobalCooldownEnabled != def.IsGlobalCooldownEnabled.Value
        )
        {
            record.IsGlobalCooldownEnabled = def.IsGlobalCooldownEnabled.Value;
            changed = true;
        }

        if (
            def.GlobalCooldownSeconds.HasValue
            && record.GlobalCooldownSeconds != def.GlobalCooldownSeconds
        )
        {
            record.GlobalCooldownSeconds = def.GlobalCooldownSeconds;
            changed = true;
        }

        if (
            def.ShouldRedemptionsSkipRequestQueue.HasValue
            && record.ShouldRedemptionsSkipRequestQueue
                != def.ShouldRedemptionsSkipRequestQueue.Value
        )
        {
            record.ShouldRedemptionsSkipRequestQueue = def.ShouldRedemptionsSkipRequestQueue.Value;
            changed = true;
        }

        return changed;
    }

    private bool ValidateDefinition(RewardDefinitionSnapshot def, RewardSyncResult result)
    {
        if (
            def.IsMaxPerStreamEnabled == true
            && (!def.MaxPerStream.HasValue || def.MaxPerStream <= 0)
        )
        {
            result.Errors.Add($"Некорректный лимит на стрим для {def.RewardCode}");
            return false;
        }

        if (
            def.IsMaxPerUserPerStreamEnabled == true
            && (!def.MaxPerUserPerStream.HasValue || def.MaxPerUserPerStream <= 0)
        )
        {
            result.Errors.Add($"Некорректный лимит на пользователя для {def.RewardCode}");
            return false;
        }

        if (
            def.IsGlobalCooldownEnabled == true
            && (!def.GlobalCooldownSeconds.HasValue || def.GlobalCooldownSeconds < 0)
        )
        {
            result.Errors.Add($"Некорректный cooldown для {def.RewardCode}");
            return false;
        }

        return true;
    }

    private static CreateCustomRewardsRequest BuildCreateRequest(
        ChannelRewardRecord record,
        RewardDefinitionSnapshot def
    )
    {
        return new CreateCustomRewardsRequest
        {
            Title = record.Title,
            Cost = record.Cost,
            IsEnabled = record.IsEnabled && def.IsActive,
            Prompt = record.Prompt,
            BackgroundColor = record.BackgroundColor ?? "#9146FF",
            IsUserInputRequired = record.IsUserInputRequired,
            IsMaxPerStreamEnabled = record.IsMaxPerStreamEnabled,
            MaxPerStream = record.MaxPerStream,
            IsMaxPerUserPerStreamEnabled = record.IsMaxPerUserPerStreamEnabled,
            MaxPerUserPerStream = record.MaxPerUserPerStream,
            IsGlobalCooldownEnabled = record.IsGlobalCooldownEnabled,
            GlobalCooldownSeconds = record.GlobalCooldownSeconds ?? 0,
            ShouldRedemptionsSkipRequestQueue = record.ShouldRedemptionsSkipRequestQueue,
        };
    }

    private async Task NotifyIssueAsync(string message, CancellationToken cancellationToken)
    {
        if (telegramNotifier is null)
        {
            logger.LogWarning("{Message}", message);
            return;
        }

        // Троттлинг: одинаковый набор проблем не чаще раза в час.
        var signature = ComputeIssueSignature(message);
        var now = DateTimeOffset.UtcNow;

        lock (_notifyLock)
        {
            if (_lastIssueSignature == signature && now - _lastNotifyAt < TimeSpan.FromHours(1))
            {
                _repeatCount++;
                logger.LogInformation(
                    "Уведомление о синхронизации наград подавлено как повтор (#{Count} за последний час)",
                    _repeatCount
                );
                return;
            }
        }

        var toSend = message;
        int repeats;
        lock (_notifyLock)
        {
            repeats = _repeatCount;
            _repeatCount = 0;
        }

        if (repeats > 0)
        {
            toSend = $"(повторялось {repeats} раз за последний час)\n{message}";
        }

        lock (_notifyLock)
        {
            _lastIssueSignature = signature;
            _lastNotifyAt = now;
        }

        await telegramNotifier.NotifyRewardSyncIssueAsync(toSend, cancellationToken);
    }

    private async Task NotifyIssuesAsync(
        RewardSyncResult result,
        CancellationToken cancellationToken
    )
    {
        if (result.Ambiguities == 0 && result.Errors.Count == 0)
        {
            return;
        }

        var builder = new StringBuilder();
        if (result.Ambiguities > 0)
        {
            builder.AppendLine($"Неоднозначностей: {result.Ambiguities}");
        }

        // Агрегация по виду ошибки: 50 одинаковых «Не удалось создать...»
        // схлопываются в одну строку со счётчиком и несколькими примерами.
        var groups = result
            .Errors.GroupBy(ErrorKind)
            .Select(group => new
            {
                Kind = group.Key,
                Count = group.Count(),
                Examples = group.Take(3).ToList(),
            })
            .OrderByDescending(group => group.Count)
            .ToList();

        foreach (var group in groups)
        {
            if (group.Count == 1)
            {
                builder.AppendLine(group.Examples[0]);
            }
            else
            {
                builder.AppendLine($"{group.Kind}: ×{group.Count}");
                foreach (var example in group.Examples)
                {
                    builder.AppendLine($"  • {example}");
                }

                if (group.Count > group.Examples.Count)
                {
                    builder.AppendLine($"  …и ещё {group.Count - group.Examples.Count}");
                }
            }
        }

        await NotifyIssueAsync(builder.ToString().Trim(), cancellationToken);
    }

    private static string ErrorKind(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return string.Empty;
        }

        var colon = error.IndexOf(':');
        return colon < 0 ? error.Trim() : error[..colon].Trim();
    }

    private static string ComputeIssueSignature(string message)
    {
        // Стабильная подпись набора проблем: сам агрегированный текст.
        return message;
    }

    private static string NormalizeTitle(string? title) =>
        (title ?? string.Empty).Normalize(System.Text.NormalizationForm.FormC).Trim();

    private static string NormalizeId(string? id) => (id ?? string.Empty).Trim();
}
