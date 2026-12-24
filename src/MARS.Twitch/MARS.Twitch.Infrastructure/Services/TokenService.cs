using System;
using System.Net;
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
    public event Action? BotTokenAvailable;
    public event Action<TwitchAccountKind>? TokenAvailableFor;

    private readonly SemaphoreSlim _refreshLockOwner = new(1, 1);
    private readonly SemaphoreSlim _refreshLockBot = new(1, 1);

    private static readonly TimeSpan TokenValidityWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BackgroundRefreshWindow = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan BackgroundRefreshInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan DefaultAuthRequestInterval = TimeSpan.FromDays(1);
    private static readonly TimeSpan FailedAuthRequestRetryInterval = TimeSpan.FromMinutes(1);

    private sealed class Slot
    {
        public TokenInfo? Token;
        public DateTimeOffset? AuthorizationRequestedAt;
        public DateTimeOffset? AuthorizationRetryAt;
    }

    private readonly Slot _ownerSlot = new();
    private readonly Slot _botSlot = new();

    private readonly TimeProvider _timeProvider = timeProvider;

    private readonly IConfiguration _configuration = configuration;

    /// <summary>
    /// Интервал читается при каждой проверке: изменённое переопределение
    /// действует без перезапуска сервиса.
    /// </summary>
    private TimeSpan AuthRequestInterval
    {
        get
        {
            var configured = new TwitchConfiguration();
            _configuration.GetSection(TwitchConfigurationConstants.SectionName).Bind(configured);

            return configured.AuthRequestInterval is { } interval && interval > TimeSpan.Zero
                ? interval
                : DefaultAuthRequestInterval;
        }
    }

    private Slot GetSlot(TwitchAccountKind kind) =>
        kind == TwitchAccountKind.Owner ? _ownerSlot : _botSlot;

    private SemaphoreSlim GetLock(TwitchAccountKind kind) =>
        kind == TwitchAccountKind.Owner ? _refreshLockOwner : _refreshLockBot;

    // Legacy synchronous Token property (Owner).
    public TokenInfo? Token
    {
        get
        {
            var cached = _ownerSlot.Token;
            if (cached != null && cached.NeedsReauthAt == null && IsTokenFresh(cached))
            {
                return cached;
            }
            return GetValidTokenAsync(TwitchAccountKind.Owner, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }
        internal set
        {
            if (value != null)
            {
                if (_ownerSlot.Token?.Id != null)
                {
                    value.Id = _ownerSlot.Token.Id;
                }
                _ownerSlot.Token = value;
            }
        }
    }

    public async Task<TokenInfo?> GetTokenAsync(CancellationToken cancellationToken) =>
        await GetTokenAsync(TwitchAccountKind.Owner, cancellationToken);

    public async Task<TokenInfo?> GetTokenAsync(
        TwitchAccountKind kind,
        CancellationToken cancellationToken
    )
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context
            .TwitchToken.AsNoTracking()
            .SingleOrDefaultAsync(t => t.AccountKind == kind, cancellationToken);
    }

    public async Task<bool> RefreshTokenAsync(TokenInfo refreshToken) =>
        await RefreshTokenAsync(TwitchAccountKind.Owner, refreshToken, CancellationToken.None);

    public async Task<bool> RefreshTokenAsync(
        TwitchAccountKind kind,
        TokenInfo refreshToken,
        CancellationToken ct
    )
    {
        var lockObj = GetLock(kind);
        await lockObj.WaitAsync(ct);
        try
        {
            var current = GetSlot(kind).Token;
            if (current is not null && !ReferenceEquals(current, refreshToken))
            {
                refreshToken = current;
            }

            return await RefreshTokenCoreAsync(kind, refreshToken, ct);
        }
        finally
        {
            lockObj.Release();
        }
    }

    private async Task<bool> RefreshTokenCoreAsync(
        TwitchAccountKind kind,
        TokenInfo refreshToken,
        CancellationToken ct
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(ct);

            var fakeTwitchApi = new TwitchAPI();
            var result = await fakeTwitchApi.Auth.RefreshAuthTokenAsync(
                refreshToken.RefreshToken,
                api.Settings.Secret,
                api.Settings.ClientId
            );

            var entity = await dbContext.TwitchToken.SingleAsync(t => t.AccountKind == kind, ct);

            entity.AccessToken = result.AccessToken;
            entity.ExpiresIn = TimeSpan.FromSeconds(result.ExpiresIn);
            entity.RefreshToken = result.RefreshToken;
            entity.WhenCreated = DateTime.UtcNow.AddSeconds(-30);
            entity.NeedsReauthAt = null;

            refreshToken.AccessToken = result.AccessToken;
            refreshToken.ExpiresIn = TimeSpan.FromSeconds(result.ExpiresIn);
            refreshToken.RefreshToken = result.RefreshToken;
            refreshToken.WhenCreated = DateTime.UtcNow.AddSeconds(-30);
            refreshToken.NeedsReauthAt = null;

            var slot = GetSlot(kind);
            slot.Token = refreshToken;
            slot.AuthorizationRequestedAt = null;
            slot.AuthorizationRetryAt = null;

            dbContext.TwitchToken.Update(entity);
            await dbContext.SaveChangesAsync(ct);

            if (kind == TwitchAccountKind.Owner)
            {
                api.Settings.AccessToken = result.AccessToken;
            }

            NotifyTokenAvailable(kind);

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
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogException(e);

            if (IsExplicitTokenRejection(e))
            {
                await MarkNeedsReauthCoreAsync(kind, "refresh rejected: " + e.Message, ct);
            }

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

    private static bool IsExplicitTokenRejection(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (
                current is HttpRequestException
                {
                    StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest
                }
            )
            {
                return true;
            }

            var message = current.Message ?? string.Empty;
            if (
                message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase)
                || message.Contains("invalid refresh token", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    public async Task ApplyNewTokenAsync(string accessToken, string refreshToken, int expiresIn) =>
        await ApplyNewTokenAsync(
            TwitchAccountKind.Owner,
            accessToken,
            refreshToken,
            expiresIn,
            null,
            null,
            null,
            CancellationToken.None
        );

    public async Task ApplyNewTokenAsync(
        TwitchAccountKind kind,
        string accessToken,
        string refreshToken,
        int expiresIn,
        string? accountId,
        string? login,
        string? displayName,
        CancellationToken cancellationToken
    )
    {
        var lockObj = GetLock(kind);
        await lockObj.WaitAsync(cancellationToken);
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);

            var existing = await dbContext
                .TwitchToken.AsNoTracking()
                .SingleOrDefaultAsync(t => t.AccountKind == kind, cancellationToken);

            TokenInfo token;
            if (existing is not null)
            {
                var entity = await dbContext.TwitchToken.SingleAsync(
                    t => t.AccountKind == kind,
                    cancellationToken
                );
                entity.AccessToken = accessToken;
                entity.RefreshToken = refreshToken;
                entity.ExpiresIn = TimeSpan.FromSeconds(expiresIn);
                entity.WhenCreated = DateTime.UtcNow.AddSeconds(-30);
                entity.NeedsReauthAt = null;
                entity.AccountId = accountId ?? entity.AccountId;
                entity.AccountLogin = login ?? entity.AccountLogin;
                entity.AccountDisplayName = displayName ?? entity.AccountDisplayName;
                token = entity;
                dbContext.TwitchToken.Update(entity);
            }
            else
            {
                token = new TokenInfo
                {
                    AccountKind = kind,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    ExpiresIn = TimeSpan.FromSeconds(expiresIn),
                    WhenCreated = DateTime.UtcNow.AddSeconds(-30),
                    NeedsReauthAt = null,
                    AccountId = accountId,
                    AccountLogin = login,
                    AccountDisplayName = displayName,
                };
                await dbContext.AddAsync(token, cancellationToken);
            }

            var slot = GetSlot(kind);
            slot.Token = token;
            slot.AuthorizationRequestedAt = null;
            slot.AuthorizationRetryAt = null;

            await dbContext.SaveChangesAsync(cancellationToken);

            if (kind == TwitchAccountKind.Owner)
            {
                api.Settings.AccessToken = accessToken;
            }

            NotifyTokenAvailable(kind);
        }
        finally
        {
            lockObj.Release();
        }
    }

    private void NotifyTokenAvailable(TwitchAccountKind kind)
    {
        try
        {
            if (kind == TwitchAccountKind.Owner)
            {
                TokenAvailable?.Invoke();
            }
            else
            {
                BotTokenAvailable?.Invoke();
            }
            TokenAvailableFor?.Invoke(kind);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "TokenAvailable subscriber failed");
        }
    }

    public async Task<TokenInfo?> GetValidTokenAsync(CancellationToken cancellationToken) =>
        await GetValidTokenAsync(TwitchAccountKind.Owner, cancellationToken);

    public async Task<TokenInfo?> GetValidTokenAsync(
        TwitchAccountKind kind,
        CancellationToken cancellationToken
    )
    {
        var slot = GetSlot(kind);
        var lockObj = GetLock(kind);
        await lockObj.WaitAsync(cancellationToken);

        try
        {
            var token = slot.Token ??= await GetTokenAsync(kind, cancellationToken);

            if (token == null)
            {
                logger.LogWarning(
                    "Токен Twitch ({Kind}) отсутствует или требует повторной авторизации (/twitch-auth).",
                    kind
                );
                await RequestAuthorizationAsync(kind, cancellationToken);
                return null;
            }

            if (token.NeedsReauthAt != null)
            {
                await RequestAuthorizationAsync(kind, cancellationToken);
                return null;
            }

            var timeUntilExpiry = token.WhenExpires - DateTime.UtcNow;

            if (timeUntilExpiry > TokenValidityWindow)
            {
                logger.LogInformation(
                    "Токен актуален, истекает через {TimeUntilExpiry}",
                    timeUntilExpiry
                );
                if (kind == TwitchAccountKind.Owner)
                {
                    api.Settings.AccessToken = token.AccessToken;
                }
                return token;
            }

            logger.LogInformation(
                "Токен истекает через {TimeUntilExpiry}, обновляем...",
                timeUntilExpiry
            );

            var refreshed = await RefreshTokenCoreAsync(kind, token, cancellationToken);

            if (refreshed)
            {
                logger.LogInformation("Токен успешно обновлен");
                return token;
            }

            var slotNow = GetSlot(kind);
            if (
                slotNow.Token != null
                && slotNow.Token.NeedsReauthAt == null
                && token.WhenExpires > DateTime.UtcNow
            )
            {
                return token;
            }

            return null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogException(e);
            return null;
        }
        finally
        {
            lockObj.Release();
        }
    }

    public static bool IsTokenFresh(TokenInfo token)
    {
        return token.WhenExpires - DateTime.UtcNow > TokenValidityWindow;
    }

    public async Task MarkNeedsReauthAsync(TwitchAccountKind kind, string reason)
    {
        var lockObj = GetLock(kind);
        await lockObj.WaitAsync();
        try
        {
            await MarkNeedsReauthCoreAsync(kind, reason, CancellationToken.None);
        }
        finally
        {
            lockObj.Release();
        }
    }

    private async Task MarkNeedsReauthCoreAsync(
        TwitchAccountKind kind,
        string reason,
        CancellationToken cancellationToken
    )
    {
        var slot = GetSlot(kind);
        slot.Token = null;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await db.TwitchToken.SingleOrDefaultAsync(
            t => t.AccountKind == kind,
            cancellationToken
        );
        if (entity != null)
        {
            entity.NeedsReauthAt = DateTime.UtcNow;
            db.TwitchToken.Update(entity);
            await db.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation(
            "Токен Twitch ({Kind}) требует повторной авторизации: {Reason}",
            kind,
            reason
        );

        await RequestAuthorizationAsync(kind, cancellationToken);
    }

    private async Task RequestAuthorizationAsync(
        TwitchAccountKind kind,
        CancellationToken cancellationToken
    )
    {
        var slot = GetSlot(kind);

        if (!ShouldRequestAuthorization(slot))
        {
            return;
        }

        logger.LogWarning(
            "Токен Twitch ({Kind}) отсутствует или требует повторной авторизации (/twitch-auth).",
            kind
        );

        bool delivered;
        try
        {
            delivered = await authNotifier.NotifyMissingTokenAsync(kind);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось отправить уведомление о reauth");
            delivered = false;
        }

        var attemptedAt = _timeProvider.GetUtcNow();

        if (delivered)
        {
            slot.AuthorizationRequestedAt = attemptedAt;
            slot.AuthorizationRetryAt = null;
        }
        else
        {
            slot.AuthorizationRetryAt = attemptedAt;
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
            }
        );
    }

    private bool ShouldRequestAuthorization(Slot slot)
    {
        var now = _timeProvider.GetUtcNow();

        if (slot.AuthorizationRetryAt is { } retryAt)
        {
            return now - retryAt >= FailedAuthRequestRetryInterval;
        }

        return slot.AuthorizationRequestedAt is not { } requestedAt
            || now - requestedAt >= AuthRequestInterval;
    }

    internal async Task RefreshAllAccountsAsync(CancellationToken cancellationToken)
    {
        await RefreshAccountAsync(TwitchAccountKind.Owner, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        await RefreshAccountAsync(TwitchAccountKind.Bot, cancellationToken);
    }

    private async Task RefreshAccountAsync(
        TwitchAccountKind kind,
        CancellationToken cancellationToken
    )
    {
        var lockObj = GetLock(kind);
        await lockObj.WaitAsync(cancellationToken);
        try
        {
            var slot = GetSlot(kind);
            var token = slot.Token;

            if (token == null)
            {
                token = await GetTokenAsync(kind, cancellationToken);
                if (token != null)
                {
                    slot.Token = token;
                }
            }

            if (token == null)
            {
                await RequestAuthorizationAsync(kind, cancellationToken);
                return;
            }

            if (token.NeedsReauthAt != null)
            {
                await RequestAuthorizationAsync(kind, cancellationToken);
                return;
            }

            if (kind == TwitchAccountKind.Owner)
            {
                api.Settings.AccessToken = token.AccessToken;
            }

            var timeUntilExpiry = token.WhenExpires - DateTime.UtcNow;
            if (timeUntilExpiry < BackgroundRefreshWindow)
            {
                logger.LogInformation(
                    "Токен Twitch ({Kind}) истекает через {TimeUntilExpiry}, обновляем...",
                    kind,
                    timeUntilExpiry
                );
                await RefreshTokenCoreAsync(kind, token, cancellationToken);
            }
        }
        finally
        {
            lockObj.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RefreshAllAccountsAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    logger.LogException(e);
                }

                await Task.Delay(BackgroundRefreshInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }
}
