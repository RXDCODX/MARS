using System.Text.Json;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Infrastructure.GooglePhotos.Auth;

public class GooglePhotosAuthService(
    IDbContextFactory<ChatDbContext> dbContextFactory,
    IOptions<GooglePhotosConfiguration> googlePhotosOptions,
    IHttpClientFactory httpClientFactory,
    ILogger<GooglePhotosAuthService> logger
) : IGooglePhotosAuthService
{
    private const int SingletonId = 1;
    private const string GoogleOAuthTokenUrl = "https://oauth2.googleapis.com/token";
    private const string GooglePhotosScope =
        "https://www.googleapis.com/auth/photoslibrary.appendonly";

    private readonly GooglePhotosConfiguration _config = googlePhotosOptions.Value;

    public async Task<string> GetAuthorizationUrlAsync(CancellationToken ct)
    {
        var state = Guid.NewGuid().ToString();
        await SaveStateAsync(authState => authState.OAuthState = state, ct);

        var authUrl = "https://accounts.google.com/o/oauth2/v2/auth";
        var parameters = new Dictionary<string, string>
        {
            { "client_id", _config.ClientId },
            { "redirect_uri", _config.RedirectUri },
            { "response_type", "code" },
            { "scope", GooglePhotosScope },
            { "state", state },
            { "prompt", "consent" },
            { "access_type", "offline" },
        };

        var query = string.Join(
            "&",
            parameters.Select(kvp =>
                $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"
            )
        );

        return $"{authUrl}?{query}";
    }

    public async Task<GooglePhotosTokens?> ExchangeCodeForTokenAsync(
        string code,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        try
        {
            var httpClient = httpClientFactory.CreateClient();
            var requestBody = new Dictionary<string, string>
            {
                { "client_id", _config.ClientId },
                { "client_secret", _config.ClientSecret },
                { "code", code },
                { "grant_type", "authorization_code" },
                { "redirect_uri", _config.RedirectUri },
            };

            var response = await httpClient.PostAsync(
                GoogleOAuthTokenUrl,
                new FormUrlEncodedContent(requestBody),
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(ct);
                var tokens = JsonSerializer.Deserialize<GooglePhotosTokens>(responseContent);

                if (tokens is not null)
                {
                    await SaveTokensAsync(tokens, ct);
                    return tokens;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                logger.LogError("Google OAuth error: {ErrorContent}", errorContent);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обмене кода на токены");
        }

        return null;
    }

    public async Task<bool> IsAuthorizedAsync(CancellationToken ct)
    {
        var token = await GetValidAccessTokenAsync(ct);
        return !string.IsNullOrWhiteSpace(token);
    }

    public async Task<string?> GetValidAccessTokenAsync(CancellationToken ct)
    {
        var authState = await LoadStateAsync(ct);
        var accessToken = authState.AccessToken;

        if (
            !string.IsNullOrWhiteSpace(accessToken)
            && DateTime.TryParse(authState.AccessTokenExpiresAtUtc, out var expiresAt)
        )
        {
            expiresAt = DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc);

            if (DateTime.Now < expiresAt)
            {
                return accessToken;
            }
            else
            {
                var newTokens = await RefreshAccessTokenAsync(ct);
                if (newTokens is not null)
                {
                    return newTokens.AccessToken;
                }
            }
        }

        return null;
    }

    private async Task<GooglePhotosTokens?> RefreshAccessTokenAsync(CancellationToken ct)
    {
        var refreshToken = (await LoadStateAsync(ct)).RefreshToken;

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        try
        {
            var httpClient = httpClientFactory.CreateClient();
            var requestBody = new Dictionary<string, string>
            {
                { "client_id", _config.ClientId },
                { "client_secret", _config.ClientSecret },
                { "refresh_token", refreshToken },
                { "grant_type", "refresh_token" },
            };

            var response = await httpClient.PostAsync(
                GoogleOAuthTokenUrl,
                new FormUrlEncodedContent(requestBody),
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(ct);
                var tokens = JsonSerializer.Deserialize<GooglePhotosTokens>(responseContent);

                if (tokens is not null)
                {
                    tokens.RefreshToken ??= refreshToken;
                    await SaveTokensAsync(tokens, ct);
                    return tokens;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                logger.LogError("Google refresh token error: {ErrorContent}", errorContent);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обновлении токена");
        }

        return null;
    }

    private async Task SaveTokensAsync(GooglePhotosTokens tokens, CancellationToken ct)
    {
        var expiresAtUtc = DateTime.Now.AddSeconds(tokens.ExpiresIn - 60);

        await SaveStateAsync(
            authState =>
            {
                authState.AccessToken = tokens.AccessToken;
                authState.AccessTokenExpiresAtUtc = expiresAtUtc.ToString("O");

                if (!string.IsNullOrWhiteSpace(tokens.RefreshToken))
                {
                    authState.RefreshToken = tokens.RefreshToken;
                }

                authState.IsAuthorized = true;
            },
            ct
        );
    }

    private async Task SaveStateAsync(Action<GooglePhotosAuthState> update, CancellationToken ct)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(ct);
        var state = await context.GooglePhotosAuthState.FirstOrDefaultAsync(
            row => row.Id == SingletonId,
            ct
        );

        if (state is null)
        {
            state = new GooglePhotosAuthState { Id = SingletonId };
            context.GooglePhotosAuthState.Add(state);
        }

        update(state);
        state.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(ct);
    }

    private async Task<GooglePhotosAuthState> LoadStateAsync(CancellationToken ct)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(ct);
        return await context
                .GooglePhotosAuthState.AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == SingletonId, ct)
            ?? new GooglePhotosAuthState();
    }
}
