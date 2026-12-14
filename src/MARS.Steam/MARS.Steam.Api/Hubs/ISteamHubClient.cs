using MARS.Steam.Application.Models;

namespace MARS.Steam.Api.Hubs;

/// <summary>
/// Сообщения хаба <c>/hubs/steam</c> для UI.
/// </summary>
/// <remarks>
/// При подключении клиент получает <see cref="Snapshot"/>, дальше приходят
/// только дельты: перерисовывать весь экран на каждое лобби не нужно.
/// </remarks>
public interface ISteamHubClient
{
    Task Snapshot(SteamSnapshotDto snapshot);

    Task TargetStateChanged(SteamTargetStateDto state);

    Task AccountStatusChanged(SteamAccountDto account);
}
