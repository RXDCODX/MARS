using System.Globalization;
using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using Microsoft.Extensions.Logging;
using SteamKit2;
using SteamKit2.Authentication;
using SteamKit2.Internal;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Вход в Steam из UI: QR-код и логин с паролем.
/// </summary>
/// <remarks>
/// <para>
/// Состояние сессии входа живёт в памяти: это короткий диалог. На диск попадает
/// только refresh token — и только после успешного входа.
/// </para>
/// <para>
/// Вход по паролю может потребовать код Steam Guard. Ожидание кода живёт в
/// фоновой задаче <c>PollingWaitForResultAsync</c>: HTTP-запрос ждёт исход не
/// дольше десяти секунд и возвращает <c>guard-required</c>, а следующий запрос
/// с кодом продолжает ту же попытку, а не начинает новую.
/// </para>
/// <para>
/// Обращения к SteamKit2 спрятаны за делегатами (<c>beginQr</c>,
/// <c>beginCredentials</c>): сеть в тестах не нужна, а поведение класса
/// проверяется подстановкой управляемых сессий.
/// </para>
/// </remarks>
public sealed class SteamLoginSession : ISteamLoginSession, IDisposable
{
    private static readonly TimeSpan AwaitOutcome = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(20);

    private readonly SteamClient _client;
    private readonly ISteamAccountRepository _accounts;
    private readonly SteamConnectionState _connectionState;
    private readonly TimeProvider _timeProvider;
    private readonly IBusinessActivityLogger _businessActivity;
    private readonly ILogger<SteamLoginSession> _logger;
    private readonly TimeSpan _awaitOutcome;
    private readonly Func<CancellationToken, Task<SteamQrLogin>> _beginQr;
    private readonly Func<
        string,
        string,
        SteamGuardAuthenticator,
        CancellationToken,
        Task<SteamCredentialsLogin>
    > _beginCredentials;

    private SteamQrLogin? _qrSession;
    private SteamGuardAuthenticator? _authenticator;
    private Task<SteamAuthTokens>? _credentialsPoll;
    private CancellationTokenSource? _credentialsCancellation;
    private string? _credentialsSteamId;

    public SteamLoginSession(
        ISteamAccountRepository accounts,
        SteamConnectionState connectionState,
        TimeProvider timeProvider,
        IBusinessActivityLogger businessActivity,
        ILogger<SteamLoginSession> logger
    )
        : this(accounts, connectionState, timeProvider, businessActivity, logger, null, null, null)
    { }

    internal SteamLoginSession(
        ISteamAccountRepository accounts,
        SteamConnectionState connectionState,
        TimeProvider timeProvider,
        IBusinessActivityLogger businessActivity,
        ILogger<SteamLoginSession> logger,
        Func<CancellationToken, Task<SteamQrLogin>>? beginQr,
        Func<
            string,
            string,
            SteamGuardAuthenticator,
            CancellationToken,
            Task<SteamCredentialsLogin>
        >? beginCredentials,
        TimeSpan? awaitOutcome
    )
    {
        _accounts = accounts;
        _connectionState = connectionState;
        _timeProvider = timeProvider;
        _businessActivity = businessActivity;
        _logger = logger;
        _awaitOutcome = awaitOutcome ?? AwaitOutcome;

        // Протоколы не ограничиваем: SteamDirectory больше не выдаёт TCP-серверы,
        // и выбор только Tcp оставляет пустой список кандидатов.
        var client = new SteamClient(
            SteamConfiguration.Create(configurator =>
                configurator.WithConnectionTimeout(ConnectTimeout)
            )
        );
        _client = client;

        _beginQr =
            beginQr
            ?? (
                async cancellationToken =>
                {
                    await ConnectAsync(client, cancellationToken);

                    var qr =
                        await client.Authentication.BeginAuthSessionViaQRAsync(
                            new AuthSessionDetails
                            {
                                DeviceFriendlyName = "MARS.Steam",
                                IsPersistentSession = true,
                                PlatformType =
                                    EAuthTokenPlatformType.k_EAuthTokenPlatformType_SteamClient,
                            }
                        ) as QrAuthSession
                        ?? throw new InvalidOperationException("Steam не вернул QR-сессию.");

                    return new SteamQrLogin(
                        qr.ChallengeURL,
                        async () =>
                        {
                            var poll = await qr.PollAuthSessionStatusAsync();

                            return string.IsNullOrEmpty(poll?.RefreshToken)
                                ? null
                                : new SteamAuthTokens(poll.AccountName, poll.RefreshToken);
                        }
                    );
                }
            );

        _beginCredentials =
            beginCredentials
            ?? (
                async (login, password, authenticator, cancellationToken) =>
                {
                    await ConnectAsync(client, cancellationToken);

                    var details = new AuthSessionDetails
                    {
                        DeviceFriendlyName = "MARS.Steam",
                        IsPersistentSession = true,
                        PlatformType = EAuthTokenPlatformType.k_EAuthTokenPlatformType_SteamClient,
                        Username = login,
                        Password = password,
                        Authenticator = authenticator,
                    };

                    var session = await client.Authentication.BeginAuthSessionViaCredentialsAsync(
                        details
                    );

                    return new SteamCredentialsLogin(
                        (session as CredentialsAuthSession)
                            ?.SteamID?.ConvertToUInt64()
                            .ToString(CultureInfo.InvariantCulture),
                        async cancellationToken =>
                        {
                            var result = await session.PollingWaitForResultAsync(cancellationToken);

                            return new SteamAuthTokens(result.AccountName, result.RefreshToken);
                        }
                    );
                }
            );
    }

    public async Task<SteamQrStartDto> StartQrAsync(CancellationToken cancellationToken = default)
    {
        ResetCredentials();

        _qrSession = await _beginQr(cancellationToken);

        return new SteamQrStartDto(_qrSession.ChallengeUrl);
    }

    public async Task<SteamLoginStatusDto> PollQrAsync(
        CancellationToken cancellationToken = default
    )
    {
        var session = _qrSession;

        if (session is null)
        {
            return SteamLoginStatusDto.Failed("QR-сессия не начата.");
        }

        try
        {
            var result = await session.PollAsync();

            if (result is null)
            {
                return SteamLoginStatusDto.Pending;
            }

            _qrSession = null;

            return await StoreAsync(result, null, cancellationToken);
        }
        catch (AuthenticationException ex)
        {
            _qrSession = null;

            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "steam-account",
                    Action = "account-link-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "admin",
                    SubjectType = "steam-account",
                    Summary = "не удалось привязать аккаунт Steam через QR",
                    Level = BusinessActivityLevel.Error,
                }
            );

            return SteamLoginStatusDto.Failed(ex.Message);
        }
    }

    public async Task<SteamLoginStatusDto> LogInAsync(
        SteamCredentialsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (_credentialsPoll is not null)
        {
            if (!string.IsNullOrWhiteSpace(request.GuardCode))
            {
                _authenticator?.Submit(request.GuardCode);
            }

            return await AwaitCredentialsAsync(cancellationToken);
        }

        _qrSession = null;
        _authenticator = new SteamGuardAuthenticator();

        var session = await _beginCredentials(
            request.Login,
            request.Password,
            _authenticator,
            cancellationToken
        );

        _credentialsSteamId = session.SteamId64;
        _credentialsCancellation = new CancellationTokenSource();

        // Фоновая задача, а не await: запрос с кодом Steam Guard придёт
        // отдельным HTTP-вызовом, и ожидание не должно держать первый.
        _credentialsPoll = Task.Run(
            () => session.WaitForResultAsync(_credentialsCancellation.Token),
            CancellationToken.None
        );

        return await AwaitCredentialsAsync(cancellationToken);
    }

    public void Dispose()
    {
        ResetCredentials();
        ResetQr();

        try
        {
            _client.Disconnect();
        }
        catch (Exception ex)
        {
            // SteamKit2 3.5.0 падает при закрытии WebSocket, но клиент уже не нужен.
            _logger.LogDebug(ex, "Ошибка при отключении от Steam");
        }
    }

    /// <summary>
    /// Подключает клиент к CM: SteamKit2 отказывается начинать вход без соединения.
    /// </summary>
    private static async Task ConnectAsync(SteamClient client, CancellationToken cancellationToken)
    {
        if (client.IsConnected)
        {
            return;
        }

        // Колбэки прошлой попытки могли остаться в очереди и выдать себя за исход текущей.
        while (client.GetCallback() is not null) { }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ConnectTimeout);

        client.Connect();

        try
        {
            while (!client.IsConnected)
            {
                var callback = await client.WaitForCallbackAsync(timeout.Token);

                if (callback is SteamClient.DisconnectedCallback)
                {
                    throw new InvalidOperationException("Steam закрыл соединение.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException("Steam не ответил на подключение за 20 секунд.");
        }
    }

    private async Task<SteamLoginStatusDto> AwaitCredentialsAsync(
        CancellationToken cancellationToken
    )
    {
        var poll = _credentialsPoll;

        if (poll is null)
        {
            return SteamLoginStatusDto.Failed("Вход по логину и паролю не начат.");
        }

        var completed = await Task.WhenAny(poll, Task.Delay(_awaitOutcome, cancellationToken));

        if (completed != poll)
        {
            return _authenticator?.NeedsCode == true
                ? SteamLoginStatusDto.GuardRequired(
                    _authenticator.CodeKind ?? "device",
                    _authenticator.EmailDomain
                )
                : SteamLoginStatusDto.Pending;
        }

        try
        {
            var result = await poll;
            var steamId = _credentialsSteamId;

            ResetCredentials();

            return await StoreAsync(result, steamId, cancellationToken);
        }
        catch (AuthenticationException ex)
        {
            _logger.LogWarning(ex, "Steam отказал во входе по логину и паролю");
            _connectionState.ReportFailure(ex.Message);
            ResetCredentials();

            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "steam-account",
                    Action = "account-link-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "admin",
                    SubjectType = "steam-account",
                    Summary = "не удалось привязать аккаунт Steam по логину и паролю",
                    Level = BusinessActivityLevel.Error,
                }
            );

            return SteamLoginStatusDto.Failed(ex.Message);
        }
        catch (OperationCanceledException)
        {
            ResetCredentials();

            return SteamLoginStatusDto.Failed("Вход отменён.");
        }
    }

    private async Task<SteamLoginStatusDto> StoreAsync(
        SteamAuthTokens result,
        string? steamId,
        CancellationToken cancellationToken
    )
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var account =
            await _accounts.GetAsync(cancellationToken) ?? new SteamAccount { CreatedAtUtc = now };

        if (steamId is not null)
        {
            account.SteamId64 = steamId;
        }

        account.AccountName = result.AccountName ?? account.AccountName;
        account.RefreshToken = result.RefreshToken;
        account.LastError = null;

        await _accounts.SaveAsync(account, cancellationToken);

        _logger.LogInformation("Вход в Steam выполнен, refresh token сохранён");

        _businessActivity.Log(
            new BusinessActivity
            {
                Category = "steam-account",
                Action = "account-linked",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "steam-account",
                SubjectId = account.SteamId64,
                Summary = "учётная запись Steam привязана",
            }
        );

        return SteamLoginStatusDto.Succeeded(account.SteamId64, account.AccountName);
    }

    private void ResetCredentials()
    {
        _credentialsCancellation?.Cancel();
        _credentialsCancellation?.Dispose();
        _credentialsCancellation = null;
        _credentialsPoll = null;
        _credentialsSteamId = null;
        _authenticator = null;
    }

    private void ResetQr() => _qrSession = null;
}
