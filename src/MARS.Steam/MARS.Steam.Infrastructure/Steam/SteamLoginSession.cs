using System.Globalization;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Steam;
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
/// </remarks>
public sealed class SteamLoginSession : ISteamLoginSession, IDisposable
{
    private static readonly TimeSpan AwaitOutcome = TimeSpan.FromSeconds(10);

    private readonly SteamClient _client;
    private readonly ISteamAccountRepository _accounts;
    private readonly SteamConnectionState _connectionState;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SteamLoginSession> _logger;

    private QrAuthSession? _qrSession;
    private DeferredAuthenticator? _authenticator;
    private Task<AuthPollResult>? _credentialsPoll;
    private CancellationTokenSource? _credentialsCancellation;
    private SteamID? _credentialsSteamId;

    public SteamLoginSession(
        ISteamAccountRepository accounts,
        SteamConnectionState connectionState,
        TimeProvider timeProvider,
        ILogger<SteamLoginSession> logger
    )
    {
        _accounts = accounts;
        _connectionState = connectionState;
        _timeProvider = timeProvider;
        _logger = logger;
        _client = new SteamClient(
            SteamConfiguration.Create(configurator =>
                configurator.WithProtocolTypes(ProtocolTypes.Tcp)
            )
        );
    }

    public async Task<SteamQrStartDto> StartQrAsync(CancellationToken cancellationToken = default)
    {
        ResetCredentials();

        _qrSession =
            await _client.Authentication.BeginAuthSessionViaQRAsync(Details()) as QrAuthSession
            ?? throw new InvalidOperationException("Steam не вернул QR-сессию.");

        return new SteamQrStartDto(_qrSession.ChallengeURL);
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
            var result = await session.PollAuthSessionStatusAsync();

            if (string.IsNullOrEmpty(result?.RefreshToken))
            {
                return SteamLoginStatusDto.Pending;
            }

            _qrSession = null;

            return await StoreAsync(result, null, cancellationToken);
        }
        catch (AuthenticationException ex)
        {
            _qrSession = null;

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
        _authenticator = new DeferredAuthenticator();

        var details = Details();
        details.Username = request.Login;
        details.Password = request.Password;
        details.Authenticator = _authenticator;

        var session = await _client.Authentication.BeginAuthSessionViaCredentialsAsync(details);

        _credentialsSteamId = (session as CredentialsAuthSession)?.SteamID;
        _credentialsCancellation = new CancellationTokenSource();

        // Фоновая задача, а не await: запрос с кодом Steam Guard придёт
        // отдельным HTTP-вызовом, и ожидание не должно держать первый.
        _credentialsPoll = Task.Run(
            () => session.PollingWaitForResultAsync(_credentialsCancellation.Token),
            CancellationToken.None
        );

        return await AwaitCredentialsAsync(cancellationToken);
    }

    public void Dispose()
    {
        ResetCredentials();
        ResetQr();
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

        var completed = await Task.WhenAny(poll, Task.Delay(AwaitOutcome, cancellationToken));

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

            return SteamLoginStatusDto.Failed(ex.Message);
        }
        catch (OperationCanceledException)
        {
            ResetCredentials();

            return SteamLoginStatusDto.Failed("Вход отменён.");
        }
    }

    private async Task<SteamLoginStatusDto> StoreAsync(
        AuthPollResult result,
        SteamID? steamId,
        CancellationToken cancellationToken
    )
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var account =
            await _accounts.GetAsync(cancellationToken) ?? new SteamAccount { CreatedAtUtc = now };

        if (steamId is not null)
        {
            account.SteamId64 = steamId.ConvertToUInt64().ToString(CultureInfo.InvariantCulture);
        }

        account.AccountName = result.AccountName ?? account.AccountName;
        account.RefreshToken = result.RefreshToken;
        account.LastError = null;

        await _accounts.SaveAsync(account, cancellationToken);

        _logger.LogInformation("Вход в Steam выполнен, refresh token сохранён");

        return SteamLoginStatusDto.Succeeded(account.SteamId64, account.AccountName);
    }

    private static AuthSessionDetails Details() =>
        new()
        {
            DeviceFriendlyName = "MARS.Steam",
            IsPersistentSession = true,
            PlatformType = EAuthTokenPlatformType.k_EAuthTokenPlatformType_SteamClient,
        };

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

    /// <summary>
    /// Ждёт код Steam Guard от HTTP-вызова.
    /// </summary>
    /// <remarks>
    /// SteamKit2 запрашивает код через <see cref="IAuthenticator"/>; положить
    /// его в запрос заранее нельзя, потому что тип кода (почта или устройство)
    /// известен только Steam.
    /// </remarks>
    private sealed class DeferredAuthenticator : IAuthenticator
    {
        private TaskCompletionSource<string> _code = NewSource();

        public string? CodeKind { get; private set; }

        public string? EmailDomain { get; private set; }

        public bool NeedsCode => CodeKind is not null && !_code.Task.IsCompleted;

        public Task<string> GetDeviceCodeAsync(bool previousCodeWasIncorrect) =>
            Request("device", null);

        public Task<string> GetEmailCodeAsync(string email, bool previousCodeWasIncorrect) =>
            Request("email", email);

        public Task<bool> AcceptDeviceConfirmationAsync() => Task.FromResult(false);

        public void Submit(string code)
        {
            if (!_code.Task.IsCompleted)
            {
                _code.TrySetResult(code);
            }
        }

        private Task<string> Request(string kind, string? email)
        {
            // Повторный запрос после неверного кода — новый источник ожидания.
            if (_code.Task.IsCompleted)
            {
                _code = NewSource();
            }

            CodeKind = kind;
            EmailDomain = email;

            return _code.Task;
        }

        private static TaskCompletionSource<string> NewSource() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
