using MARS.MediaStorage.Models;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Twitch.Models;

public class MikuMondayEvent : OverlayEventAbstract
{
    public Guid Id { get; set; }
    public TwitchUserDto? TwitchUser { get; set; }
    public MikuTrackDto? SelectedTrack { get; set; }
    public List<MikuTrackDto>? AvailableTracks { get; set; }
    public bool SkipAvailableTracksUpdate { get; set; }
}
