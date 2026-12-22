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
    public event Action? BotTokenAvailable;
    public event Action<TwitchAccountKind>? TokenAvailableFor;

    private readonly SemaphoreSlim _refreshLockOwner = new(1, 1);
    private readonly SemaphoreSlim _refreshLockBot = new(1, 1);

    private static readonly TimeSpan TokenWithoutExpiry = TimeSpan.FromDays(3650);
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

    private readonly TimeSpan _authRequestInterval = ReadInterval(configuration);

    private static TimeSpan ReadInterval(IConfiguration configuration)
    {
        var configured = new TwitchConfiguration();
        configuration.GetSection(TwitchConfigurationConstants.SectionName).Bind(configured);

        return configured.AuthRequestInterval is { } interval && interval > TimeSpan.Zero
            ? interval
            : DefaultAuthRequestInterval;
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
            if (cached != null && IsTokenFresh(cached))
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
        catch (Exception e)
        {
            logger.LogException(e);

            var message = e.Message ?? string.Empty;
            var isExplicit =
                message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase)
                || message.Contains("401", StringComparison.Ordinal)
                || message.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase);

            if (isExplicit)
            {
                await MarkNeedsReauthAsync(kind, "refresh rejected: " + message);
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
        TokenInfo? result = null;
        var lockTaken = false;

        try
        {
            if (slot.Token == null || !IsTokenFresh(slot.Token) || slot.Token.NeedsReauthAt != null)
            {
                await lockObj.WaitAsync(cancellationToken);
                lockTaken = true;
            }

            var token = slot.Token ??= await GetTokenAsync(kind, cancellationToken);

            if (token == null)
            {
                logger.LogWarning("Токен не найден в базе данных");
                await RequestAuthorizationAsync(kind, cancellationToken);
            }
            else if (token.NeedsReauthAt != null)
            {
                result = null;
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
                    if (kind == TwitchAccountKind.Owner)
                    {
                        api.Settings.AccessToken = token.AccessToken;
                    }
                }
                else
                {
                    logger.LogInformation(
                        "Токен истекает через {TimeUntilExpiry}, обновляем...",
                        timeUntilExpiry
                    );

                    var refreshed = await RefreshTokenAsync(kind, token, cancellationToken);

                    if (refreshed)
                    {
                        logger.LogInformation("Токен успешно обновлен");
                        result = token;
                    }
                    else
                    {
                        var slotNow = GetSlot(kind);
                        if (
                            slotNow.Token?.NeedsReauthAt == null
                            && token.WhenExpires > DateTime.UtcNow
                        )
                        {
                            result = token;
                        }
                        else
                        {
                            result = null;
                        }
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
                lockObj.Release();
            }
        }

        return result;
    }

    public static bool IsTokenFresh(TokenInfo token)
    {
        return token.WhenExpires - DateTime.UtcNow > TimeSpan.FromMinutes(5);
    }

    public async Task MarkNeedsReauthAsync(TwitchAccountKind kind, string reason)
    {
        var slot = GetSlot(kind);
        slot.Token = null;

        await using var db = await factory.CreateDbContextAsync();
        var entity = await db.TwitchToken.SingleOrDefaultAsync(t => t.AccountKind == kind);
        if (entity != null)
        {
            entity.NeedsReauthAt = DateTime.UtcNow;
            db.TwitchToken.Update(entity);
            await db.SaveChangesAsync();
        }

        slot.AuthorizationRequestedAt = null;
        slot.AuthorizationRetryAt = null;

        try
        {
            await authNotifier.NotifyMissingTokenAsync(kind);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось отправить уведомление о reauth");
        }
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

        logger.LogWarning("Токен Twitch ({Kind}) не найден в базе. Пройдите авторизацию.", kind);

        var delivered = await authNotifier.NotifyMissingTokenAsync(kind);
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
            || now - requestedAt >= _authRequestInterval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Load both slots periodically; do not exit after first token.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _ownerSlot.Token = await GetTokenAsync(TwitchAccountKind.Owner, stoppingToken);
                _botSlot.Token = await GetTokenAsync(TwitchAccountKind.Bot, stoppingToken);

                if (
                    _ownerSlot.Token != null
                    && IsTokenFresh(_ownerSlot.Token)
                    && _ownerSlot.Token.NeedsReauthAt == null
                )
                {
                    api.Settings.AccessToken = _ownerSlot.Token.AccessToken;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogException(e);
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
