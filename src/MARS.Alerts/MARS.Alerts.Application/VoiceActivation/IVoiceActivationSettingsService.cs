using System.Threading;
using System.Threading.Tasks;
using MARS.Shared.Kernel;

namespace MARS.Alerts.Application.VoiceActivation;

/// <summary>
/// Хранение и проверка настроек голосовой активации алертов.
/// </summary>
public interface IVoiceActivationSettingsService
{
    Task<OperationResult<VoiceActivationSettingsDto>> GetAsync(CancellationToken cancellationToken);

    Task<OperationResult<VoiceActivationSettingsDto>> UpdateAsync(
        int globalCooldownSeconds,
        int perAlertCooldownSeconds,
        int transcriptWindowWords,
        CancellationToken cancellationToken
    );

    Task<OperationResult<VoiceActivationSettingsDto>> SetPausedAsync(
        bool paused,
        CancellationToken cancellationToken
    );
}
