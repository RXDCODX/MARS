using MARS.Tekken.Application.Models;

namespace MARS.Tekken.Application.Ports;

public interface ITekkenApiClient
{
    Task<TekkenProfile> GetProfileAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TekkenBattleRecord>> GetRankedHistoryAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );
}

/// <summary>Ошибка Cosmos API с текстом, пригодным для показа администратору.</summary>
public sealed class TekkenApiException(string message) : Exception(message);
