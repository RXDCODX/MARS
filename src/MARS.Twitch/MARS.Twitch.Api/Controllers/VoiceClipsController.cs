using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Twitch.Api.Controllers;

/// <summary>
/// Голосовые клипы: настройки фраз, серверный кулдаун, ручной и авто-триггер
/// создания нативного клипа Twitch, история и опрос ссылки готового клипа.
/// </summary>
[ApiController]
[Route("api/Twitch/voice-clips")]
public class VoiceClipsController(
    IVoiceClipsService voiceClipsService,
    ILogger<VoiceClipsController> logger
) : ControllerBase
{
    private const string CooldownErrorCode = "cooldown";
    private const string InternalError = "Внутренняя ошибка сервиса голосовых клипов.";

    /// <summary>
    /// Текущие настройки голосовых клипов и оставшийся серверный кулдаун.
    /// </summary>
    [HttpGet("settings")]
    public async Task<ActionResult<VoiceClipSettingsDto>> GetSettings(
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await voiceClipsService.GetSettingsAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось получить настройки голосовых клипов");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Сохраняет фразы, язык, кулдаун, чувствительность и настройки уведомлений.
    /// Возвращает сохранённые настройки с пересчитанным остатком кулдауна.
    /// </summary>
    [HttpPut("settings")]
    public async Task<ActionResult<VoiceClipSettingsDto>> UpdateSettings(
        [FromBody] UpdateVoiceClipSettingsRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var outcome = await voiceClipsService.UpdateSettingsAsync(request, cancellationToken);
            if (!string.IsNullOrWhiteSpace(outcome?.Error))
            {
                return BadRequest(new { error = outcome.Error });
            }

            if (outcome?.Settings is null)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new { error = InternalError }
                );
            }

            return Ok(outcome.Settings);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось сохранить настройки голосовых клипов");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Проверяет шаблоны и отправляет тестовое уведомление во включённые каналы
    /// без сохранения настроек.
    /// </summary>
    [HttpPost("notifications/test")]
    public async Task<ActionResult<VoiceClipNotificationTestResponse>> TestNotification(
        [FromBody] TestVoiceClipNotificationRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var outcome = await voiceClipsService.SendTestNotificationAsync(
                request,
                cancellationToken
            );
            if (!string.IsNullOrWhiteSpace(outcome?.Error))
            {
                return BadRequest(new { error = outcome.Error });
            }

            if (outcome?.Response is null)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new { error = InternalError }
                );
            }

            return Ok(outcome.Response);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Не удалось отправить тестовое уведомление о голосовом клипе"
            );
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Запускает создание клипа. Авто-триггер проверяет фразу и кулдаун,
    /// ручной обходит кулдаун и не расходует его.
    /// </summary>
    [HttpPost("trigger")]
    public async Task<ActionResult<VoiceClipTriggerResponse>> Trigger(
        [FromBody] TriggerVoiceClipRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var outcome = await voiceClipsService.TriggerAsync(request, cancellationToken);
            if (outcome is null)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new { error = InternalError }
                );
            }

            if (outcome.CooldownBlocked)
            {
                return Conflict(
                    new
                    {
                        error = CooldownErrorCode,
                        cooldownRemainingSeconds = outcome.CooldownRemainingSeconds,
                        message = outcome.Error ?? "Кулдаун ещё не истёк.",
                    }
                );
            }

            if (!string.IsNullOrWhiteSpace(outcome.Error) || outcome.Entry is null)
            {
                return BadRequest(new { error = outcome.Error ?? InternalError });
            }

            return Ok(
                new VoiceClipTriggerResponse
                {
                    Entry = outcome.Entry,
                    CooldownRemainingSeconds = outcome.CooldownRemainingSeconds,
                }
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось запустить создание голосового клипа");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Сбрасывает серверный кулдаун авто-триггеров.
    /// </summary>
    [HttpPost("cooldown/reset")]
    public async Task<ActionResult<VoiceClipSettingsDto>> ResetCooldown(
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await voiceClipsService.ResetCooldownAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось сбросить кулдаун голосовых клипов");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Последние записи истории клипов, новые сверху. Лимит ограничен 50.
    /// </summary>
    [HttpGet("history")]
    public async Task<ActionResult<IReadOnlyList<VoiceClipHistoryEntryDto>>> GetHistory(
        [FromQuery] int? limit,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var entries = await voiceClipsService.GetHistoryAsync(limit, cancellationToken);
            return Ok(entries ?? []);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось получить историю голосовых клипов");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }

    /// <summary>
    /// Актуальная запись истории: для создаваемого клипа пробует получить
    /// публичную ссылку через Twitch Get Clips.
    /// </summary>
    [HttpGet("history/{id:guid}")]
    public async Task<ActionResult<VoiceClipHistoryEntryDto>> GetHistoryEntry(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var entry = await voiceClipsService.GetHistoryEntryAsync(id, cancellationToken);
            if (entry is null)
            {
                return NotFound(new { error = "Запись истории не найдена." });
            }

            return Ok(entry);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось получить запись истории голосовых клипов");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = InternalError }
            );
        }
    }
}
