using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryCookieUserscriptStateStore : ICookieUserscriptStateStore
{
    private readonly Lock _lock = new();
    private readonly List<CookieUserscriptState> _rows = [];

    public bool FailReads { get; set; }

    public bool FailWrites { get; set; }

    public IReadOnlyList<CookieUserscriptState> Rows
    {
        get
        {
            lock (_lock)
            {
                return _rows.ToList();
            }
        }
    }

    public void Seed(CookieUserscriptState state)
    {
        lock (_lock)
        {
            _rows.RemoveAll(item => item.Provider == state.Provider);
            _rows.Add(state);
        }
    }

    public Task<IReadOnlyList<CookieUserscriptState>> GetAllAsync(
        CancellationToken cancellationToken
    )
    {
        if (FailReads)
        {
            return Task.FromException<IReadOnlyList<CookieUserscriptState>>(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<CookieUserscriptState>>(_rows.ToList());
        }
    }

    public Task RecordHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);

            if (index < 0)
            {
                _rows.Add(
                    new CookieUserscriptState(
                        provider,
                        seenAtUtc,
                        kind,
                        loaderVersion,
                        scriptRevision,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        [],
                        null,
                        null,
                        null
                    )
                );

                return Task.CompletedTask;
            }

            var existing = _rows[index];

            if (existing.LastSeenAtUtc is not null && existing.LastSeenAtUtc > seenAtUtc)
            {
                return Task.CompletedTask;
            }

            _rows[index] = existing with
            {
                LastSeenAtUtc = seenAtUtc,
                LastSeenKind = kind,
                LoaderVersion = loaderVersion ?? existing.LoaderVersion,
                ScriptRevision = scriptRevision ?? existing.ScriptRevision,
            };
        }

        return Task.CompletedTask;
    }

    public Task RecordClientLogAsync(
        CookieProvider provider,
        DateTimeOffset occurredAtUtc,
        string level,
        string action,
        string message,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(provider) : _rows[index];

            if (existing.LastSeenAtUtc is not null && existing.LastSeenAtUtc > occurredAtUtc)
            {
                return Task.CompletedTask;
            }

            var updated = existing with
            {
                LastSeenAtUtc = occurredAtUtc,
                LastSeenKind = action,
                LoaderVersion = loaderVersion ?? existing.LoaderVersion,
                ScriptRevision = scriptRevision ?? existing.ScriptRevision,
                LastClientLogAtUtc = occurredAtUtc,
                LastClientLogLevel = level,
                LastClientLogAction = action,
                LastClientLogMessage = message,
            };

            if (index < 0)
            {
                _rows.Add(updated);
            }
            else
            {
                _rows[index] = updated;
            }
        }

        return Task.CompletedTask;
    }

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) =>
        RecordVersionAsync(
            provider,
            loaderVersion,
            scriptRevision,
            DateTimeOffset.UtcNow,
            cancellationToken
        );

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset observedAtUtc,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(provider) : _rows[index];

            if (existing.LastSeenAtUtc is not null && existing.LastSeenAtUtc > observedAtUtc)
            {
                return Task.CompletedTask;
            }

            var updated = existing with
            {
                LastSeenAtUtc = observedAtUtc,
                LastSeenKind = existing.LastSeenKind ?? "sync",
                LoaderVersion = loaderVersion ?? existing.LoaderVersion,
                ScriptRevision = scriptRevision ?? existing.ScriptRevision,
            };

            if (index < 0)
            {
                _rows.Add(updated);
            }
            else
            {
                _rows[index] = updated;
            }
        }

        return Task.CompletedTask;
    }

    public Task RecordUserscriptHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        IReadOnlyList<string>? capabilities,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(provider) : _rows[index];

            if (existing.LastSeenAtUtc is not null && existing.LastSeenAtUtc > seenAtUtc)
            {
                return Task.CompletedTask;
            }

            var normalizedCapabilities = capabilities is null
                ? existing.Capabilities
                : UserscriptCapabilityConstants
                    .All.Where(key => capabilities.Contains(key, StringComparer.Ordinal))
                    .ToList();
            var updated = existing with
            {
                LastSeenAtUtc = seenAtUtc,
                LastSeenKind = kind,
                LoaderVersion = loaderVersion ?? existing.LoaderVersion,
                ScriptRevision = scriptRevision ?? existing.ScriptRevision,
                Capabilities = normalizedCapabilities,
                CapabilitiesUpdatedAtUtc = capabilities is null
                    ? existing.CapabilitiesUpdatedAtUtc
                    : seenAtUtc,
            };

            if (index < 0)
            {
                _rows.Add(updated);
            }
            else
            {
                _rows[index] = updated;
            }
        }

        return Task.CompletedTask;
    }

    public Task RequestSyncAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(provider) : _rows[index];
            var requestedAt =
                existing.SyncRequestedAtUtc is not null
                && existing.SyncRequestedAtUtc > requestedAtUtc
                    ? existing.SyncRequestedAtUtc
                    : requestedAtUtc;

            UpdateRow(index, existing with { SyncRequestedAtUtc = requestedAt });
        }

        return Task.CompletedTask;
    }

    public Task RequestPingAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    )
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(provider) : _rows[index];
            var requestedAt =
                existing.PingRequestedAtUtc is not null
                && existing.PingRequestedAtUtc > requestedAtUtc
                    ? existing.PingRequestedAtUtc
                    : requestedAtUtc;

            UpdateRow(index, existing with { PingRequestedAtUtc = requestedAt });
        }

        return Task.CompletedTask;
    }

    private void UpdateRow(int index, CookieUserscriptState updated)
    {
        if (index < 0)
        {
            _rows.Add(updated);
        }
        else
        {
            _rows[index] = updated;
        }
    }

    public Task RecordSyncAsync(CookieSyncAttempt attempt, CancellationToken cancellationToken)
    {
        if (FailWrites)
        {
            return Task.FromException(
                new InvalidOperationException("userscript state storage down")
            );
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == attempt.Provider);
            var existing = index < 0 ? CookieUserscriptState.Empty(attempt.Provider) : _rows[index];

            if (
                existing.LastSyncAtUtc is not null
                && existing.LastSyncAtUtc > attempt.OccurredAtUtc
            )
            {
                return Task.CompletedTask;
            }

            var updated = existing with
            {
                LastSyncAtUtc = attempt.OccurredAtUtc,
                LastSyncOutcome = attempt.Outcome,
                LastSyncMessage = attempt.Message,
                LastSyncCookieCount = attempt.CookieCount,
                LastSyncDomains = attempt.Domains,
                LastSyncRevision = attempt.Revision,
                LastSyncComparedJarRevision = attempt.ComparedJarRevision,
                LastSyncMatchesJar = attempt.MatchesStoredJar,
            };

            if (index < 0)
            {
                _rows.Add(updated);
            }
            else
            {
                _rows[index] = updated;
            }
        }

        return Task.CompletedTask;
    }
}
