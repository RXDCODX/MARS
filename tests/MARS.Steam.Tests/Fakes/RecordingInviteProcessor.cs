using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Обработчик приглашений для тестов воркера: запоминает входящие пачки.</summary>
internal sealed class RecordingInviteProcessor : ISteamInviteProcessor
{
    public List<IReadOnlyList<SteamIncomingInvite>> Batches { get; } = [];

    public Exception? Exception { get; set; }

    public Task ProcessAsync(
        IReadOnlyList<SteamIncomingInvite> invites,
        CancellationToken cancellationToken = default
    )
    {
        Batches.Add(invites);

        if (Exception is not null)
        {
            throw Exception;
        }

        return Task.CompletedTask;
    }
}
