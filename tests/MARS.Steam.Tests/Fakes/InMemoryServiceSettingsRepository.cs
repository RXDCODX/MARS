using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Настройки сервиса в памяти для тестов без базы.</summary>
internal sealed class InMemoryServiceSettingsRepository : ISteamServiceSettingsRepository
{
    public SteamServiceSettings Settings { get; set; } = new();

    public Task<SteamServiceSettings> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(
            new SteamServiceSettings
            {
                Id = Settings.Id,
                ForwardLobbyInvites = Settings.ForwardLobbyInvites,
            }
        );

    public Task SaveAsync(
        SteamServiceSettings settings,
        CancellationToken cancellationToken = default
    )
    {
        Settings = new SteamServiceSettings
        {
            Id = settings.Id,
            ForwardLobbyInvites = settings.ForwardLobbyInvites,
        };

        return Task.CompletedTask;
    }
}
