using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Кэш имён игр в памяти.</summary>
internal sealed class InMemoryAppNameRepository : ISteamAppNameRepository
{
    public Dictionary<int, SteamAppName> Items { get; } = [];

    public int SaveCalls { get; private set; }

    public Task<SteamAppName?> GetAsync(int appId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.GetValueOrDefault(appId));

    public Task SaveAsync(SteamAppName appName, CancellationToken cancellationToken = default)
    {
        SaveCalls++;
        Items[appName.AppId] = appName;

        return Task.CompletedTask;
    }
}
