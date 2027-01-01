using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>
/// Цели в памяти; <see cref="OnListEnabled"/> позволяет тесту подменить момент
/// опроса (например, отменить токен после первого тика).
/// </summary>
internal sealed class InMemoryTargetRepository : ISteamTargetRepository
{
    public List<SteamTarget> Items { get; } = [];

    public Action? OnListEnabled { get; set; }

    public Task<IReadOnlyList<SteamTarget>> ListEnabledAsync(
        CancellationToken cancellationToken = default
    )
    {
        OnListEnabled?.Invoke();

        return Task.FromResult<IReadOnlyList<SteamTarget>>([
            .. Items.Where(target => target.IsEnabled && target.Streamer?.IsEnabled != false),
        ]);
    }

    public Task<SteamTarget?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

    public Task<SteamTarget> AddAsync(
        SteamTarget target,
        CancellationToken cancellationToken = default
    )
    {
        target.Id = Items.Count == 0 ? 1 : Items.Max(item => item.Id) + 1;
        Items.Add(target);

        return Task.FromResult(target);
    }

    public Task<bool> UpdateAsync(SteamTarget target, CancellationToken cancellationToken = default)
    {
        var index = Items.FindIndex(item => item.Id == target.Id);

        if (index < 0)
        {
            return Task.FromResult(false);
        }

        Items[index] = target;

        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.RemoveAll(item => item.Id == id) > 0);
}
