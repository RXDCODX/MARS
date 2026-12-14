using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Стримеры в памяти: список, правка и каскадное удаление целей.</summary>
internal sealed class InMemoryStreamerRepository : ISteamStreamerRepository
{
    public List<SteamStreamer> Items { get; } = [];

    public Task<IReadOnlyList<SteamStreamer>> ListAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<SteamStreamer>>(Items);

    public Task<SteamStreamer?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(streamer => streamer.Id == id));

    public Task<SteamStreamer> AddAsync(
        SteamStreamer streamer,
        CancellationToken cancellationToken = default
    )
    {
        streamer.Id = Items.Count == 0 ? 1 : Items.Max(item => item.Id) + 1;
        Items.Add(streamer);

        return Task.FromResult(streamer);
    }

    public Task<bool> UpdateAsync(
        SteamStreamer streamer,
        CancellationToken cancellationToken = default
    )
    {
        var index = Items.FindIndex(item => item.Id == streamer.Id);

        if (index < 0)
        {
            return Task.FromResult(false);
        }

        Items[index] = streamer;

        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.RemoveAll(item => item.Id == id) > 0);
}
