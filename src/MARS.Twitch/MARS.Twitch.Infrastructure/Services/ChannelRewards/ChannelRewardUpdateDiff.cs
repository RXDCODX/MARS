using System.Drawing;
using MARS.Alerts.Models;
using MARS.Twitch.Domain.Entities;
using TwitchLib.Api.Helix.Models.ChannelPoints;
using TwitchLib.Api.Helix.Models.ChannelPoints.UpdateCustomReward;
using static MARS.Shared.Constants.Twitch.ChannelRewardUpdateDiffConstants;

namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

/// <summary>
/// Сравнение локальной награды с Twitch без отправки лишних PATCH: в запрос
/// попадают только реально отличающиеся поля, пустой запрос не создаётся.
/// </summary>
internal static class ChannelRewardUpdateDiff
{
    internal static bool ApplyDefinitionMetadata(
        ChannelRewardRecord record,
        RewardDefinitionSnapshot def,
        bool preserveMetadata = false
    )
    {
        var changed = false;

        if (!preserveMetadata)
        {
            if (!string.Equals(record.Title, def.Title, StringComparison.Ordinal))
            {
                record.Title = def.Title;
                changed = true;
            }

            if (
                !string.Equals(
                    record.Prompt ?? string.Empty,
                    def.Prompt ?? string.Empty,
                    StringComparison.Ordinal
                )
            )
            {
                record.Prompt = def.Prompt;
                changed = true;
            }
        }

        if (record.Cost != def.Cost)
        {
            record.Cost = def.Cost;
            changed = true;
        }

        if (!preserveMetadata)
        {
            var normalizedColor = NormalizeColor(def.BackgroundColor);
            if (!string.Equals(record.BackgroundColor, normalizedColor, StringComparison.Ordinal))
            {
                record.BackgroundColor = normalizedColor;
                changed = true;
            }
        }

        if (record.IsUserInputRequired != def.IsUserInputRequired)
        {
            record.IsUserInputRequired = def.IsUserInputRequired;
            changed = true;
        }

        return changed;
    }

    internal static string NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return DefaultBackgroundColor;
        }

        var trimmed = color.Trim();
        try
        {
            var parsed = ColorTranslator.FromHtml(trimmed);
            return $"#{parsed.R:X2}{parsed.G:X2}{parsed.B:X2}";
        }
        catch (Exception)
        {
            return trimmed.ToUpperInvariant();
        }
    }

    internal static UpdateCustomRewardRequest? BuildUpdateRequest(
        ChannelRewardRecord record,
        CustomReward remote,
        RewardDefinitionSnapshot def
    )
    {
        var request = new UpdateCustomRewardRequest();
        var hasChanges = false;
        var effectiveEnabled = record.IsEnabled && def.IsActive;

        if (remote.IsEnabled != effectiveEnabled)
        {
            request.IsEnabled = effectiveEnabled;
            hasChanges = true;
        }

        if (!string.Equals(remote.Title, record.Title, StringComparison.Ordinal))
        {
            request.Title = record.Title;
            hasChanges = true;
        }

        if (
            !string.Equals(
                remote.Prompt ?? string.Empty,
                record.Prompt ?? string.Empty,
                StringComparison.Ordinal
            )
        )
        {
            request.Prompt = record.Prompt ?? string.Empty;
            hasChanges = true;
        }

        if (remote.Cost != record.Cost)
        {
            request.Cost = record.Cost;
            hasChanges = true;
        }

        if (remote.IsUserInputRequired != record.IsUserInputRequired)
        {
            request.IsUserInputRequired = record.IsUserInputRequired;
            hasChanges = true;
        }

        var localColor = NormalizeColor(record.BackgroundColor);
        if (
            !string.Equals(
                NormalizeColor(remote.BackgroundColor),
                localColor,
                StringComparison.Ordinal
            )
        )
        {
            request.BackgroundColor = localColor;
            hasChanges = true;
        }

        var localCooldownEnabled = record.IsGlobalCooldownEnabled;
        var localCooldownSeconds = localCooldownEnabled ? record.GlobalCooldownSeconds ?? 0 : 0;
        if (
            remote.GlobalCooldownSetting.IsEnabled != localCooldownEnabled
            || remote.GlobalCooldownSetting.GlobalCooldownSeconds != localCooldownSeconds
        )
        {
            request.IsGlobalCooldownEnabled = localCooldownEnabled;
            request.GlobalCooldownSeconds = localCooldownSeconds;
            hasChanges = true;
        }

        var localMaxPerStreamEnabled = record.IsMaxPerStreamEnabled;
        var localMaxPerStream = localMaxPerStreamEnabled ? record.MaxPerStream ?? 0 : 0;
        if (remote.MaxPerStreamSetting.IsEnabled != localMaxPerStreamEnabled)
        {
            request.IsMaxPerStreamEnabled = localMaxPerStreamEnabled;
            hasChanges = true;
        }

        if (remote.MaxPerStreamSetting.MaxPerStream != localMaxPerStream)
        {
            request.MaxPerStream = localMaxPerStream;
            hasChanges = true;
        }

        var localMaxPerUserPerStreamEnabled = record.IsMaxPerUserPerStreamEnabled;
        var localMaxPerUserPerStream = localMaxPerUserPerStreamEnabled
            ? record.MaxPerUserPerStream ?? 0
            : 0;
        if (remote.MaxPerUserPerStreamSetting.IsEnabled != localMaxPerUserPerStreamEnabled)
        {
            request.IsMaxPerUserPerStreamEnabled = localMaxPerUserPerStreamEnabled;
            hasChanges = true;
        }

        if (remote.MaxPerUserPerStreamSetting.MaxPerUserPerStream != localMaxPerUserPerStream)
        {
            request.MaxPerUserPerStream = localMaxPerUserPerStream;
            hasChanges = true;
        }

        if (remote.ShouldRedemptionsSkipQueue != record.ShouldRedemptionsSkipRequestQueue)
        {
            request.ShouldRedemptionsSkipRequestQueue = record.ShouldRedemptionsSkipRequestQueue;
            hasChanges = true;
        }

        return hasChanges ? request : null;
    }
}
