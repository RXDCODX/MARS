using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using SteamKit2.Authentication;

namespace MARS.Steam.Tests;

/// <summary>
/// Вход в Steam из UI: QR-код и логин с паролем с кодом Steam Guard.
/// </summary>
/// <remarks>
/// SteamKit2 подменён делегатами: тест управляет сессиями и не ходит в сеть.
/// </remarks>
public sealed class SteamLoginSessionTests
{
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(50);

    [Fact]
    public void PublicConstructorAndDisposeWork()
    {
        var session = new SteamLoginSession(
            new InMemoryAccountRepository(),
            new SteamConnectionState(),
            TimeProvider.System,
            new RecordingActivityLogger(),
            NullLogger<SteamLoginSession>.Instance
        );

        session.Dispose();
    }

    [Fact]
    public async Task QrLoginStoresTokenAndAccountName()
    {
        var accounts = new InMemoryAccountRepository();
        var activity = new RecordingActivityLogger();
        var polls = 0;
        using var session = Create(
            accounts,
            activity: activity,
            beginQr: _ =>
                Task.FromResult(
                    new SteamQrLogin(
                        "https://qr",
                        () =>
                            Task.FromResult<SteamAuthTokens?>(
                                Interlocked.Increment(ref polls) == 1
                                    ? null
                                    : new SteamAuthTokens("mars", "refresh-token")
                            )
                    )
                )
        );

        var started = await session.StartQrAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https://qr", started.ChallengeUrl);

        Assert.Equal(
            "pending",
            (await session.PollQrAsync(TestContext.Current.CancellationToken)).Status
        );

        var result = await session.PollQrAsync(TestContext.Current.CancellationToken);

        Assert.Equal("succeeded", result.Status);
        Assert.Equal("mars", result.AccountName);
        Assert.NotNull(accounts.Account);
        Assert.Equal("refresh-token", accounts.Account!.RefreshToken);
        Assert.Equal("mars", accounts.Account.AccountName);
        Assert.Null(accounts.Account.SteamId64);
        Assert.Contains(
            activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "account-linked"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task QrPollWithoutSessionFails()
    {
        using var session = Create(new InMemoryAccountRepository());

        var result = await session.PollQrAsync(TestContext.Current.CancellationToken);

        Assert.Equal("failed", result.Status);
        Assert.Contains("не начата", result.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task QrRejectionIsReportedAndClearsSession()
    {
        var activity = new RecordingActivityLogger();
        using var session = Create(
            new InMemoryAccountRepository(),
            activity: activity,
            beginQr: _ =>
                Task.FromResult(
                    new SteamQrLogin(
                        "https://qr",
                        () => throw new AuthenticationException("QR истёк")
                    )
                )
        );

        await session.StartQrAsync(TestContext.Current.CancellationToken);
        var result = await session.PollQrAsync(TestContext.Current.CancellationToken);

        Assert.Equal("failed", result.Status);
        Assert.Equal("QR истёк", result.Message);
        Assert.Contains(
            activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "account-link-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task CredentialsLoginRequiresGuardCodeThenSucceeds()
    {
        var accounts = new InMemoryAccountRepository();
        SteamGuardAuthenticator? captured = null;

        using var session = Create(
            accounts,
            beginCredentials: (login, _, authenticator, _) =>
            {
                captured = authenticator;

                return Task.FromResult(
                    new SteamCredentialsLogin(
                        "76561197960287930",
                        async cancellationToken =>
                        {
                            var code = await authenticator.GetEmailCodeAsync(
                                "mars@example.invalid",
                                false
                            );
                            return new SteamAuthTokens(login, $"token-{code}");
                        }
                    )
                );
            }
        );

        var guard = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", null),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("guard-required", guard.Status);
        Assert.Contains("email", guard.Message ?? string.Empty, StringComparison.Ordinal);
        Assert.NotNull(captured);
        Assert.True(captured!.NeedsCode);

        var succeeded = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", "12345"),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("succeeded", succeeded.Status);
        Assert.Equal("76561197960287930", succeeded.SteamId64);
        Assert.Equal("token-12345", accounts.Account?.RefreshToken);
    }

    [Fact]
    public async Task CredentialsLoginReportsPendingWhileSteamSilent()
    {
        using var session = Create(
            new InMemoryAccountRepository(),
            beginCredentials: (_, _, _, _) =>
                Task.FromResult(
                    new SteamCredentialsLogin(
                        "76561197960287930",
                        async cancellationToken =>
                        {
                            await Task.Delay(Timeout.Infinite, cancellationToken);
                            return new SteamAuthTokens("mars", "token");
                        }
                    )
                )
        );

        var result = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", null),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("pending", result.Status);
    }

    [Fact]
    public async Task CredentialsRejectionRecordsError()
    {
        var state = new SteamConnectionState();
        var activity = new RecordingActivityLogger();
        using var session = Create(
            new InMemoryAccountRepository(),
            state: state,
            activity: activity,
            beginCredentials: (_, _, _, _) =>
                Task.FromResult(
                    new SteamCredentialsLogin(
                        "76561197960287930",
                        _ =>
                            Task.FromException<SteamAuthTokens>(
                                new AuthenticationException("Неверный пароль")
                            )
                    )
                )
        );

        var result = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", null),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("failed", result.Status);
        Assert.Equal("Неверный пароль", result.Message);
        Assert.Equal("Неверный пароль", state.LastError);
        Assert.Contains(
            activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "account-link-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task CancelledCredentialsLoginIsReported()
    {
        using var session = Create(
            new InMemoryAccountRepository(),
            beginCredentials: (_, _, _, _) =>
                Task.FromResult(
                    new SteamCredentialsLogin(
                        "76561197960287930",
                        _ =>
                            Task.FromException<SteamAuthTokens>(
                                new OperationCanceledException("отменено")
                            )
                    )
                )
        );

        var result = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", null),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("failed", result.Status);
        Assert.Equal("Вход отменён.", result.Message);
    }

    [Fact]
    public async Task StartingQrDropsPendingCredentials()
    {
        using var session = Create(
            new InMemoryAccountRepository(),
            beginQr: _ =>
                Task.FromResult(
                    new SteamQrLogin("https://qr", () => Task.FromResult<SteamAuthTokens?>(null))
                ),
            beginCredentials: (_, _, _, _) =>
                Task.FromResult(
                    new SteamCredentialsLogin(
                        "76561197960287930",
                        async cancellationToken =>
                        {
                            await Task.Delay(Timeout.Infinite, cancellationToken);
                            return new SteamAuthTokens("mars", "token");
                        }
                    )
                )
        );

        await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", null),
            TestContext.Current.CancellationToken
        );
        await session.StartQrAsync(TestContext.Current.CancellationToken);

        // После сброса парольная сессия не продолжается: ожидание кода больше не требуется.
        var result = await session.LogInAsync(
            new SteamCredentialsRequest("mars", "password", "12345"),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("pending", result.Status);
    }

    [Fact]
    public async Task ExistingAccountKeepsNameWhenSteamOmitsIt()
    {
        var accounts = new InMemoryAccountRepository
        {
            Account = new MARS.Steam.Domain.Entities.SteamAccount
            {
                Id = 1,
                SteamId64 = "76561197960287930",
                AccountName = "mars",
            },
        };
        using var session = Create(
            accounts,
            beginQr: _ =>
                Task.FromResult(
                    new SteamQrLogin(
                        "https://qr",
                        () =>
                            Task.FromResult<SteamAuthTokens?>(
                                new SteamAuthTokens(null, "refresh-token")
                            )
                    )
                )
        );

        await session.StartQrAsync(TestContext.Current.CancellationToken);
        var result = await session.PollQrAsync(TestContext.Current.CancellationToken);

        Assert.Equal("succeeded", result.Status);
        Assert.Equal("mars", accounts.Account?.AccountName);
        Assert.Equal("76561197960287930", accounts.Account?.SteamId64);
        Assert.Equal("refresh-token", accounts.Account?.RefreshToken);
    }

    [Fact]
    public async Task SucceededStatusCarriesTokenPresence()
    {
        var status = SteamLoginStatusDto.Succeeded(null, "mars");

        Assert.Equal("succeeded", status.Status);
        Assert.Null(status.SteamId64);

        var pending = SteamLoginStatusDto.Pending;

        Assert.Equal("pending", pending.Status);
    }

    private static SteamLoginSession Create(
        InMemoryAccountRepository accounts,
        SteamLoginSessionBeginQr? beginQr = null,
        Func<
            string,
            string,
            SteamGuardAuthenticator,
            CancellationToken,
            Task<SteamCredentialsLogin>
        >? beginCredentials = null,
        SteamConnectionState? state = null,
        RecordingActivityLogger? activity = null
    ) =>
        new(
            accounts,
            state ?? new SteamConnectionState(),
            TimeProvider.System,
            activity ?? new RecordingActivityLogger(),
            NullLogger<SteamLoginSession>.Instance,
            beginQr is null ? null : ct => beginQr(ct),
            beginCredentials,
            ShortWait
        );

    private delegate Task<SteamQrLogin> SteamLoginSessionBeginQr(
        CancellationToken cancellationToken
    );
}
