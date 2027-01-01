using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Обработчик приглашений для тестов воркера: запоминает входящие пачки.</summary>
internal sealed class RecordingInviteProcessor : ISteamInviteProcessor
{
    public List<IReadOnlyList<SteamIncomingInvite>> Batches { get; } = [];

    public Task ProcessAsync(
        IReadOnlyList<SteamIncomingInvite> invites,
        CancellationToken cancellationToken = default
    )
    {
        Batches.Add(invites);

        return Task.CompletedTask;
    }
}
