using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>
/// Сессия Steam для тестов: дружба, подключение и исход входа управляются
/// тестом, сеть не нужна.
/// </summary>
internal sealed class FakeSteamSession : ISteamSession
{
    private readonly HashSet<string> _friends = new(StringComparer.Ordinal);

    public bool IsConnected { get; set; } = true;

    public bool IsSessionReplaced { get; set; }

    public string? SteamId64 { get; set; } = "76561197960287930";

    public string? AccountName { get; set; } = "mars";

    public SteamLogonResult LogOnResult { get; set; } = SteamLogonResult.Ok();

    /// <summary>Действие, выполняемое во время попытки входа (например, обрыв).</summary>
    public Action? OnLogOn { get; set; }

    public IReadOnlyList<SteamPresence> Presences { get; set; } = [];

    /// <summary>Сколько раз воркер пытался войти.</summary>
    public int LogOnCalls { get; private set; }

    public void AddFriend(string steamId64) => _friends.Add(steamId64);

    public bool IsFriend(string steamId64) => _friends.Contains(steamId64);

    public Task<SteamLogonResult> LogOnAsync(
        string? accountName,
        string refreshToken,
        CancellationToken cancellationToken = default
    )
    {
        LogOnCalls++;
        OnLogOn?.Invoke();

        return Task.FromResult(LogOnResult);
    }

    public Task<IReadOnlyList<SteamPresence>> RequestPresenceAsync(
        IReadOnlyCollection<string> steamIds,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Presences);

    public Task<SteamLobbyDetails?> GetLobbyDetailsAsync(
        int appId,
        string lobbyId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<SteamLobbyDetails?>(null);

    public Task DisconnectAsync()
    {
        IsConnected = false;

        return Task.CompletedTask;
    }
}
