using MARS.Steam.Application.Models;
using MARS.Steam.Application.Services;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Снимок состояния для тестов контроллера и хаба.</summary>
internal sealed class StubStatusService : ISteamStatusService
{
    public SteamSnapshotDto Snapshot { get; set; } = new(null, []);

    public Task<SteamSnapshotDto> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Snapshot);

    public Task<IReadOnlyList<SteamTargetStateDto>> GetTargetStatesAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Snapshot.Targets);
}
