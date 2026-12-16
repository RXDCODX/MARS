using MARS.Tekken.Application.Models;

namespace MARS.Tekken.Application.Ports;

public interface ISteamProfileClient
{
    Task<SteamPublicProfile?> GetPublicProfileAsync(
        string steamId64,
        CancellationToken cancellationToken = default
    );
}
