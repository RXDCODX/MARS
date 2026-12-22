using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.Management;
using Microsoft.AspNetCore.Mvc;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TwitchAuthController(
    TokenService tokenService,
    ITwitchAPI api,
    TwitchAuthRedirectUriProvider redirectUri,
    ITwitchConnectionState? twitchConnectionState = null,
    EventSubService? eventSubService = null,
    IBusinessActivityLogger? businessActivity = null,
    ILogger<TwitchAuthController>? logger = null
) : ControllerBase
{
    /// <summary>
    /// Обмен кода на токен.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>redirect_uri</c> обязан совпадать с тем, что был в ссылке авторизации, —
    /// иначе Twitch отвергнет обмен. Раньше здесь передавался относительный путь,
    /// не совпадавший со ссылкой из уведомления, и первый токен было негде получить.
    /// </para>
    /// <para>
    /// Параметры объявлены через <c>string?</c> намеренно: с непустым
    /// <c>string</c> атрибут <c>[ApiController]</c> отвечает 400
    /// <c>ValidationProblemDetails</c> («The code field is required.») <em>до</em>
    /// тела метода, и проверки внутри недостижимы — бизнес-ошибка уходит наружу
    /// чужой и невнятной.
    /// </para>
    /// </remarks>
    [HttpGet("user-auth")]
    public async Task<ActionResult<OperationResult<object?>>> TwitchUserAuth(
        [FromQuery] string? code,
        [FromQuery] string? error = null,
        [FromQuery] string? state = null
    )
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(code) && redirectUri.Value is not null)
            {
                if (
                    !TwitchOAuthState.TryValidate(
                        state,
                        api.Settings.Secret ?? string.Empty,
                        out var role
                    )
                )
                {
                    businessActivity?.Log(
                        new BusinessActivity
                        {
                            Category = "twitch-auth",
                            Action = "oauth-failed",
                            Outcome = BusinessActivityOutcome.Rejected,
                            ActorType = "system",
                            ActorDisplayName = "MARS.Twitch",
                            Platform = "Twitch",
                            SubjectType = "twitch-auth",
                            Summary = "невалидный state OAuth Twitch",
                        }
                    );
                    return Redirect(
                        "/twitch-auth/callback?status=error&message="
                            + Uri.EscapeDataString("Невалидный или устаревший state авторизации")
                    );
                }

                var authToken = await ExchangeCodeAsync(code, redirectUri.Value!);

                // Resolve user identity with explicit access token; do not leave global api token changed.
                var (userId, login, displayName) = await ResolveUserAsync(authToken.AccessToken);

                var expectedId =
                    role == TwitchAccountKind.Owner
                        ? TwitchConstants.ChannelId
                        : TwitchConstants.BotId;
                if (string.IsNullOrWhiteSpace(userId) || userId != expectedId)
                {
                    businessActivity?.Log(
                        new BusinessActivity
                        {
                            Category = "twitch-auth",
                            Action = "oauth-failed",
                            Outcome = BusinessActivityOutcome.Rejected,
                            ActorType = "system",
                            ActorDisplayName = "MARS.Twitch",
                            Platform = "Twitch",
                            SubjectType = "twitch-auth",
                            Summary = "OAuth Twitch: несовпадение идентичности",
                        }
                    );
                    return Redirect(
                        "/twitch-auth/callback?status=error&message="
                            + Uri.EscapeDataString("Токен принадлежит другому аккаунту Twitch")
                            + "&account="
                            + (role == TwitchAccountKind.Owner ? "owner" : "bot")
                    );
                }

                await tokenService.ApplyNewTokenAsync(
                    role,
                    authToken.AccessToken,
                    authToken.RefreshToken,
                    authToken.ExpiresIn,
                    userId,
                    login,
                    displayName,
                    CancellationToken.None
                );

                businessActivity?.Log(
                    new BusinessActivity
                    {
                        Category = "twitch-auth",
                        Action = "oauth-completed",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        ActorDisplayName = "MARS.Twitch",
                        Platform = "Twitch",
                        SubjectType = "twitch-auth",
                        Summary = "получил OAuth-токен Twitch",
                    }
                );

                return Redirect(
                    "/twitch-auth/callback?status=success&account="
                        + (role == TwitchAccountKind.Owner ? "owner" : "bot")
                );
            }

            if (!string.IsNullOrWhiteSpace(error))
            {
                // Twitch при отказе пользователя возвращает error=, а не код:
                // называть это «код не предоставлен» значит отправить искать
                // причину не туда.
                businessActivity?.Log(
                    new BusinessActivity
                    {
                        Category = "twitch-auth",
                        Action = "oauth-failed",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "system",
                        ActorDisplayName = "MARS.Twitch",
                        Platform = "Twitch",
                        SubjectType = "twitch-auth",
                        Summary = "Twitch отклонил авторизацию",
                    }
                );
                return Redirect(
                    "/twitch-auth/callback?status=error&message="
                        + Uri.EscapeDataString(
                            $"Twitch отклонил авторизацию: {error}. Повторите вход по ссылке из уведомления."
                        )
                );
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                businessActivity?.Log(
                    new BusinessActivity
                    {
                        Category = "twitch-auth",
                        Action = "oauth-failed",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "system",
                        ActorDisplayName = "MARS.Twitch",
                        Platform = "Twitch",
                        SubjectType = "twitch-auth",
                        Summary = "не предоставлен код авторизации Twitch",
                    }
                );
                return Redirect(
                    "/twitch-auth/callback?status=error&message="
                        + Uri.EscapeDataString("Код авторизации не предоставлен")
                );
            }

            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-auth",
                    Action = "oauth-failed",
                    Outcome = BusinessActivityOutcome.Rejected,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "twitch-auth",
                    Summary = "не задан адрес обработчика авторизации Twitch",
                }
            );
            return Redirect(
                "/twitch-auth/callback?status=error&message="
                    + Uri.EscapeDataString(
                        "Не удалось определить адрес обработчика: задайте Twitch__AuthRedirectUri"
                    )
            );
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при авторизации Twitch пользователя");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-auth",
                    Action = "oauth-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "twitch-auth",
                    Summary = "ошибка авторизации Twitch",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
            return Redirect(
                "/twitch-auth/callback?status=error&message="
                    + Uri.EscapeDataString("Ошибка при авторизации")
            );
        }
    }

    protected virtual async Task<(
        string? UserId,
        string? Login,
        string? DisplayName
    )> ResolveUserAsync(string accessToken)
    {
        var previousToken = api.Settings.AccessToken;
        try
        {
            api.Settings.AccessToken = accessToken;
            var users = await api.Helix.Users.GetUsersAsync();
            var user = users.Users.FirstOrDefault();
            return (user?.Id, user?.Login, user?.DisplayName);
        }
        finally
        {
            api.Settings.AccessToken = previousToken;
        }
    }

    /// <summary>
    /// Обмен кода на токен. Вынесен в отдельный метод: метод TwitchLib не
    /// виртуальный, и Moq не может его перехватить — через этот шов тесты
    /// подставляют ответ без реального обращения к Twitch.
    /// </summary>
    protected virtual async Task<(
        string AccessToken,
        string RefreshToken,
        int ExpiresIn
    )> ExchangeCodeAsync(string code, string redirectUriValue)
    {
        var authToken = await api.Auth.GetAccessTokenFromCodeAsync(
            code,
            api.Settings.Secret,
            redirectUriValue,
            api.Settings.ClientId
        );
        return (authToken.AccessToken, authToken.RefreshToken, authToken.ExpiresIn);
    }

    /// <summary>
    /// Статус авторизации и подключения Twitch: состояние чата, EventSub и токена.
    /// </summary>
    [HttpGet("status")]
    public async Task<ActionResult<OperationResult<TwitchAuthStatusResponse>>> GetStatus()
    {
        try
        {
            var ownerToken = await tokenService.GetTokenAsync(
                TwitchAccountKind.Owner,
                CancellationToken.None
            );
            var botToken = await tokenService.GetTokenAsync(
                TwitchAccountKind.Bot,
                CancellationToken.None
            );

            var status = new TwitchAuthStatusResponse
            {
                IsChatConnected = twitchConnectionState?.IsConnected ?? false,
                IsEventSubConnected = eventSubService?.IsWebSocketConnected ?? false,
                JoinedChannels = twitchConnectionState?.JoinedChannels ?? string.Empty,
                LastConnectedAt = twitchConnectionState?.LastConnectedAt,
                LastDisconnectedAt = twitchConnectionState?.LastDisconnectedAt,
                LastDisconnectReason = twitchConnectionState?.LastDisconnectReason,
                ReconnectAttempts = twitchConnectionState?.ReconnectAttempts ?? 0,
                IsReconnecting = twitchConnectionState?.IsReconnecting ?? false,
                HasToken = ownerToken is not null,
                TokenWhenCreated = ownerToken?.WhenCreated,
                TokenExpiresIn = ownerToken?.ExpiresIn,
                IsTokenExpired = ownerToken is null || !TokenService.IsTokenFresh(ownerToken),
                Owner = new TwitchAccountStatus
                {
                    AccountKind = TwitchAccountKind.Owner,
                    AccountId = ownerToken?.AccountId,
                    Login = ownerToken?.AccountLogin,
                    DisplayName = ownerToken?.AccountDisplayName,
                    HasToken = ownerToken is not null,
                    IsTokenValid =
                        ownerToken is not null
                        && ownerToken.NeedsReauthAt is null
                        && TokenService.IsTokenFresh(ownerToken),
                    NeedsReauth = ownerToken?.NeedsReauthAt is not null,
                    CreatedAt = ownerToken?.WhenCreated,
                    ExpiresAt = ownerToken?.WhenExpires,
                },
                Bot = new TwitchAccountStatus
                {
                    AccountKind = TwitchAccountKind.Bot,
                    AccountId = botToken?.AccountId,
                    Login = botToken?.AccountLogin,
                    DisplayName = botToken?.AccountDisplayName,
                    HasToken = botToken is not null,
                    IsTokenValid =
                        botToken is not null
                        && botToken.NeedsReauthAt is null
                        && TokenService.IsTokenFresh(botToken),
                    NeedsReauth = botToken?.NeedsReauthAt is not null,
                    CreatedAt = botToken?.WhenCreated,
                    ExpiresAt = botToken?.WhenExpires,
                },
                ActiveChatAccount = (
                    twitchConnectionState as TwitchConnectionManager
                )?.ActiveChatAccount,
                IsChatFallback =
                    (twitchConnectionState as ITwitchConnectionState)?.IsChatFallback ?? false,
            };

            return Ok(OperationResult<TwitchAuthStatusResponse>.Ok(status));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при получении статуса Twitch");
            return Ok(
                OperationResult<TwitchAuthStatusResponse>.Fail("Ошибка при получении статуса")
            );
        }
    }

    /// <summary>
    /// Принудительное переподключение к чату Twitch.
    /// </summary>
    [HttpGet("authorize-url")]
    public ActionResult<OperationResult<string>> GetAuthorizeUrl(
        [FromQuery] string? account = null
    ) => GetAuthorizeUrlCore(account);

    public ActionResult<OperationResult<string>> GetAuthorizeUrl(TwitchAccountKind account) =>
        GetAuthorizeUrlCore(account.ToString());

    private ActionResult<OperationResult<string>> GetAuthorizeUrlCore(string? account)
    {
        try
        {
            var clientId = api.Settings.ClientId;
            var redirectUriValue = redirectUri.Value;

            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(redirectUriValue))
            {
                return Ok(OperationResult<string>.Fail("Не настроен ClientId или redirect_uri"));
            }

            var kind = string.Equals(account, "bot", StringComparison.OrdinalIgnoreCase)
                ? TwitchAccountKind.Bot
                : TwitchAccountKind.Owner;

            var state = TwitchOAuthState.Create(kind, api.Settings.Secret ?? string.Empty);
            var url = TwitchAuthorizationLink.Build(clientId, redirectUriValue!, kind, state);

            return Ok(OperationResult<string>.Ok(url));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при формировании URL авторизации");
            return Ok(OperationResult<string>.Fail("Ошибка при формировании URL авторизации"));
        }
    }

    [HttpPost("reconnect")]
    public async Task<ActionResult<OperationResult<string>>> Reconnect()
    {
        try
        {
            if (twitchConnectionState is TwitchConnectionManager manager)
            {
                await manager.ReconnectAsync();
            }
            else
            {
                return Ok(OperationResult<string>.Fail("Менеджер подключения недоступен"));
            }

            return Ok(OperationResult<string>.Ok("Переподключение запущено"));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при переподключении к Twitch");
            return Ok(OperationResult<string>.Fail("Ошибка при переподключении"));
        }
    }
}
