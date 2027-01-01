using MARS.Shared.Constants.Steam;

namespace MARS.Steam.Domain.Entities;

/// <summary>Глобальные настройки сервиса Steam: одна строка с Id=1.</summary>
public class SteamServiceSettings
{
    public int Id { get; set; } = SteamServiceSettingsConstants.SingletonId;

    /// <summary>
    /// Пересылать ли приглашения в лобби из ЛС Steam в каналы стримера.
    /// По умолчанию включено.
    /// </summary>
    public bool ForwardLobbyInvites { get; set; } = true;
}
