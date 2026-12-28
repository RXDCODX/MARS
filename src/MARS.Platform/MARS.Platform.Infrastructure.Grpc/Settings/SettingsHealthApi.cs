using System.Globalization;
using Grpc.Net.ClientFactory;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Platform.Infrastructure.Grpc.Settings;

internal sealed class SettingsHealthApi(GrpcClientFactory clientFactory) : ISettingsHealthApi
{
    public Task<DiscordHealthSettingSnapshot> GetDiscordHealthChannelAsync(
        CancellationToken cancellationToken = default
    )
    {
        var client = CreateClient();

        return ReadAsync(() =>
            client
                .GetDiscordHealthSettingAsync(
                    new ProtoSettings.GetDiscordHealthSettingRequest(),
                    cancellationToken: cancellationToken
                )
                .ResponseAsync
        );
    }

    public Task<DiscordHealthSettingSnapshot> SetDiscordHealthChannelAsync(
        ulong? channelId,
        CancellationToken cancellationToken = default
    )
    {
        var request = new ProtoSettings.SetDiscordHealthSettingRequest();
        if (channelId is { } value)
        {
            request.ChannelId = value;
        }

        var client = CreateClient();

        return ReadAsync(() =>
            client
                .SetDiscordHealthSettingAsync(request, cancellationToken: cancellationToken)
                .ResponseAsync
        );
    }

    private ProtoSettings.DiscordHealthSettingService.DiscordHealthSettingServiceClient CreateClient() =>
        clientFactory.CreateClient<ProtoSettings.DiscordHealthSettingService.DiscordHealthSettingServiceClient>(
            "SettingsHealth"
        );

    internal static async Task<DiscordHealthSettingSnapshot> ReadAsync(
        Func<Task<ProtoSettings.DiscordHealthSettingResponse>> call
    )
    {
        var response = await call();
        ulong? channelId = response.Configured ? response.ChannelId : null;
        DateTimeOffset? updatedAtUtc =
            !string.IsNullOrWhiteSpace(response.UpdatedAtUtc)
            && DateTimeOffset.TryParse(
                response.UpdatedAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed
            )
                ? parsed
                : null;

        return new DiscordHealthSettingSnapshot(response.Configured, channelId, updatedAtUtc);
    }
}
