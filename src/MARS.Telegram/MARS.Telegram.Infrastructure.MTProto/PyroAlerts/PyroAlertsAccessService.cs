using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Доступ к PyroAlerts и состав донатного чата в базе MARS.Telegram.
/// </summary>
/// <remarks>
/// Эффективный доступ — объединение ручной выдачи
/// (<see cref="TelegramUser.PyroAlertsAccess"/>) и текущего членства
/// (<see cref="TelegramUser.PyroAlertsChatMember"/>). Выход из чата снимает
/// только второе поле: ручную выдачу синхронизация не трогает.
/// </remarks>
public sealed class PyroAlertsAccessService(IDbContextFactory<ChatDbContext> dbContextFactory)
{
    public async Task<bool> HasDirectAccessAsync(
        long userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TelegramUsers.AsNoTracking()
            .Where(user =>
                user.UserId == userId && (user.PyroAlertsAccess || user.PyroAlertsChatMember)
            )
            .AnyAsync(cancellationToken);
    }

    public async Task<string?> GetNameAsync(
        long userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var name = await db
            .TelegramUsers.AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => user.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    /// <summary>
    /// Ставит или снимает членство в чате; имя обновляется, если оно известно.
    /// </summary>
    public async Task ApplyMembershipAsync(
        long userId,
        string? name,
        bool isMember,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.TelegramUsers.FirstOrDefaultAsync(
            row => row.UserId == userId,
            cancellationToken
        );

        if (user is null)
        {
            if (!isMember)
            {
                return;
            }

            db.TelegramUsers.Add(
                new TelegramUser
                {
                    UserId = userId,
                    Name = string.IsNullOrWhiteSpace(name) ? userId.ToString() : name,
                    PyroAlertsChatMember = true,
                }
            );
            await SaveIgnoringDuplicateAsync(db, cancellationToken);
            return;
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            user.Name = name;
        }

        user.PyroAlertsChatMember = isMember;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Пользователи, которых база считает текущими членами чата.</summary>
    public async Task<IReadOnlyList<long>> GetChatMembersAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TelegramUsers.AsNoTracking()
            .Where(user => user.PyroAlertsChatMember)
            .Select(user => user.UserId)
            .ToListAsync(cancellationToken);
    }

    private static async Task SaveIgnoringDuplicateAsync(
        ChatDbContext db,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Два сообщения от нового участника пришли одновременно: строку уже
            // создал соседний обработчик. Для доступа это тот же результат.
            db.ChangeTracker.Clear();
        }
    }
}
