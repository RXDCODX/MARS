using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public interface IVoiceClipsService
{
    Task<VoiceClipSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);

    Task<VoiceClipSettingsUpdateResult> UpdateSettingsAsync(
        UpdateVoiceClipSettingsRequest request,
        CancellationToken cancellationToken
    );

    Task<VoiceClipTriggerOutcome> TriggerAsync(
        TriggerVoiceClipRequest request,
        CancellationToken cancellationToken
    );

    Task<VoiceClipSettingsDto> ResetCooldownAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<VoiceClipHistoryEntryDto>> GetHistoryAsync(
        int? limit,
        CancellationToken cancellationToken
    );

    Task<VoiceClipHistoryEntryDto?> GetHistoryEntryAsync(
        Guid id,
        CancellationToken cancellationToken
    );

    Task<VoiceClipNotificationTestOutcome> SendTestNotificationAsync(
        TestVoiceClipNotificationRequest request,
        CancellationToken cancellationToken
    );
}
