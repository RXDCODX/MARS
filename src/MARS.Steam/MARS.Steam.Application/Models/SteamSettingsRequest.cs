namespace MARS.Steam.Application.Models;

/// <summary>Обновление глобальных настроек сервиса Steam.</summary>
public sealed record SteamSettingsRequest(bool? ForwardLobbyInvites);
