using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryManagedCookieStore : IManagedCookieStore
{
    private readonly Lock _lock = new();
    private readonly List<StoredManagedCookieJar> _rows = [];
    private int _activeSaves;

    public bool FailLoads { get; set; }

    public bool FailSaves { get; set; }

    public bool FailDeletes { get; set; }

    public bool FailVerificationUpdate { get; set; }

    public TimeSpan SaveDelay { get; set; }

    public int MaxConcurrentSaves { get; private set; }

    public int LoadCount { get; private set; }

    public int EnsureReadyCount { get; private set; }

    public IReadOnlyList<StoredManagedCookieJar> Rows
    {
        get
        {
            lock (_lock)
            {
                return _rows.ToList();
            }
        }
    }

    public Task EnsureReadyAsync(CancellationToken cancellationToken)
    {
        EnsureReadyCount++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StoredManagedCookieJar>> LoadAllAsync(
        CancellationToken cancellationToken
    )
    {
        LoadCount++;

        if (FailLoads)
        {
            return Task.FromException<IReadOnlyList<StoredManagedCookieJar>>(
                new InvalidOperationException("storage down")
            );
        }

        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<StoredManagedCookieJar>>(_rows.ToList());
        }
    }

    public async Task<StoredManagedCookieJar> SaveAsync(
        NewManagedCookieJar jar,
        CancellationToken cancellationToken
    )
    {
        if (FailSaves)
        {
            throw new InvalidOperationException("storage down");
        }

        var active = Interlocked.Increment(ref _activeSaves);
        MaxConcurrentSaves = Math.Max(MaxConcurrentSaves, active);

        try
        {
            if (SaveDelay > TimeSpan.Zero)
            {
                await Task.Delay(SaveDelay, cancellationToken);
            }

            lock (_lock)
            {
                var existing = _rows.FirstOrDefault(item => item.Provider == jar.Provider);
                var revision = existing is null ? 1 : existing.Revision + 1;
                var stored = new StoredManagedCookieJar(
                    jar.Provider,
                    jar.EncryptedPayload,
                    revision,
                    jar.CookieCount,
                    jar.Domains,
                    jar.UpdatedAtUtc,
                    jar.VerifiedAtUtc,
                    jar.VerificationStatus,
                    jar.VerificationMessage
                );
                _rows.RemoveAll(item => item.Provider == jar.Provider);
                _rows.Add(stored);

                return stored;
            }
        }
        finally
        {
            Interlocked.Decrement(ref _activeSaves);
        }
    }

    public Task<StoredManagedCookieJar?> TryUpdateVerificationAsync(
        string provider,
        int expectedRevision,
        string verificationStatus,
        string? verificationMessage,
        DateTimeOffset? verifiedAtUtc,
        CancellationToken cancellationToken
    )
    {
        if (FailVerificationUpdate)
        {
            return Task.FromException<StoredManagedCookieJar?>(
                new InvalidOperationException("storage down")
            );
        }

        if (!CookieProviderIds.TryParse(provider, out var providerKind))
        {
            throw new ArgumentException("Unknown provider", nameof(provider));
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == providerKind);
            if (index < 0 || _rows[index].Revision != expectedRevision)
            {
                return Task.FromResult<StoredManagedCookieJar?>(null);
            }

            var existing = _rows[index];
            var updated = existing with
            {
                Revision = existing.Revision + 1,
                VerificationStatus = verificationStatus,
                VerificationMessage = verificationMessage,
                VerifiedAtUtc = verifiedAtUtc,
            };
            _rows[index] = updated;

            return Task.FromResult<StoredManagedCookieJar?>(updated);
        }
    }

    public Task<bool> DeleteAsync(
        string provider,
        int? expectedRevision,
        CancellationToken cancellationToken
    )
    {
        if (FailDeletes)
        {
            return Task.FromException<bool>(new InvalidOperationException("storage down"));
        }

        if (!CookieProviderIds.TryParse(provider, out var providerKind))
        {
            throw new ArgumentException("Unknown provider", nameof(provider));
        }

        lock (_lock)
        {
            var existing = _rows.FirstOrDefault(item => item.Provider == providerKind);
            if (existing is null)
            {
                return Task.FromResult(true);
            }

            if (expectedRevision is not null && existing.Revision != expectedRevision)
            {
                return Task.FromResult(false);
            }

            _rows.Remove(existing);

            return Task.FromResult(true);
        }
    }
}
