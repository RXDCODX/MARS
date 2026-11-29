using MARS.Alerts.Models;
using MARS.Twitch.Models;
using MARS.WaifuGacha.Models;

namespace MARS.Alerts.Models;

/// <summary>
/// Данные для отправки фронтенду (SignalR-алерт Miku Monday).
/// </summary>
public sealed class MikuMondayDto
{
    public Guid Id { get; set; }
    public required TwitchUserDto TwitchUser { get; set; }
    public required MikuTrackDto SelectedTrack { get; set; }
    public required List<MikuTrackDto> AvailableTracks { get; set; }
    public bool SkipAvailableTracksUpdate { get; set; }
}
