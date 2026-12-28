using MARS.Shared.Kernel.Observability;

namespace MARS.Settings.Application;

/// <summary>Чтение и сохранение единственного техканала проверки Discord.</summary>
public sealed class DiscordHealthCheckSettingService(
    IDiscordHealthCheckSettingRepository repository,
    IBusinessActivityLogger activityLogger,
    TimeProvider timeProvider
)
{
    public async Task<DiscordHealthCheckSettingSnapshot> GetAsync(
        CancellationToken cancellationToken
    )
    {
        var setting = await repository.GetAsync(cancellationToken);

        return new DiscordHealthCheckSettingSnapshot(
            setting?.HealthCheckChannelId,
            setting?.UpdatedAtUtc
        );
    }

    public async Task<DiscordHealthCheckSettingSnapshot> SetChannelIdAsync(
        ulong? channelId,
        CancellationToken cancellationToken
    )
    {
        if (channelId == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(channelId),
                "Идентификатор канала не может быть нулевым."
            );
        }

        var updatedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        await repository.SetChannelIdAsync(channelId, updatedAtUtc, cancellationToken);

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "settings",
                Action = channelId is null
                    ? "discord-health-channel-cleared"
                    : "discord-health-channel-set",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "settings",
                SubjectId = "discord-health-check",
                Summary = channelId is null
                    ? "Техканал проверки Discord очищен."
                    : "Техканал проверки Discord сохранён.",
                Metadata = new Dictionary<string, string?>
                {
                    ["channelId"] = channelId?.ToString(
                        System.Globalization.CultureInfo.InvariantCulture
                    ),
                },
            }
        );

        return new DiscordHealthCheckSettingSnapshot(channelId, updatedAtUtc);
    }
}
