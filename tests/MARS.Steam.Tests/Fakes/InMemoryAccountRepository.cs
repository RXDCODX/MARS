using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Учётная запись в памяти: одна строка, как и в базе.</summary>
internal sealed class InMemoryAccountRepository : ISteamAccountRepository
{
    public SteamAccount? Account { get; set; }

    public int DeleteCalls { get; private set; }

    /// <summary>Вызывается на чтении: тест узнаёт, что воркер дошёл до базы.</summary>
    public Action? OnGet { get; set; }

    public Task<SteamAccount?> GetAsync(CancellationToken cancellationToken = default)
    {
        OnGet?.Invoke();

        return Task.FromResult(Account);
    }

    public Task SaveAsync(SteamAccount account, CancellationToken cancellationToken = default)
    {
        account.Id = account.Id == 0 ? 1 : account.Id;
        Account = account;

        return Task.CompletedTask;
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        DeleteCalls++;
        Account = null;

        return Task.CompletedTask;
    }
}
