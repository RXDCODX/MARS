using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Helix.Models.Channels.GetChannelInformation;
using TwitchLib.Api.Helix.Models.Channels.ModifyChannelInformation;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.StreamManagement;

/// <summary>
/// Сервис для управления трансляцией Twitch (название, категория, теги)
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TwitchStreamManagementService(
    ITwitchAPI api,
    TokenService tokenService,
    ILogger<TwitchStreamManagementService> logger
) : BackgroundService
{
    public bool IsServiceActive { get; set; } = true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    /// <summary>
    /// Смена названия трансляции
    /// </summary>
    public async Task<bool> ChangeStreamTitleAsync(string newTitle)
    {
        if (!IsServiceActive)
        {
            logger.LogWarning("Сервис управления трансляцией отключен");
            return false;
        }

        if (string.IsNullOrWhiteSpace(newTitle))
        {
            logger.LogWarning("Название трансляции не может быть пустым");
            return false;
        }

        if (tokenService.Token?.AccessToken == null)
        {
            logger.LogError("Токен доступа недоступен");
            return false;
        }

        try
        {
            var request = new ModifyChannelInformationRequest { Title = newTitle.Trim() };

            await api.Helix.Channels.ModifyChannelInformationAsync(
                TwitchConstants.ChannelId,
                request,
                tokenService.Token.AccessToken
            );

            logger.LogInformation("Название трансляции успешно изменено на: {NewTitle}", newTitle);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            return false;
        }
    }

    /// <summary>
    /// Получение текущей информации о трансляции
    /// </summary>
    public async Task<ChannelInformation?> GetStreamInfoAsync()
    {
        if (!IsServiceActive)
        {
            return null;
        }

        if (tokenService.Token?.AccessToken == null)
        {
            logger.LogError("Токен доступа недоступен");
            return null;
        }

        try
        {
            var response = await api.Helix.Channels.GetChannelInformationAsync(
                TwitchConstants.ChannelId,
                tokenService.Token.AccessToken
            );

            return response.Data.FirstOrDefault();
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            return null;
        }
    }

    /// <summary>
    /// Получение текущего названия трансляции
    /// </summary>
    public async Task<string?> GetCurrentTitleAsync()
    {
        var streamInfo = await GetStreamInfoAsync();
        return streamInfo?.Title;
    }

    /// <summary>
    /// Смена категории трансляции. Категория меняется только при точном
    /// совпадении названия; иначе возвращаются похожие варианты без изменения.
    /// </summary>
    public async Task<StreamGameChangeResult> ChangeStreamGameAsync(string newGame)
    {
        if (!IsServiceActive)
        {
            logger.LogWarning("Сервис управления трансляцией отключен");
            return StreamGameChangeResult.Failed();
        }

        var query = newGame?.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            logger.LogWarning("Категория трансляции не может быть пустой");
            return StreamGameChangeResult.Failed();
        }

        if (tokenService.Token?.AccessToken == null)
        {
            logger.LogError("Токен доступа недоступен");
            return StreamGameChangeResult.Failed();
        }

        try
        {
            var response = await api.Helix.Games.GetGamesAsync(
                gameNames: [query],
                accessToken: tokenService.Token.AccessToken
            );
            if (response?.Data is null)
            {
                logger.LogWarning("Twitch не вернул данные о категории для: {GameName}", query);
                return StreamGameChangeResult.Failed();
            }

            var games = response.Data;
            var exactMatches = games
                .Where(game => string.Equals(game.Name, query, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (exactMatches.Length == 1)
            {
                var game = exactMatches[0];
                await api.Helix.Channels.ModifyChannelInformationAsync(
                    TwitchConstants.ChannelId,
                    new ModifyChannelInformationRequest { GameId = game.Id },
                    tokenService.Token.AccessToken
                );

                logger.LogInformation(
                    "Категория трансляции успешно изменена на: {GameName}",
                    game.Name
                );
                return StreamGameChangeResult.Changed(game.Name);
            }

            var candidates = games
                .Select(game => game.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return candidates.Length == 0
                ? StreamGameChangeResult.NotFound()
                : StreamGameChangeResult.WithCandidates(candidates);
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            return StreamGameChangeResult.Failed();
        }
    }

    /// <summary>
    /// Получение текущей категории трансляции
    /// </summary>
    public async Task<string?> GetCurrentGameNameAsync()
    {
        var streamInfo = await GetStreamInfoAsync();
        return string.IsNullOrWhiteSpace(streamInfo?.GameName) ? null : streamInfo.GameName;
    }

    /// <summary>
    /// Проверка доступности сервиса
    /// </summary>
    public bool IsServiceAvailable()
    {
        return IsServiceActive && tokenService.Token?.AccessToken != null;
    }
}
