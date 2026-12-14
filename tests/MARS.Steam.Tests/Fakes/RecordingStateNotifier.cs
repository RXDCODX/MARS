using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Запоминает дельты состояния, отправленные воркером.</summary>
internal sealed class RecordingStateNotifier : ISteamStateNotifier
{
    public List<SteamTargetStateDto> States { get; } = [];

    public List<SteamAccountDto> Accounts { get; } = [];

    public Task TargetStateChangedAsync(
        SteamTargetStateDto state,
        CancellationToken cancellationToken = default
    )
    {
        States.Add(state);

        return Task.CompletedTask;
    }

    public Task AccountStatusChangedAsync(
        SteamAccountDto account,
        CancellationToken cancellationToken = default
    )
    {
        Accounts.Add(account);

        return Task.CompletedTask;
    }
}
