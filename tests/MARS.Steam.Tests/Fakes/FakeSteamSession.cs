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

    public List<SteamIncomingInvite> PendingInvites { get; } = [];

    public IReadOnlyList<SteamIncomingInvite> TakePendingInvites()
    {
        var invites = PendingInvites.ToList();
        PendingInvites.Clear();

        return invites;
    }

    public Dictionary<string, SteamPresenceSnapshot> PresenceSnapshots { get; } =
        new(StringComparer.Ordinal);

    public SteamPresenceSnapshot DefaultPresenceSnapshot { get; set; } = new(true, true, 0);

    public SteamPresenceSnapshot GetPresenceSnapshot(string steamId64) =>
        PresenceSnapshots.TryGetValue(steamId64, out var snapshot)
            ? snapshot
            : DefaultPresenceSnapshot;

    /// <summary>Сколько раз воркер пытался войти.</summary>
    public int LogOnCalls { get; private set; }

    public SteamFriendInviteResult InviteFriendResult { get; set; } =
        SteamFriendInviteResult.Ok("Запрос в друзья отправлен.");

    public Exception? InviteFriendException { get; set; }

    /// <summary>Подмена поведения инвайта: ожидание, исключение и т. п.</summary>
    public Func<
        string,
        CancellationToken,
        Task<SteamFriendInviteResult>
    >? OnInviteFriend { get; set; }

    private readonly object _inviteLock = new();
    private readonly List<string> _inviteFriendCalls = [];

    public IReadOnlyList<string> InviteFriendCalls
    {
        get
        {
            lock (_inviteLock)
            {
                return [.. _inviteFriendCalls];
            }
        }
    }

    /// <summary>Сигнал о первом вызове инвайта без опроса.</summary>
    public TaskCompletionSource<string> FirstInviteCall { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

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

    public Task<SteamFriendInviteResult> InviteFriendAsync(
        string steamId64,
        CancellationToken cancellationToken = default
    )
    {
        lock (_inviteLock)
        {
            _inviteFriendCalls.Add(steamId64);
        }

        FirstInviteCall.TrySetResult(steamId64);

        if (OnInviteFriend is not null)
        {
            return OnInviteFriend(steamId64, cancellationToken);
        }

        if (InviteFriendException is not null)
        {
            throw InviteFriendException;
        }

        return Task.FromResult(InviteFriendResult);
    }

    public Task DisconnectAsync()
    {
        IsConnected = false;

        return Task.CompletedTask;
    }
}
