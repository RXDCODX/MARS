using System.Globalization;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.Predictions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Helix.Models.Predictions;

namespace MARS.Twitch.Api.Controllers;

[ApiController]
[Route("api/Twitch/predictions")]
public class TwitchPredictionsController(
    ITwitchPredictionsApi predictionsApi,
    ILogger<TwitchPredictionsController> logger
) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<PredictionSnapshotResponse>> GetCurrent(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var predictions = await predictionsApi.GetPredictionsAsync(cancellationToken);
            var prediction = SelectCurrent(predictions);
            return Ok(new PredictionSnapshotResponse { Prediction = Map(prediction) });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить текущий прогноз канала Twitch");
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new PredictionSnapshotResponse { Prediction = null }
            );
        }
    }

    private static Prediction? SelectCurrent(IEnumerable<Prediction>? predictions)
    {
        if (predictions is null)
        {
            return null;
        }

        var items = predictions.Where(prediction => prediction is not null).ToArray();
        return MostRecent(items, PredictionStatus.ACTIVE)
            ?? MostRecent(items, PredictionStatus.LOCKED);
    }

    private static Prediction? MostRecent(
        IEnumerable<Prediction> predictions,
        PredictionStatus status
    ) =>
        predictions
            .Where(prediction => prediction.Status == status)
            .OrderByDescending(prediction =>
                ParseTimestamp(prediction.CreatedAt) ?? DateTimeOffset.MinValue
            )
            .FirstOrDefault();

    private static PredictionSnapshotDto? Map(Prediction? prediction) =>
        prediction is null
            ? null
            : new PredictionSnapshotDto
            {
                Id = prediction.Id,
                Title = prediction.Title,
                Phase = prediction.Status.ToString().ToLowerInvariant(),
                StartedAt = NullIfBlank(prediction.CreatedAt),
                LocksAt = ResolveLocksAt(prediction),
                EndedAt = NullIfBlank(prediction.EndedAt),
                WinningOutcomeId = NullIfBlank(prediction.WinningOutcomeId),
                Outcomes =
                    prediction
                        .Outcomes?.Where(outcome => outcome is not null)
                        .Select(outcome => new PredictionOutcomeDto
                        {
                            Id = outcome.Id,
                            Title = outcome.Title,
                            Color = outcome.Color,
                            // В TwitchLib channel_points лежит в ChannelPointsVotes, а не в ChannelPoints (users).
                            ChannelPoints = outcome.ChannelPointsVotes,
                        })
                        .ToList()
                    ?? [],
            };

    private static string? ResolveLocksAt(Prediction prediction)
    {
        var lockedAt = NullIfBlank(prediction.LockedAt);
        if (lockedAt is not null || prediction.Status != PredictionStatus.ACTIVE)
        {
            return lockedAt;
        }

        if (
            !int.TryParse(
                prediction.PredictionWindow,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var windowSeconds
            )
            || windowSeconds <= 0
            || ParseTimestamp(prediction.CreatedAt) is not { } startedAt
        )
        {
            return null;
        }

        try
        {
            return startedAt
                .ToUniversalTime()
                .AddSeconds(windowSeconds)
                .UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static DateTimeOffset? ParseTimestamp(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
