using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Services;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Список доступа объединяет ручную выдачу и текущее членство в донатном чате,
/// а источник виден вызывающему.
/// </summary>
public sealed class TelegramWhitelistServiceTests : IDisposable
{
    private readonly ChatTestDbContextFactory _factory = new();

    [Fact]
    public async Task ReturnsEffectiveAccessWithSource()
    {
        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            // Миграции импортируют легаси-пользователей: список доступа должен
            // проверяться на своём наборе, а не на стенде монолита.
            db.TelegramUsers.RemoveRange(db.TelegramUsers);
            await db.SaveChangesAsync(Token);

            db.TelegramUsers.AddRange(
                new TelegramUser
                {
                    UserId = 1,
                    Name = "a-manual",
                    PyroAlertsAccess = true,
                },
                new TelegramUser
                {
                    UserId = 2,
                    Name = "b-chat",
                    PyroAlertsChatMember = true,
                },
                new TelegramUser
                {
                    UserId = 3,
                    Name = "c-both",
                    PyroAlertsAccess = true,
                    PyroAlertsChatMember = true,
                },
                new TelegramUser { UserId = 4, Name = "d-none" }
            );
            await db.SaveChangesAsync(Token);
        }

        var entries = await new TelegramWhitelistService(_factory).GetPyroAlertsUsersAsync(Token);

        Assert.Collection(
            entries,
            entry =>
            {
                Assert.Equal("a-manual", entry.Name);
                Assert.Equal("manual", entry.Source);
            },
            entry =>
            {
                Assert.Equal("b-chat", entry.Name);
                Assert.Equal("chat", entry.Source);
            },
            entry =>
            {
                Assert.Equal("c-both", entry.Name);
                Assert.Equal("manual+chat", entry.Source);
            }
        );
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
