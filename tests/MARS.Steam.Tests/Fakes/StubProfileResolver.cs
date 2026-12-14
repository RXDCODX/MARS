using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Резолвер профиля для тестов: заданный ответ или отказ.</summary>
internal sealed class StubProfileResolver : ISteamProfileResolver
{
    public string? Result { get; set; }

    public Task<string?> ResolveAsync(
        string input,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Result);
}
