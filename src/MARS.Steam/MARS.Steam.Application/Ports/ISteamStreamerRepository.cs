using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Стримеры со своими целями. Список отдаётся вместе с целями: экран
/// управления показывает их вложенно, и отдельный запрос на каждого стримера
/// означал бы N+1 на каждый рендер.
/// </summary>
public interface ISteamStreamerRepository
{
    Task<IReadOnlyList<SteamStreamer>> ListAsync(CancellationToken cancellationToken = default);

    Task<SteamStreamer?> GetAsync(long id, CancellationToken cancellationToken = default);

    Task<SteamStreamer> AddAsync(
        SteamStreamer streamer,
        CancellationToken cancellationToken = default
    );

    Task<bool> UpdateAsync(SteamStreamer streamer, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default);
}
