using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Обработчик presence для тестов воркера: запоминает входящие снимки.</summary>
internal sealed class RecordingPresenceProcessor : ISteamPresenceProcessor
{
    public int Calls { get; private set; }

    public IReadOnlyList<SteamPresence> Presences { get; private set; } = [];

    /// <summary>Вызывается после обработки: тест может отменить токен.</summary>
    public Action? OnProcess { get; set; }

    public Task ProcessAsync(
        IReadOnlyList<SteamTarget> targets,
        IReadOnlyList<SteamPresence> presences,
        CancellationToken cancellationToken = default
    )
    {
        Calls++;
        Presences = presences;
        OnProcess?.Invoke();

        return Task.CompletedTask;
    }
}
