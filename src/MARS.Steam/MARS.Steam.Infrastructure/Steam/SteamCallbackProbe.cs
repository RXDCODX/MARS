using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SteamKit2;
using SteamKit2.Internal;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Сырые сообщения Steam, которых нет в типизированных колбэках SteamKit2:
/// persona state с <c>game_lobby_id</c> и rich presence, ответ с данными лобби
/// и приглашение в игру <c>ClientInviteToGame</c>.
/// </summary>
/// <remarks>
/// <c>SteamFriends.PersonaStateCallback</c> не содержит ни id лобби, ни rich
/// presence, поэтому сервис читает <c>CMsgClientPersonaState</c> сам. Обработчик
/// — <see cref="ClientMsgHandler"/>: SteamKit2 отдаёт сырые пакеты только через
/// них.
/// </remarks>
internal sealed class SteamCallbackProbe(ILogger? logger = null) : ClientMsgHandler
{
    private const int DiagnosticPreviewBytes = 300;
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public event Action<CMsgClientPersonaState>? PersonaStateReceived;

    public event Action<CMsgClientMMSLobbyData>? LobbyDataReceived;

    public event Action<CMsgClientInviteToGame>? InviteToGameReceived;

    public override void HandleMsg(IPacketMsg packetMsg)
    {
        // temporary diagnostic: снять после выяснения формата приглашения
        LogIncomingMessage(packetMsg);

        switch (packetMsg.MsgType)
        {
            case EMsg.ClientPersonaState:
                PersonaStateReceived?.Invoke(
                    new ClientMsgProtobuf<CMsgClientPersonaState>(packetMsg).Body
                );

                break;

            case EMsg.ClientMMSLobbyData:
                LobbyDataReceived?.Invoke(
                    new ClientMsgProtobuf<CMsgClientMMSLobbyData>(packetMsg).Body
                );

                break;

            case EMsg.ClientInviteToGame:
                InviteToGameReceived?.Invoke(
                    new ClientMsgProtobuf<CMsgClientInviteToGame>(packetMsg).Body
                );

                break;
        }
    }

    // temporary diagnostic: снять после выяснения формата приглашения
    private void LogIncomingMessage(IPacketMsg packetMsg)
    {
        try
        {
            var data = packetMsg.GetData() ?? [];
            var previewLength = Math.Min(data.Length, DiagnosticPreviewBytes);
            var preview =
                previewLength == 0 ? string.Empty : Convert.ToBase64String(data, 0, previewLength);

            _logger.LogInformation(
                "Steam packet: {MsgType} ({MsgTypeCode}), isProto={IsProto}, payload {Length} bytes, preview(base64, {PreviewLength} bytes)={Preview}",
                packetMsg.MsgType,
                (int)packetMsg.MsgType,
                packetMsg.IsProto,
                data.Length,
                previewLength,
                preview
            );
        }
        catch (Exception ex)
        {
            // temporary diagnostic: снять после выяснения формата приглашения
            _logger.LogDebug(
                ex,
                "Не удалось прочитать входящий пакет Steam {MsgType}",
                packetMsg.MsgType
            );
        }
    }
}
