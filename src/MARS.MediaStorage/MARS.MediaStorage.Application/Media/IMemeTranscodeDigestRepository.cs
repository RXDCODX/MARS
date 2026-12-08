using MARS.MediaStorage.Domain.Entities;

namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Журнал конвертаций, из которого собирается суточный дайджест.
/// </summary>
public interface IMemeTranscodeDigestRepository
{
    Task AddAsync(
        MemeTranscodeConversion conversion,
        CancellationToken cancellationToken = default
    );

    /// <summary>Записи, ещё не попавшие ни в одно отправленное сообщение.</summary>
    Task<IReadOnlyList<MemeTranscodeConversion>> GetUndeliveredAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>Когда последний раз дайджест был доставлен хотя бы одному адресату.</summary>
    Task<DateTimeOffset?> GetLastDeliveredAtAsync(CancellationToken cancellationToken = default);

    Task MarkDeliveredAsync(
        IReadOnlyList<Guid> ids,
        DateTimeOffset deliveredAtUtc,
        CancellationToken cancellationToken = default
    );

    /// <summary>Удаляет доставленные записи старше порога хранения.</summary>
    Task<int> DeleteDeliveredBeforeAsync(
        DateTimeOffset cutoffUtc,
        CancellationToken cancellationToken = default
    );
}
