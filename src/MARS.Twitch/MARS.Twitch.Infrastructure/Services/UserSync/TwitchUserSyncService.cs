using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;
using User = TwitchLib.Api.Helix.Models.Users.GetUsers.User;

namespace MARS.Twitch.Infrastructure.Services.UserSync;

public class TwitchUserSyncService(
    ITwitchClient twitchClient,
    IDbContextFactory<TwitchDbContext> dbFactory,
    TwitchUserInfoService userInfoService,
    TokenService tokenService,
    ILogger<TwitchUserSyncService> logger,
    IHostApplicationLifetime lifetime,
    ITwitchEventValidationService validator,
    TimeProvider? timeProvider = null
) : BackgroundService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly Dictionary<string, DateTime> _lastUpdateTime = new();
    private readonly TimeSpan _updateCooldown = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OwnerSyncInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        lifetime.ApplicationStarted.Register(() =>
        {
            twitchClient.OnMessageReceived += OnMessageReceived;
            logger.LogInformation("TwitchUserSyncService started");
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncOwnerAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось синхронизировать владельца канала Twitch из API");
            }

            try
            {
                await Task.Delay(OwnerSyncInterval, _timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Синхронизирует строку владельца/ведущего канала с Twitch API: без чата
    /// владельца в базе может не быть или его цвет и имя устаревают.
    /// </summary>
    internal async Task SyncOwnerAsync(CancellationToken cancellationToken)
    {
        var userInfoTask = userInfoService.GetUserInfoAsync(
            TwitchConstants.ChannelId,
            cancellationToken
        );
        var chatColorTask = userInfoService.GetUserChatColorAsync(
            TwitchConstants.ChannelId,
            cancellationToken
        );

        await Task.WhenAll(userInfoTask, chatColorTask);

        var apiUser = await userInfoTask;
        if (apiUser is null)
        {
            logger.LogWarning(
                "Не удалось получить данные владельца канала Twitch {Login} из API",
                TwitchConstants.Channel
            );
            return;
        }

        var twitchId = string.IsNullOrWhiteSpace(apiUser.Id)
            ? TwitchConstants.ChannelId
            : apiUser.Id;
        var login = string.IsNullOrWhiteSpace(apiUser.Login)
            ? TwitchConstants.Channel
            : apiUser.Login.Trim().ToLowerInvariant();
        var displayName = string.IsNullOrWhiteSpace(apiUser.DisplayName)
            ? login
            : apiUser.DisplayName;

        await ApplyOwnerAsync(
            twitchId,
            login,
            displayName,
            apiUser.ProfileImageUrl,
            await chatColorTask,
            cancellationToken
        );
    }

    internal async Task ApplyOwnerAsync(
        string twitchId,
        string login,
        string displayName,
        string? profileImageUrl,
        string? chatColor,
        CancellationToken cancellationToken
    )
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var normalizedLogin = login.Trim().ToLowerInvariant();

            var existingUser = await db.TwitchUsers.FirstOrDefaultAsync(
                user => user.TwitchId == twitchId,
                cancellationToken
            );
            if (existingUser is null)
            {
                existingUser = await db.TwitchUsers.FirstOrDefaultAsync(
                    user => user.UserLogin.ToLower() == normalizedLogin,
                    cancellationToken
                );
            }

            if (existingUser is null)
            {
                var now = DateTime.UtcNow;
                db.TwitchUsers.Add(
                    new TwitchUserEntity
                    {
                        TwitchId = twitchId,
                        UserLogin = normalizedLogin,
                        DisplayName = displayName,
                        ProfileImageUrl = profileImageUrl,
                        ChatColor = chatColor,
                        LastUpdated = now,
                        CreatedAt = now,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation(
                    "Создан владелец канала Twitch {Login} ({TwitchId})",
                    normalizedLogin,
                    twitchId
                );
                return;
            }

            var needsUpdate = false;

            if (existingUser.UserLogin != normalizedLogin)
            {
                existingUser.UserLogin = normalizedLogin;
                needsUpdate = true;
            }

            if (existingUser.DisplayName != displayName)
            {
                existingUser.DisplayName = displayName;
                needsUpdate = true;
            }

            if (
                !string.IsNullOrWhiteSpace(profileImageUrl)
                && existingUser.ProfileImageUrl != profileImageUrl
            )
            {
                existingUser.ProfileImageUrl = profileImageUrl;
                needsUpdate = true;
            }

            if (!string.IsNullOrWhiteSpace(chatColor) && existingUser.ChatColor != chatColor)
            {
                existingUser.ChatColor = chatColor;
                needsUpdate = true;
            }

            if (needsUpdate)
            {
                existingUser.LastUpdated = DateTime.UtcNow;
                db.TwitchUsers.Update(existingUser);
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation(
                    "Обновлён владелец канала Twitch {Login} ({TwitchId})",
                    normalizedLogin,
                    twitchId
                );
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        twitchClient.OnMessageReceived -= OnMessageReceived;
        logger.LogInformation("TwitchUserSyncService stopped");
        return base.StopAsync(cancellationToken);
    }

    private async Task OnMessageReceived(object? sender, OnMessageReceivedArgs e)
    {
        var result = await validator
            .ForMessageReceived(e)
            .RequireChannel()
            .SkipBlacklisted()
            .ValidateWithResponseAsync(e.ChatMessage.Username);

        if (result.IsInvalid)
        {
            return;
        }

        try
        {
            await ProcessUserAsync(e.ChatMessage);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при обработке пользователя {UserId} ({UserName})",
                e.ChatMessage.UserId,
                e.ChatMessage.Username
            );
        }
    }

    private async Task ProcessUserAsync(ChatMessage chatMessage)
    {
        var userId = chatMessage.UserId;

        if (_lastUpdateTime.TryGetValue(userId, out var lastUpdate))
        {
            if (DateTime.Now - lastUpdate < _updateCooldown)
            {
                return;
            }
        }

        await _semaphore.WaitAsync();
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();

            var existingUser = await db
                .TwitchUsers.AsNoTracking()
                .FirstOrDefaultAsync(u => u.TwitchId == userId);

            if (existingUser == null)
            {
                await CreateUserAsync(db, chatMessage);
            }
            else
            {
                await UpdateUserAsync(db, existingUser, chatMessage);
            }

            _lastUpdateTime[userId] = DateTime.Now;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task CreateUserAsync(TwitchDbContext db, ChatMessage chatMessage)
    {
        var userId = chatMessage.UserId;
        var userName = chatMessage.Username;
        var displayName = chatMessage.DisplayName;

        logger.LogInformation(
            "Создание нового пользователя Twitch: {UserName} (ID: {UserId})",
            userName,
            userId
        );

        User? apiUser = null;
        string? chatColor = null;

        if (tokenService.Token?.AccessToken != null)
        {
            try
            {
                var userInfoTask = userInfoService.GetUserInfoAsync(userId);
                var chatColorTask = userInfoService.GetUserChatColorAsync(userId);

                await Task.WhenAll(userInfoTask, chatColorTask);

                apiUser = await userInfoTask;
                chatColor = await chatColorTask;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Не удалось получить информацию из API для пользователя {UserId}",
                    userId
                );
            }
        }

        var newUser = new TwitchUserEntity
        {
            TwitchId = userId,
            UserLogin = userName,
            DisplayName = displayName,
            IsModerator = chatMessage.UserDetail.IsModerator,
            IsVip = chatMessage.UserDetail.IsVip,
            ChatColor = chatColor ?? chatMessage.HexColor,
            ProfileImageUrl = apiUser?.ProfileImageUrl,
            CreatedAt = DateTime.Now,
            LastUpdated = DateTime.Now,
        };

        db.TwitchUsers.Add(newUser);
        await db.SaveChangesAsync();

        logger.LogInformation(
            "Пользователь Twitch создан: {UserName} (ID: {UserId}), Avatar: {Avatar}",
            userName,
            userId,
            apiUser?.ProfileImageUrl ?? "null"
        );
    }

    private async Task UpdateUserAsync(
        TwitchDbContext db,
        TwitchUserEntity existingUser,
        ChatMessage chatMessage
    )
    {
        var userId = chatMessage.UserId;
        var userName = chatMessage.Username;
        var displayName = chatMessage.DisplayName;

        var needsUpdate = false;

        if (existingUser.UserLogin != userName)
        {
            existingUser.UserLogin = userName;
            needsUpdate = true;
        }

        if (existingUser.DisplayName != displayName)
        {
            existingUser.DisplayName = displayName;
            needsUpdate = true;
        }

        if (existingUser.IsModerator != chatMessage.UserDetail.IsModerator)
        {
            existingUser.IsModerator = chatMessage.UserDetail.IsModerator;
            needsUpdate = true;
        }

        if (existingUser.IsVip != chatMessage.UserDetail.IsVip)
        {
            existingUser.IsVip = chatMessage.UserDetail.IsVip;
            needsUpdate = true;
        }

        var newChatColor = chatMessage.HexColor;
        if (existingUser.ChatColor != newChatColor && !string.IsNullOrWhiteSpace(newChatColor))
        {
            existingUser.ChatColor = newChatColor;
            needsUpdate = true;
        }

        if (
            string.IsNullOrWhiteSpace(existingUser.ProfileImageUrl)
            || DateTime.UtcNow - existingUser.LastUpdated > TimeSpan.FromDays(7)
        )
        {
            if (tokenService.Token?.AccessToken != null)
            {
                try
                {
                    var apiUser = await userInfoService.GetUserInfoAsync(userId);

                    if (apiUser != null && !string.IsNullOrWhiteSpace(apiUser.ProfileImageUrl))
                    {
                        existingUser.ProfileImageUrl = apiUser.ProfileImageUrl;
                        needsUpdate = true;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "Не удалось обновить аватарку для пользователя {UserId}",
                        userId
                    );
                }
            }
        }

        if (needsUpdate)
        {
            existingUser.LastUpdated = DateTime.Now;
            db.TwitchUsers.Update(existingUser);
            await db.SaveChangesAsync();
        }
    }

    protected void Dispose(bool disposing)
    {
        if (disposing)
        {
            _semaphore?.Dispose();
        }

        base.Dispose();
    }
}
