using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Exceptions;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WTelegram;

namespace MARS.Telegram.Infrastructure.MTProto.Services;

/// <summary>
/// Клиент WTelegram пользовательского аккаунта и владелец его подключения.
/// </summary>
/// <remarks>
/// Служба держит подключение через <see cref="TelegramConnectionOwner{TClient}"/>:
/// входит с повторами, проверяет живость и раздаёт один экземпляр всем
/// потребителям. Пока Telegram недоступен, <see cref="GetClientAsync"/> ждёт, а
/// потребители простаивают.
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class WTelegramClientService
    : IWTelegramClientService,
        IWTelegramChannelClientProvider,
        IHostedService
{
    /// <summary>
    /// Признаки того, что повтор входа бессмысленен до действия человека: нужен
    /// код, пароль или новая сессия. Совпадают с маркерами фабрики — она ставит
    /// их по тем же ошибкам, что показывает страница статуса.
    /// </summary>
    private static readonly string[] AuthorizationMarkers =
    [
        "verification_code",
        "PHONE_CODE_",
        "PHONE_NUMBER_",
        "PASSWORD_HASH_INVALID",
        "PASSWORD_RECOVERY_",
        "SESSION_REVOKED",
        "SESSION_EXPIRED",
        "AUTH_KEY_UNREGISTERED",
        "AUTH_KEY_INVALID",
        "USER_DEACTIVATED",
        "TWO_STEP",
    ];

    private readonly IWTelegramClientFactory factory;
    private readonly ILogger<WTelegramClientService> logger;
    private readonly TelegramConnectionOwner<IWTelegramChannelClient> connection;

    private volatile WTelegramClient? _client;

    public WTelegramClientService(
        IWTelegramClientFactory factory,
        ILoggerFactory loggerFactory,
        ILogger<WTelegramClientService> logger,
        IOptions<TelegramConnectionOptions> options,
        TimeProvider timeProvider
    )
    {
        this.factory = factory;
        this.logger = logger;
        connection = new TelegramConnectionOwner<IWTelegramChannelClient>(
            loggerFactory.CreateLogger<TelegramConnectionOwner<IWTelegramChannelClient>>(),
            options,
            timeProvider,
            LoginAsync,
            IsAuthorizationError,
            (client, _) => client.Updates_GetState()
        );
        connection.StateChanged += OnConnectionStateChanged;
    }

    /// <inheritdoc />
    public event Action<TelegramConnectionState, IWTelegramChannelClient?>? StateChanged
    {
        add => connection.StateChanged += value;
        remove => connection.StateChanged -= value;
    }

    /// <inheritdoc />
    public TelegramConnectionState State => connection.State;

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        connection.Start();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => connection.StopAsync();

    /// <inheritdoc />
    public Task<WTelegramClientStatus> GetClientStatusAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = new WTelegramClientStatus
        {
            IsAwaitingCode = factory.AwaitingCode,
            ErrorMessage = factory.LastLoginError,
        };
        var user = _client?.User;

        if (user is not null)
        {
            result.IsAuthenticated = true;
            result.UserId = user.ID;
            result.Username = Username(user);
            result.Phone = string.IsNullOrWhiteSpace(user.phone) ? null : user.phone;
        }

        return Task.FromResult(result);
    }

    /// <summary>
    /// Переподключение после потери сессии: сбрасывает клиента, паузу и ожидание
    /// кода и входит заново. Ошибка попытки уходит вызывающему.
    /// </summary>
    public async Task ReLoginAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await connection.ReconnectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is WTException or TL.RpcException)
        {
            throw new TelegramVerificationCodeRejectedException(ex.Message, ex);
        }
    }

    /// <summary>
    /// Принимает код подтверждения, присланный с веб-страницы.
    /// </summary>
    public bool SubmitVerificationCode(string code)
    {
        var result = false;

        if (!string.IsNullOrWhiteSpace(code))
        {
            factory.SubmitLoginCode(code.Trim());
            logger.LogInformation("Код подтверждения входа принят, ждёт новой попытки входа");
            result = true;
        }
        else
        {
            logger.LogWarning("Код подтверждения входа пуст, принят не будет");
        }

        return result;
    }

    /// <inheritdoc />
    public Task<IWTelegramChannelClient> GetClientAsync(
        CancellationToken cancellationToken = default
    ) => connection.WaitForClientAsync(cancellationToken);

    /// <summary>Имя аккаунта для журнала и страницы статуса.</summary>
    private static string? Username(TL.User? user)
    {
        var names = user?.ActiveUsernames;

        return names is null ? null : string.Join(", ", names);
    }

    private async Task<IWTelegramChannelClient> LoginAsync(CancellationToken cancellationToken)
    {
        var client = await factory.LoginAsUserAsync(cancellationToken);
        _client = client;

        return new WTelegramChannelClient(client, connection.NotifyOperationFailed);
    }

    private void OnConnectionStateChanged(
        TelegramConnectionState state,
        IWTelegramChannelClient? client
    )
    {
        if (state != TelegramConnectionState.Connected)
        {
            _client = null;
        }
    }

    /// <summary>
    /// Нужен ли человек, чтобы продолжить вход. Одного типа исключения мало:
    /// клиент сообщает о коде текстом, а сетевые ошибки приходят теми же типами,
    /// что и отказы Telegram.
    /// </summary>
    private bool IsAuthorizationError(Exception exception)
    {
        if (exception is TelegramVerificationCodeRejectedException)
        {
            return true;
        }

        var message = exception.Message;
        if (
            factory.AwaitingCode
            && string.Equals(factory.LastLoginError, message, StringComparison.Ordinal)
        )
        {
            return true;
        }

        return AuthorizationMarkers.Any(marker =>
            message.Contains(marker, StringComparison.Ordinal)
        );
    }
}
