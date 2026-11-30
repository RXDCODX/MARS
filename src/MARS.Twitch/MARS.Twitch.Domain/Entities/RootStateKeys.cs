using System.ComponentModel.DataAnnotations;

namespace MARS.Twitch.Domain.Entities;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Admin.Domain.Entities.RootStateKeys"/>.
public static class RootStateKeys
{
    public const string PuntoSwitcherFilterEnabled = "PuntoSwitcherFilterEnabled";
    public const string TtsFilterEnabled = "TtsFilterEnabled";

    /// <summary>
    /// ID Discord-канала для пересылки сообщений из чатов теккен-стримов
    /// (<see cref="Services.TekkenStreams.TekkenStreamsDiscordForwarderService"/>).
    /// Пусто или 0 — пересылка выключена.
    /// </summary>
    public const string TekkenStreamsDiscordChannelId = "TekkenStreamsDiscordChannelId";
}
