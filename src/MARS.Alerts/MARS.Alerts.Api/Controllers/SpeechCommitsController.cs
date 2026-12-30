using MARS.Alerts.Application.VoiceActivation;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Приём подтверждённого распознанного текста из браузера и публикация события.
/// </summary>
[ApiController]
[Route("api/Alerts/speech")]
public class SpeechCommitsController(
    IVoiceActivationSettingsService settingsService,
    TimeProvider timeProvider,
    ILogger<SpeechCommitsController> logger,
    IMessageBus? messageBus = null
) : ControllerBase
{
    private const int MaxSessionIdLength = 128;
    private const int MaxTextLength = 4096;

    [HttpPost("commits")]
    public async Task<IActionResult> Commit(
        [FromBody] SpeechTranscriptCommitRequest? request,
        CancellationToken cancellationToken
    )
    {
        if (request is null)
        {
            return BadRequest(new { error = "Тело запроса не передано." });
        }

        var sessionId = request.SessionId?.Trim() ?? string.Empty;
        if (sessionId.Length == 0)
        {
            return BadRequest(new { error = "Не указан sessionId." });
        }

        if (sessionId.Length > MaxSessionIdLength)
        {
            return BadRequest(
                new { error = $"sessionId не должен превышать {MaxSessionIdLength} символов." }
            );
        }

        var text = request.Text?.Trim() ?? string.Empty;
        if (text.Length > MaxTextLength)
        {
            return BadRequest(
                new { error = $"Текст не должен превышать {MaxTextLength} символов." }
            );
        }

        if (text.Length == 0)
        {
            return StatusCode(StatusCodes.Status202Accepted);
        }

        var settingsResult = await settingsService.GetAsync(cancellationToken);
        if (!settingsResult.Success || settingsResult.Result is null)
        {
            logger.LogWarning(
                "Не удалось прочитать настройки голосовой активации: {Error}",
                settingsResult.ErrorMessage ?? "неизвестная ошибка"
            );
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { error = "Настройки голосовой активации недоступны." }
            );
        }

        if (settingsResult.Result.IsPaused)
        {
            logger.LogDebug(
                "Голосовая активация на паузе; текст из сессии {SessionId} отброшен",
                sessionId
            );
            return StatusCode(StatusCodes.Status202Accepted);
        }

        if (messageBus is null)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { error = "Шина сообщений недоступна." }
            );
        }

        var committed = new SpeechTranscriptCommittedEvent
        {
            SessionId = sessionId,
            Text = text,
            CommittedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        };

        await messageBus.PublishAsync(committed);

        return StatusCode(StatusCodes.Status202Accepted);
    }
}
