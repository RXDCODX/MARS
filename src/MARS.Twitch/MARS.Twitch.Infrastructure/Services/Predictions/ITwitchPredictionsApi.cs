using TwitchLib.Api.Helix.Models.Predictions;

namespace MARS.Twitch.Infrastructure.Services.Predictions;

/// <summary>
/// Узкая обёртка над Helix-методом прогнозов канала. В тестах подменяется без
/// сети и TwitchLib, а настоящая реализация проверяется через HTTP-заглушку.
/// </summary>
public interface ITwitchPredictionsApi
{
    Task<IReadOnlyList<Prediction>?> GetPredictionsAsync(CancellationToken ct);
}
