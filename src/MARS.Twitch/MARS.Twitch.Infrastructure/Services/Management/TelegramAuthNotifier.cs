using System;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.Management;

/// <summary>
/// Просьба пройти авторизацию через <c>MARS.Telegram</c>.
/// </summary>
/// <remarks>
/// <para>
/// Бот принадлежит <c>MARS.Telegram</c>, и сообщение администраторам отправляет он:
/// свой клиент Telegram в этом сервисе означал бы двух владельцев одного токена и
/// переменные бота в двух блоках compose.
/// </para>
/// <para>
/// Отказ не роняет сервис: <see cref="TokenService"/> зовёт нотификатор из фоновой
/// службы старта, и недоступность Telegram не должна превращаться в исключение
/// на каждой попытке. Всё, что здесь может пойти не так, попадает в лог.
/// </para>
/// </remarks>
public class TelegramAuthNotifier(
    IMarsGrpcClient grpcClient,
    TwitchAuthRedirectUriProvider redirectUri,
    ITwitchAPI api,
    ILogger<TelegramAuthNotifier> logger
) : ITwitchAuthNotifier
{
    /// <inheritdoc />
    public async Task<bool> NotifyMissingTokenAsync(
        TwitchAccountKind kind = TwitchAccountKind.Owner
    )
    {
        try
        {
            if (redirectUri.Value is not { } handler)
            {
                logger.LogWarning(
                    "Ссылка авторизации Twitch не отправлена: неизвестен адрес обработчика "
                        + "(задайте Twitch__AuthRedirectUri)."
                );

                return false;
            }

            var state = TwitchOAuthState.Create(kind, api.Settings.Secret ?? string.Empty);
            var authUrl = TwitchAuthorizationLink.Build(
                api.Settings.ClientId,
                handler,
                kind,
                state
            );
            var role =
                kind == TwitchAccountKind.Owner
                    ? $"Owner/{TwitchConstants.Channel}"
                    : $"Bot/{TwitchConstants.BotName}";

            // null означает отказ сервиса: не настроен, недоступен или не доставил
            // ни одному администратору. Причина уже записана клиентом.
            AdminMessageReply reply;
            try
            {
                reply = await grpcClient.Telegram.Admin.SendToAdminsAsync(
                    new AdminMessageRequest
                    {
                        Service = "MARS.TwitchCore",
                        Message =
                            $"<b>Нужно пройти повторную авторизацию Twitch ({role})!</b>\n\n"
                            + $"<a href=\"{authUrl}\">🔗 Нажмите здесь для авторизации в Twitch</a>",
                    },
                    CancellationToken.None
                );
            }
            catch (RpcException exception)
            {
                logger.LogWarning(
                    exception,
                    "MARS.Telegram не доставил просьбу пройти авторизацию Twitch"
                );
                return false;
            }

            logger.LogInformation(
                "Просьба пройти авторизацию Twitch отправлена: администраторов {Recipients}",
                reply.Recipients
            );

            return reply.Recipients > 0;
        }
        catch (Exception e)
        {
            logger.LogException(e);
            return false;
        }
    }
}
