using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Models;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Shared.Contracts.Alerts.Control;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using DomainAlerts = MARS.Shared.Contracts.Alerts;
using ProtoAlerts = MARS.Shared.Contracts.Alerts.Control;

namespace MARS.Alerts.Api.Grpc;

[ExcludeFromCodeCoverage]
public sealed class AlertsControlGrpcService(
    IEnumerable<IRewardAlertHandler> handlers,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ILogger<AlertsControlGrpcService> logger
) : AlertsControlService.AlertsControlServiceBase
{
    public override async Task<InvokeAlertCommandResponse> InvokeCommand(
        InvokeAlertCommandRequest request,
        ServerCallContext context
    )
    {
        DomainAlerts.AlertCommandPayload? payload = request.PayloadCase switch
        {
            InvokeAlertCommandRequest.PayloadOneofCase.Adhd =>
                new DomainAlerts.AdhdAlertCommandPayload(request.Adhd.Seconds),
            InvokeAlertCommandRequest.PayloadOneofCase.Mikubeam =>
                new DomainAlerts.MikubeamAlertCommandPayload(),
            InvokeAlertCommandRequest.PayloadOneofCase.Fumo =>
                new DomainAlerts.FumoAlertCommandPayload(
                    request.Fumo.TwitchId,
                    request.Fumo.DisplayName,
                    request.Fumo.Color
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.WaifuRoll =>
                new DomainAlerts.WaifuRollAlertCommandPayload(
                    request.WaifuRoll.TwitchId,
                    request.WaifuRoll.HostName,
                    request.WaifuRoll.Color
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.FumoRoll =>
                new DomainAlerts.FumoRollAlertCommandPayload(
                    request.FumoRoll.TwitchId,
                    request.FumoRoll.Login,
                    request.FumoRoll.Color
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.FrogRoll =>
                new DomainAlerts.FrogRollAlertCommandPayload(
                    request.FrogRoll.TwitchId,
                    request.FrogRoll.Login,
                    request.FrogRoll.Color
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.MikuRoll =>
                new DomainAlerts.MikuRollAlertCommandPayload(
                    request.MikuRoll.TwitchId,
                    request.MikuRoll.Login,
                    request.MikuRoll.Color
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.MikuMonday =>
                new DomainAlerts.MikuMondayAlertCommandPayload(
                    request.MikuMonday.TwitchId,
                    request.MikuMonday.DisplayName,
                    request.MikuMonday.IsStreamer
                ),
            InvokeAlertCommandRequest.PayloadOneofCase.VipAlert =>
                new DomainAlerts.VipAlertCommandPayload(request.VipAlert.DisplayName),
            InvokeAlertCommandRequest.PayloadOneofCase.EmojiRoulette =>
                new DomainAlerts.EmojiRouletteAlertCommandPayload(
                    request.EmojiRoulette.TwitchId,
                    request.EmojiRoulette.Login,
                    request.EmojiRoulette.Color
                ),
            _ => null,
        };

        if (payload is null)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Команда не поддерживается.")
            );
        }

        if (payload is DomainAlerts.VipAlertCommandPayload vipAlert)
        {
            var displayName = vipAlert.DisplayName.Trim();
            if (displayName.Length == 0)
            {
                throw new RpcException(
                    new Status(StatusCode.InvalidArgument, "Не указано имя зрителя.")
                );
            }

            await hubContext.Clients.All.VipAlert(
                new DomainAlerts.VipAlertEvent { DisplayName = displayName }
            );
            return new InvokeAlertCommandResponse
            {
                Result = $"VIP-алерт для {displayName} отправлен.",
            };
        }

        var handler = handlers.FirstOrDefault(h => h.CommandPayloadType == payload.GetType());
        if (handler is null)
        {
            logger.LogWarning("Не найден обработчик для payload {Type}", payload.GetType().Name);
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Команда не поддерживается.")
            );
        }

        try
        {
            var result = await handler.InvokeFromCommandAsync(payload, context.CancellationToken);
            return new InvokeAlertCommandResponse { Result = result };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка вызова команды алерта");
            throw new RpcException(new Status(StatusCode.Internal, $"Ошибка: {ex.Message}"));
        }
    }

    public override Task<RewardDefinitionsResponse> GetRewardDefinitions(
        Google.Protobuf.WellKnownTypes.Empty request,
        ServerCallContext context
    )
    {
        var list = new List<ProtoAlerts.RewardDefinitionSnapshot>();
        foreach (var handler in handlers)
        {
            var isActive = handler
                .Activation.IsActiveForSchedulingAsync(context.CancellationToken)
                .GetAwaiter()
                .GetResult();

            var definition = handler is IRewardDefinitionProvider provider
                ? provider.CreateDefinitionSnapshot(isActive)
                : new MARS.Alerts.Models.RewardDefinitionSnapshot(
                    handler.RewardCost,
                    handler.AlertDisplayName,
                    handler.AlertDescription,
                    $"#{handler.Color.R:X2}{handler.Color.G:X2}{handler.Color.B:X2}",
                    handler.IsUserInputRequired,
                    isActive,
                    handler.GetType().Name
                );

            var snapshot = new ProtoAlerts.RewardDefinitionSnapshot
            {
                Cost = definition.Cost,
                Title = definition.Title,
                Prompt = definition.Prompt,
                BackgroundColor = definition.BackgroundColor,
                IsUserInputRequired = definition.IsUserInputRequired,
                IsActive = definition.IsActive,
            };

            if (!string.IsNullOrWhiteSpace(definition.RewardCode))
            {
                snapshot.RewardCode = definition.RewardCode;
            }

            if (definition.IsMaxPerStreamEnabled.HasValue)
            {
                snapshot.IsMaxPerStreamEnabled = definition.IsMaxPerStreamEnabled.Value;
            }

            if (definition.MaxPerStream.HasValue)
            {
                snapshot.MaxPerStream = definition.MaxPerStream.Value;
            }

            if (definition.IsMaxPerUserPerStreamEnabled.HasValue)
            {
                snapshot.IsMaxPerUserPerStreamEnabled = definition
                    .IsMaxPerUserPerStreamEnabled
                    .Value;
            }

            if (definition.MaxPerUserPerStream.HasValue)
            {
                snapshot.MaxPerUserPerStream = definition.MaxPerUserPerStream.Value;
            }

            if (definition.IsGlobalCooldownEnabled.HasValue)
            {
                snapshot.IsGlobalCooldownEnabled = definition.IsGlobalCooldownEnabled.Value;
            }

            if (definition.GlobalCooldownSeconds.HasValue)
            {
                snapshot.GlobalCooldownSeconds = definition.GlobalCooldownSeconds.Value;
            }

            if (definition.ShouldRedemptionsSkipRequestQueue.HasValue)
            {
                snapshot.ShouldRedemptionsSkipRequestQueue = definition
                    .ShouldRedemptionsSkipRequestQueue
                    .Value;
            }

            list.Add(snapshot);
        }

        return Task.FromResult(new RewardDefinitionsResponse { Definitions = { list } });
    }
}
