using System;
using System.Threading;
using System.Threading.Tasks;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Configuration;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Api;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TokenService(
    ITwitchAPI api,
    ILogger<TokenService> logger,
    IDbContextFactory<TwitchDbContext> factory,
    IConfiguration configuration,
    ITwitchAuthNotifier authNotifier,
    IBusinessActivityLogger businessActivity,
    TimeProvider timeProvider
) : BackgroundService, ITokenAvailabilityNotifier
{
    public event Action? TokenAvailable;

    /// <summary>
    /// Аудит №20: семафор был <c>static</c>, поэтому все экземпляры TokenService
    /// (в т.ч. в тест-хосте) делили один лок. Теперь лок принадлежит экземпляру.
    /// </summary>
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    /// <summary>
    /// Срок токена из конфигурации, когда он не задан: десять лет вместо нуля.
    /// </summary>
    /// <remarks>
    /// Ноль читался бы как «только что истёк» и заставил бы обновлять токен при
    /// каждой проверке, а обновлять нечем — refresh-токена может не быть. Дата
    /// в будущем нужна только чтобы <see cref="IsTokenFresh"/> не отвергла токен.
    /// </remarks>
    private static readonly TimeSpan TokenWithoutExpiry = TimeSpan.FromDays(3650);

    /// <summary>
    /// Как часто повторяется просьба после успешной доставки, пока токена нет.
    /// </summary>
    /// <remarks>
    /// Сутки — компромисс: сообщение в чате заметно, но не превращается в поток.
    /// Если доставка не удалась (например, Telegram ещё запускается), применяется
    /// отдельный короткий интервал повтора.
    /// </remarks>
    private static readonly TimeSpan DefaultAuthRequestInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// Задержка повторной попытки, когда Telegram не подтвердил доставку.
    /// </summary>
    private static readonly TimeSpan FailedAuthRequestRetryInterval = TimeSpan.FromMinutes(1);

    private TokenInfo? _tokenInfo;

    /// <summary>
    /// Когда Telegram в последний раз подтвердил доставку просьбы администратору.
    /// </summary>
    /// <remarks>
    /// Суточный интервал применяется только после успешной доставки. Ошибка при
    /// старте MARS.Telegram (сервисы поднимаются независимо) не должна заставлять
    /// ждать сутки: для неё используется отдельная короткая задержка.
    /// </remarks>
    private DateTimeOffset? _authorizationRequestedAt;

    /// <summary>
    /// Когда последняя попытка уведомить администратора завершилась без доставки.
    /// </summary>
    private DateTimeOffset? _authorizationRetryAt;

    private readonly TimeProvider _timeProvider = timeProvider;

    private readonly TimeSpan _authRequestInterval = ReadInterval(configuration);

    private static TimeSpan ReadInterval(IConfiguration configuration)
    {
        var configured = new TwitchConfiguration();
        configuration.GetSection(TwitchConfigurationConstants.SectionName).Bind(configured);

        return configured.AuthRequestInterval is { } interval && interval > TimeSpan.Zero
            ? interval
            : DefaultAuthRequestInterval;
    }

    private readonly IConfiguration _configuration = configuration;

    /// <summary>
    /// Синхронный доступ оставлен только для совместимости с legacy-консьюмерами.
    /// Он не инициирует сетевой запрос, если кэш ещё актуален, а при необходимости
    /// обновления делегирует <see cref="GetValidTokenAsync"/>. Новый код обязан
    /// использовать асинхронный метод, чтобы не блокировать поток.
    /// </summary>
    public TokenInfo? Token
    {
        get
        {
            var cached = _tokenInfo;

            if (cached != null && IsTokenFresh(cached))
            {
                return cached;
            }

            return GetValidTokenAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        internal set
        {
            if (value != null)
            {
                if (_tokenInfo?.Id != null)
                {
                    value.Id = _tokenInfo.Id;
                }

                _tokenInfo = value;
            }
        }
    }

    public async Task<TokenInfo?> GetTokenAsync(CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.TwitchToken.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> RefreshTokenAsync(TokenInfo refreshToken)
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var fakeTwitchApi = new TwitchAPI();
            var result = await fakeTwitchApi.Auth.RefreshAuthTokenAsync(
                refreshToken.RefreshToken,
                api.Settings.Secret,
                api.Settings.ClientId
            );

            var token = await dbContext.TwitchToken.AsNoTracking().SingleAsync();

            token.AccessToken = result.AccessToken;
            token.ExpiresIn = TimeSpan.FromSeconds(result.ExpiresIn);
            token.RefreshToken = result.RefreshToken;
            token.WhenCreated = DateTime.UtcNow.AddSeconds(-30);
            dbContext.TwitchToken.Update(token);

            refreshToken.AccessToken = result.AccessToken;
            refreshToken.ExpiresIn = TimeSpan.FromSeconds(result.ExpiresIn);
            refreshToken.RefreshToken = result.RefreshToken;
            refreshToken.WhenCreated = DateTime.UtcNow.AddSeconds(-30);

            Token = refreshToken;
            api.Settings.AccessToken = result.AccessToken;

            await dbContext.SaveChangesAsync();
            NotifyTokenAvailable();

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "twitch-auth",
                    Action = "token-refreshed",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "twitch-token",
                    Summary = "обновил токен Twitch",
                }
            );

            return true;
        }
        catch (Exception e)
        {
            logger.LogException(e);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "twitch-auth",
                    Action = "token-refresh-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "twitch-token",
                    Summary = "не удалось обновить токен Twitch",
                    Level = BusinessActivityLevel.Error,
                },
                e
            );
            return false;
        }
    }

    public async Task ApplyNewTokenAsync(string accessToken, string refreshToken, int expiresIn)
    {
        await using var dbContext = await factory.CreateDbContextAsync();

        if (await dbContext.TwitchToken.AsNoTracking().AnyAsync())
        {
            var token = await dbContext.TwitchToken.AsNoTracking().SingleAsync();

            token.AccessToken = accessToken;
            token.RefreshToken = refreshToken;
            token.ExpiresIn = TimeSpan.FromSeconds(expiresIn);
            token.WhenCreated = DateTime.UtcNow.AddSeconds(-30);

            Token = token;

            dbContext.Update(Token);
        }
        else
        {
            var tokenInfo = new TokenInfo
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresIn = TimeSpan.FromSeconds(expiresIn),
                WhenCreated = DateTime.UtcNow.AddSeconds(-30),
            };

            await dbContext.AddAsync(tokenInfo);

            Token = tokenInfo;
        }

        await dbContext.SaveChangesAsync();

        // После OAuth callback токен уже восстановлен: следующая потеря авторизации
        // должна запрашивать новое уведомление без старого throttle.
        _authorizationRequestedAt = null;
        _authorizationRetryAt = null;

        // Настройки API обновляются и здесь: иначе токен, только что полученный
        // обменом кода, не пошёл бы в вызовы TwitchLib до следующего обновления.
        api.Settings.AccessToken = accessToken;
        NotifyTokenAvailable();
    }

    private void NotifyTokenAvailable()
    {
        try
        {
            TokenAvailable?.Invoke();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "TokenAvailable subscriber failed");
        }
    }

    /// <summary>
    /// Аудит №20: раньше при неудачном refresh возвращался закешированный (протухший)
    /// токен, и вызывающий код уходил в Twitch API с заведомо мёртвым токеном.
    /// Теперь при неудаче возвращается null, чтобы вызывающий увидел явную ошибку.
    /// </summary>
    public async Task<TokenInfo?> GetValidTokenAsync(CancellationToken cancellationToken)
    {
        TokenInfo? result = null;
        var lockTaken = false;

        try
        {
            // Single-flight: параллельные вызовы не должны одновременно слать
            // refresh-запросы к Twitch и получать разные access token.
            if (_tokenInfo == null || !IsTokenFresh(_tokenInfo))
            {
                await _refreshLock.WaitAsync(cancellationToken);
                lockTaken = true;
            }

            var token = _tokenInfo ??= await GetTokenAsync(cancellationToken);

            if (token == null)
            {
                logger.LogWarning("Токен не найден в базе данных");
            }
            else
            {
                var timeUntilExpiry = token.WhenExpires - DateTime.UtcNow;

                if (timeUntilExpiry > TimeSpan.FromMinutes(5))
                {
                    logger.LogInformation(
                        "Токен актуален, истекает через {TimeUntilExpiry}",
                        timeUntilExpiry
                    );
                    result = token;
                }
                else
                {
                    logger.LogInformation(
                        "Токен истекает через {TimeUntilExpiry}, обновляем...",
                        timeUntilExpiry.Negate()
                    );

                    var refreshed = await RefreshTokenAsync(token);

                    if (refreshed)
                    {
                        logger.LogInformation("Токен успешно обновлен");
                        result = token;
                    }
                    else
                    {
                        logger.LogError(
                            "Не удалось обновить токен, возвращается null вместо протухшего токена"
                        );
                        result = null;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogException(e);
            result = null;
        }
        finally
        {
            if (lockTaken)
            {
                _refreshLock.Release();
            }
        }

        return result;
    }

    public static bool IsTokenFresh(TokenInfo token)
    {
        return token.WhenExpires - DateTime.UtcNow > TimeSpan.FromMinutes(5);
    }

    /// <summary>
    /// Кладёт токен в кэш и в настройки <c>ITwitchAPI</c>.
    /// </summary>
    /// <remarks>
    /// <c>Settings.AccessToken</c> нужен вызовам TwitchLib, которым токен не
    /// передали явно: без него Helix отвечает «Client-ID and OAuth access token
    /// required» даже при живом токене в базе. Заполнялся он только после
    /// обновления, поэтому токен из базы и токен из конфигурации в вызовы не
    /// доходили.
    /// </remarks>
    private void Remember(TokenInfo token)
    {
        _tokenInfo = token;
        api.Settings.AccessToken = token.AccessToken;
    }

    private async Task<TokenInfo> GetFirstTokenAsync(CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        TokenInfo? result;

        try
        {
            result = _tokenInfo;

            if (result == null)
            {
                result = await GetTokenAsync(cancellationToken);

                if (result == null)
                {
                    await RequestAuthorizationAsync(cancellationToken);
                    throw new InvalidOperationException(
                        "Токен Twitch не найден в базе данных; запрошена авторизация"
                    );
                }

                if (!IsTokenFresh(result))
                {
                    await RefreshTokenAsync(result);
                }

                Remember(result);
            }
        }
        finally
        {
            _refreshLock.Release();
        }

        return result;
    }

    /// <summary>
    /// Запрос авторизации через наш сервис, когда токена в базе нет.
    /// </summary>
    /// <remarks>
    /// Токены больше не берутся из конфигурации: получить их можно только
    /// через OAuth-флоу самого сервиса (кнопка «Авторизовать» на /twitch-auth
    /// или ссылка из Telegram). Поэтому при пустой таблице мы только просим
    /// пройти авторизацию и ждём её результата.
    /// </remarks>
    private async Task RequestAuthorizationAsync(CancellationToken cancellationToken)
    {
        if (!ShouldRequestAuthorization())
        {
            return;
        }

        logger.LogWarning(
            "Токен Twitch не найден в базе. Пройдите авторизацию по ссылке, "
                + "которая приходит в Telegram, или на странице /twitch-auth. "
                + "Повтор просьбы — через {Interval}.",
            _authRequestInterval
        );

        // Суточный throttle начинается только после подтверждённой доставки.
        // Если Telegram пока недоступен (например, ещё запускается), пробуем
        // снова через короткий backoff вместо потери уведомления на сутки.
        var delivered = await authNotifier.NotifyMissingTokenAsync();
        var attemptedAt = _timeProvider.GetUtcNow();

        if (delivered)
        {
            _authorizationRequestedAt = attemptedAt;
            _authorizationRetryAt = null;
        }
        else
        {
            _authorizationRetryAt = attemptedAt;
            logger.LogWarning(
                "Не удалось доставить просьбу пройти авторизацию Twitch; повтор через {RetryInterval}",
                FailedAuthRequestRetryInterval
            );
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "twitch-auth",
                Action = "authorization-requested",
                Outcome = delivered
                    ? BusinessActivityOutcome.Succeeded
                    : BusinessActivityOutcome.Failed,
                ActorType = "system",
                ActorDisplayName = "MARS.Twitch",
                Platform = "Twitch",
                SubjectType = "twitch-auth",
                Summary = delivered
                    ? "запросил авторизацию Twitch в Telegram"
                    : "не удалось доставить запрос авторизации Twitch",
                Level = delivered ? BusinessActivityLevel.Information : BusinessActivityLevel.Error,
                Metadata = new Dictionary<string, string?> { ["delivered"] = delivered.ToString() },
            }
        );
    }

    /// <summary>
    /// Пора ли снова просить авторизацию: короткий интервал после неудачной
    /// доставки либо обычный интервал после успешного уведомления.
    /// </summary>
    private bool ShouldRequestAuthorization()
    {
        var now = _timeProvider.GetUtcNow();

        if (_authorizationRetryAt is { } retryAt)
        {
            return now - retryAt >= FailedAuthRequestRetryInterval;
        }

        return _authorizationRequestedAt is not { } requestedAt
            || now - requestedAt >= _authRequestInterval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Аудит №20: исключение из старта хоста убивало сервис. Теперь повторяем
        // попытки с задержкой и не блокируем запуск процесса.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _tokenInfo = await GetFirstTokenAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogException(e);
                logger.LogWarning(
                    "Не удалось загрузить токен Twitch, будет повтор через 30 секунд"
                );
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
