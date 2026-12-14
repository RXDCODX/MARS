using SteamKit2;
using SteamKit2.Internal;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Сырые сообщения Steam, которых нет в типизированных колбэках SteamKit2:
/// persona state с <c>game_lobby_id</c> и rich presence, и ответ с данными лобби.
/// </summary>
/// <remarks>
/// <c>SteamFriends.PersonaStateCallback</c> не содержит ни id лобби, ни rich
/// presence, поэтому сервис читает <c>CMsgClientPersonaState</c> сам. Обработчик
/// — <see cref="ClientMsgHandler"/>: SteamKit2 отдаёт сырые пакеты только через
/// них.
/// </remarks>
internal sealed class SteamCallbackProbe : ClientMsgHandler
{
    public event Action<CMsgClientPersonaState>? PersonaStateReceived;

    public event Action<CMsgClientMMSLobbyData>? LobbyDataReceived;

    public override void HandleMsg(IPacketMsg packetMsg)
    {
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
        }
    }
}
