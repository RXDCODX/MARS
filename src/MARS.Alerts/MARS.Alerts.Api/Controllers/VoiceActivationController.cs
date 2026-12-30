using MARS.Alerts.Application.VoiceActivation;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Настройки голосовой активации алертов и пауза обработки речи.
/// </summary>
[ApiController]
[Route("api/Alerts/voice-activation")]
public class VoiceActivationController(IVoiceActivationSettingsService settingsService)
    : ControllerBase
{
    private const int MaxCooldownSeconds = 3600;
    private const int MinWindowWords = 5;
    private const int MaxWindowWords = 100;

    [HttpGet("settings")]
    public async Task<ActionResult<VoiceActivationSettingsDto>> GetSettings(
        CancellationToken cancellationToken
    )
    {
        var stored = await settingsService.GetAsync(cancellationToken);
        if (!stored.Success || stored.Result is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = stored.ErrorMessage ?? "Не удалось прочитать настройки." }
            );
        }

        return Ok(stored.Result);
    }

    [HttpPut("settings")]
    public async Task<ActionResult<VoiceActivationSettingsDto>> UpdateSettings(
        [FromBody] VoiceActivationSettingsUpdateRequest? request,
        CancellationToken cancellationToken
    )
    {
        if (request is null)
        {
            return BadRequest(new { error = "Тело запроса не передано." });
        }

        if (request.GlobalCooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            return BadRequest(
                new
                {
                    error = $"Глобальный кулдаун должен быть от 0 до {MaxCooldownSeconds} секунд.",
                }
            );
        }

        if (request.PerAlertCooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            return BadRequest(
                new { error = $"Кулдаун алерта должен быть от 0 до {MaxCooldownSeconds} секунд." }
            );
        }

        if (request.TranscriptWindowWords is < MinWindowWords or > MaxWindowWords)
        {
            return BadRequest(
                new
                {
                    error = $"Окно распознавания должно быть от {MinWindowWords} до {MaxWindowWords} слов.",
                }
            );
        }

        var saved = await settingsService.UpdateAsync(
            request.GlobalCooldownSeconds,
            request.PerAlertCooldownSeconds,
            request.TranscriptWindowWords,
            cancellationToken
        );
        if (!saved.Success || saved.Result is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = saved.ErrorMessage ?? "Не удалось сохранить настройки." }
            );
        }

        return Ok(saved.Result);
    }

    [HttpPost("pause")]
    public async Task<ActionResult<VoiceActivationSettingsDto>> SetPaused(
        [FromBody] VoiceActivationPauseRequest? request,
        CancellationToken cancellationToken
    )
    {
        if (request is null)
        {
            return BadRequest(new { error = "Тело запроса не передано." });
        }

        var saved = await settingsService.SetPausedAsync(request.Paused, cancellationToken);
        if (!saved.Success || saved.Result is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = saved.ErrorMessage ?? "Не удалось сохранить паузу." }
            );
        }

        return Ok(saved.Result);
    }
}
