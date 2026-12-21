using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MARS.Twitch.Api.Controllers;

/// <summary>
/// Настройка hello-video: список зрителей, привязка медиа, участие и ручной тест.
/// </summary>
/// <remarks>
/// Админка ClientUi читает эти данные в табе «Hello video» на странице
/// Twitch-пользователей. Фактический показ запускается тем же путём, что и из
/// чата: строка помечается pending, затем публикуется запрос в MARS.Alerts.
/// </remarks>
[ApiController]
[Route("api/[controller]")]
public class HelloVideosController(
    IDbContextFactory<TwitchDbContext> dbFactory,
    IHelloVideoNotifier notifier,
    ILogger<HelloVideosController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<OperationResult<List<HelloVideoUserDto>>>> GetAll(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var users = await Project(db.HelloVideosUsers.AsNoTracking())
                .OrderBy(u => u.DisplayName)
                .ToListAsync(cancellationToken);

            return Ok(OperationResult<List<HelloVideoUserDto>>.Ok(users));
        }
        catch (Exception exception)
        {
            logger.LogException(exception);
            return Ok(
                OperationResult<List<HelloVideoUserDto>>.Fail(
                    "Ошибка при получении списка hello-video"
                )
            );
        }
    }

    [HttpPost]
    public async Task<ActionResult<OperationResult<HelloVideoUserDto>>> Create(
        [FromBody] HelloVideoCreateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var twitchId = request.TwitchId?.Trim();

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return Ok(OperationResult<HelloVideoUserDto>.Fail("Не указан Twitch ID"));
        }

        if (request.MediaInfoId == Guid.Empty)
        {
            return Ok(OperationResult<HelloVideoUserDto>.Fail("Не выбрано медиа"));
        }

        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

            var twitchUserExists = await db.TwitchUsers.AnyAsync(
                u => u.TwitchId == twitchId,
                cancellationToken
            );

            if (!twitchUserExists)
            {
                return Ok(
                    OperationResult<HelloVideoUserDto>.Fail("Пользователь Twitch не найден в базе")
                );
            }

            var duplicate = await db.HelloVideosUsers.AnyAsync(
                e => e.TwitchId == twitchId,
                cancellationToken
            );

            if (duplicate)
            {
                return Ok(
                    OperationResult<HelloVideoUserDto>.Fail(
                        "Этот зритель уже добавлен в hello-video"
                    )
                );
            }

            var entity = new HelloVideosUsers
            {
                TwitchId = twitchId,
                MediaInfoId = request.MediaInfoId,
                IsEnabled = request.IsEnabled,
                // «Ещё не показывали»: правило сравнивает календарные даты, и
                // фиксированная дата в прошлом снимает вопрос с Kind у значения.
                LastTimeNotif = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            };

            db.HelloVideosUsers.Add(entity);
            await db.SaveChangesAsync(cancellationToken);

            var created = await Project(db.HelloVideosUsers.AsNoTracking())
                .FirstAsync(u => u.Id == entity.Id, cancellationToken);

            return Ok(OperationResult<HelloVideoUserDto>.Ok(created));
        }
        catch (Exception exception)
        {
            logger.LogException(exception);
            return Ok(OperationResult<HelloVideoUserDto>.Fail("Ошибка при добавлении зрителя"));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OperationResult<HelloVideoUserDto>>> Update(
        [FromRoute] Guid id,
        [FromBody] HelloVideoUpdateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.MediaInfoId == Guid.Empty)
        {
            return Ok(OperationResult<HelloVideoUserDto>.Fail("Не выбрано медиа"));
        }

        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await db.HelloVideosUsers.FirstOrDefaultAsync(
                e => e.Id == id,
                cancellationToken
            );

            if (entity is null)
            {
                return Ok(OperationResult<HelloVideoUserDto>.Fail("Строка не найдена"));
            }

            entity.MediaInfoId = request.MediaInfoId;
            entity.IsEnabled = request.IsEnabled;
            await db.SaveChangesAsync(cancellationToken);

            var updated = await Project(db.HelloVideosUsers.AsNoTracking())
                .FirstAsync(u => u.Id == id, cancellationToken);

            return Ok(OperationResult<HelloVideoUserDto>.Ok(updated));
        }
        catch (Exception exception)
        {
            logger.LogException(exception);
            return Ok(OperationResult<HelloVideoUserDto>.Fail("Ошибка при изменении hello-video"));
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<OperationResult<bool>>> Delete(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await db.HelloVideosUsers.FirstOrDefaultAsync(
                e => e.Id == id,
                cancellationToken
            );

            if (entity is null)
            {
                return Ok(OperationResult<bool>.Fail("Строка не найдена"));
            }

            db.HelloVideosUsers.Remove(entity);
            await db.SaveChangesAsync(cancellationToken);

            return Ok(OperationResult<bool>.Ok(true));
        }
        catch (Exception exception)
        {
            logger.LogException(exception);
            return Ok(OperationResult<bool>.Fail("Ошибка при удалении hello-video"));
        }
    }

    /// <summary>
    /// Ручной показ для проверки привязки. Игнорирует дату и кулдаун, но
    /// пишет статус попытки, чтобы админка увидела итог подтверждения.
    /// </summary>
    [HttpPost("{id:guid}/test")]
    public async Task<ActionResult<OperationResult<HelloVideoTestResult>>> Test(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await db
                .HelloVideosUsers.Include(e => e.TwitchUser)
                .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

            if (entity is null)
            {
                return Ok(OperationResult<HelloVideoTestResult>.Fail("Строка не найдена"));
            }

            var attemptId = Guid.NewGuid();
            entity.LastAttemptAt = DateTime.UtcNow;
            entity.LastAttemptStatus = HelloVideoAttemptStatus.Pending;
            entity.LastAttemptError = null;
            entity.LastAttemptCorrelationId = attemptId;
            await db.SaveChangesAsync(cancellationToken);

            var sent = await notifier.SendAlertAsync(
                new HelloVideoAlertDto
                {
                    AttemptId = attemptId,
                    TwitchId = entity.TwitchId,
                    DisplayName = entity.TwitchUser?.DisplayName ?? entity.TwitchId,
                    Message = string.Empty,
                    MediaInfoId = entity.MediaInfoId,
                }
            );

            if (!sent)
            {
                entity.LastAttemptStatus = HelloVideoAttemptStatus.Failed;
                entity.LastAttemptError = "media-missing";
                entity.LastAttemptCorrelationId = null;
                await db.SaveChangesAsync(cancellationToken);

                return Ok(
                    OperationResult<HelloVideoTestResult>.Fail(
                        "Медиа не найдено в MARS.MediaStorage"
                    )
                );
            }

            return Ok(
                OperationResult<HelloVideoTestResult>.Ok(
                    new HelloVideoTestResult { AttemptId = attemptId }
                )
            );
        }
        catch (Exception exception)
        {
            logger.LogException(exception);
            return Ok(OperationResult<HelloVideoTestResult>.Fail("Ошибка ручного показа"));
        }
    }

    private static IQueryable<HelloVideoUserDto> Project(IQueryable<HelloVideosUsers> source) =>
        source.Select(e => new HelloVideoUserDto
        {
            Id = e.Id,
            TwitchId = e.TwitchId,
            UserLogin = e.TwitchUser == null ? null : e.TwitchUser.UserLogin,
            DisplayName = e.TwitchUser == null ? null : e.TwitchUser.DisplayName,
            ProfileImageUrl = e.TwitchUser == null ? null : e.TwitchUser.ProfileImageUrl,
            ChatColor = e.TwitchUser == null ? null : e.TwitchUser.ChatColor,
            MediaInfoId = e.MediaInfoId,
            IsEnabled = e.IsEnabled,
            LastTimeNotif = e.LastTimeNotif,
            LastAttemptAt = e.LastAttemptAt,
            LastAttemptStatus = e.LastAttemptStatus,
            LastAttemptError = e.LastAttemptError,
            ConsecutiveFailures = e.ConsecutiveFailures,
            CooldownUntil = e.CooldownUntil,
        });
}
