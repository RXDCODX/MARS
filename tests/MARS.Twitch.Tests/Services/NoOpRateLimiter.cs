using TwitchLib.Api.Core.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Рейт лимитер без задержек: в тестах TwitchLib настоящий лимитер ждал бы
/// секунды между вызовами и ничего не проверял.
/// </summary>
internal sealed class NoOpRateLimiter : IRateLimiter
{
    public Task Perform(Func<Task> perform, CancellationToken cancellationToken) => perform();

    public Task Perform(Func<Task> perform) => perform();

    public Task<T> Perform<T>(Func<Task<T>> perform) => perform();

    public Task<T> Perform<T>(Func<Task<T>> perform, CancellationToken cancellationToken) =>
        perform();

    public Task Perform(Action perform, CancellationToken cancellationToken)
    {
        perform();
        return Task.CompletedTask;
    }

    public Task Perform(Action perform)
    {
        perform();
        return Task.CompletedTask;
    }

    public Task<T> Perform<T>(Func<T> perform) => Task.FromResult(perform());

    public Task<T> Perform<T>(Func<T> perform, CancellationToken cancellationToken) =>
        Task.FromResult(perform());
}
