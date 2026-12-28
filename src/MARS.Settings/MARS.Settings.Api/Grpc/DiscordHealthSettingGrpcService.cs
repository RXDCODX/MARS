using System.Globalization;
using Grpc.Core;
using MARS.Settings.Application;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Settings.Api.Grpc;

/// <summary>Настройка техканала проверки Discord для MARS.Discord.</summary>
public sealed class DiscordHealthSettingGrpcService(DiscordHealthCheckSettingService service)
    : ProtoSettings.DiscordHealthSettingService.DiscordHealthSettingServiceBase
{
    public override async Task<ProtoSettings.DiscordHealthSettingResponse> GetDiscordHealthSetting(
        ProtoSettings.GetDiscordHealthSettingRequest request,
        ServerCallContext context
    ) => ToResponse(await service.GetAsync(context.CancellationToken));

    public override async Task<ProtoSettings.DiscordHealthSettingResponse> SetDiscordHealthSetting(
        ProtoSettings.SetDiscordHealthSettingRequest request,
        ServerCallContext context
    )
    {
        if (request.HasChannelId && request.ChannelId == 0)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "channel_id must be positive")
            );
        }

        ulong? channelId = request.HasChannelId ? request.ChannelId : null;
        var snapshot = await service.SetChannelIdAsync(channelId, context.CancellationToken);

        return ToResponse(snapshot);
    }

    private static ProtoSettings.DiscordHealthSettingResponse ToResponse(
        DiscordHealthCheckSettingSnapshot snapshot
    ) =>
        new()
        {
            Configured = snapshot.ChannelId.HasValue,
            ChannelId = snapshot.ChannelId ?? 0,
            UpdatedAtUtc = snapshot.UpdatedAtUtc is { } updated
                ? updated.ToString("O", CultureInfo.InvariantCulture)
                : string.Empty,
        };
}
