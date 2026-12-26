using MARS.Shared.Constants.Twitch;
using TwitchLib.Api.Helix.Models.Predictions;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.Predictions;

/// <summary>
/// Helix-адаптер чтения прогнозов канала от имени владельца канала.
/// </summary>
public sealed class TwitchLibPredictionsApi(ITwitchAPI api, TokenService tokenService)
    : ITwitchPredictionsApi
{
    public async Task<IReadOnlyList<Prediction>?> GetPredictionsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var token = await tokenService.GetValidTokenAsync(ct);
        if (token is null)
        {
            throw new InvalidOperationException("Twitch access token is not available");
        }

        var response = await api.Helix.Predictions.GetPredictionsAsync(
            TwitchConstants.ChannelId,
            accessToken: token.AccessToken
        );
        ct.ThrowIfCancellationRequested();
        return response?.Data;
    }
}
