using MARS.Alerts.Models;
using MARS.Shared.Contracts.Models;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards.Models;

public class MikuMondayDto
{
    public Guid Id { get; set; }
    public required TwitchUserDto TwitchUser { get; set; }
    public required MikuTrackDto SelectedTrack { get; set; }
    public required List<MikuTrackDto> AvailableTracks { get; set; }
    public bool SkipAvailableTracksUpdate { get; set; }
}
