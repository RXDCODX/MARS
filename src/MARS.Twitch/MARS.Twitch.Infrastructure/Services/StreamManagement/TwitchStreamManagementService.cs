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
    /// Смена категории трансляции. Сначала ищется точное совпадение названия,
    /// иначе берётся наиболее подходящая категория из поиска Twitch.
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
            var accessToken = tokenService.Token.AccessToken;
            var exactResponse = await api.Helix.Games.GetGamesAsync(
                gameNames: [query],
                accessToken: accessToken
            );
            if (exactResponse?.Data is null)
            {
                logger.LogWarning("Twitch не вернул данные о категории для: {GameName}", query);
                return StreamGameChangeResult.Failed();
            }

            var exact = exactResponse.Data.FirstOrDefault(game =>
                string.Equals(game.Name, query, StringComparison.OrdinalIgnoreCase)
            );
            (string Id, string Name)? game = exact is null ? null : (exact.Id, exact.Name);

            if (game is null)
            {
                var searchResponse = await api.Helix.Search.SearchCategoriesAsync(
                    query,
                    accessToken: accessToken
                );
                if (searchResponse?.Games is null)
                {
                    logger.LogWarning(
                        "Twitch не вернул результаты поиска категории для: {GameName}",
                        query
                    );
                    return StreamGameChangeResult.Failed();
                }

                game = searchResponse
                    .Games.Where(candidate => !string.IsNullOrWhiteSpace(candidate.Name))
                    .Select(
                        (candidate, index) =>
                            (Game: candidate, Rank: MatchRank(candidate.Name, query), Index: index)
                    )
                    .OrderBy(candidate => candidate.Rank)
                    .ThenBy(candidate => candidate.Index)
                    .Select(candidate =>
                        ((string Id, string Name)?)(candidate.Game.Id, candidate.Game.Name)
                    )
                    .FirstOrDefault();
            }

            if (game is null)
            {
                logger.LogWarning("Категория не найдена в Twitch: {GameName}", query);
                return StreamGameChangeResult.NotFound();
            }

            await api.Helix.Channels.ModifyChannelInformationAsync(
                TwitchConstants.ChannelId,
                new ModifyChannelInformationRequest { GameId = game.Value.Id },
                accessToken
            );

            logger.LogInformation(
                "Категория трансляции успешно изменена на: {GameName}",
                game.Value.Name
            );
            return StreamGameChangeResult.Changed(game.Value.Name);
        }
        catch (Exception ex)
        {
            logger.LogException(ex);
            return StreamGameChangeResult.Failed();
        }
    }

    private static int MatchRank(string name, string query)
    {
        if (string.Equals(name, query, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 2 : 3;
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
