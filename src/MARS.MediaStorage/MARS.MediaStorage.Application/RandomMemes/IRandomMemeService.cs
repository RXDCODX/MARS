using MARS.MediaStorage.Domain.Entities;

namespace MARS.MediaStorage.Application.RandomMemes;

public interface IRandomMemeService
{
    Task<IEnumerable<MemeType>> GetAllMemeTypesAsync(CancellationToken cancellationToken = default);
    Task<MemeType?> GetMemeTypeByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<MemeType> CreateMemeTypeAsync(
        MemeType memeType,
        CancellationToken cancellationToken = default
    );
    Task<MemeType> UpdateMemeTypeAsync(
        MemeType memeType,
        CancellationToken cancellationToken = default
    );
    Task<bool> DeleteMemeTypeAsync(int id, CancellationToken cancellationToken = default);

    Task<IEnumerable<MemeOrder>> GetAllMemeOrdersAsync(
        CancellationToken cancellationToken = default
    );
    Task<MemeOrder?> GetMemeOrderByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<MemeOrder>> GetMemeOrdersByTypeAsync(
        int typeId,
        CancellationToken cancellationToken = default
    );
    Task<MemeOrder> CreateMemeOrderAsync(
        MemeOrder memeOrder,
        CancellationToken cancellationToken = default
    );
    Task<MemeOrder> UpdateMemeOrderAsync(
        MemeOrder memeOrder,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Помечает файл как неконвертируемый (или снимает пометку). Отдельный
    /// метод, потому что <see cref="UpdateMemeOrderAsync"/> это поле не
    /// переносит, чтобы правка очереди в UI его не сбрасывала.
    /// </summary>
    Task<bool> SetFileNotConvertableAsync(
        Guid id,
        bool isFileNotConvertable,
        CancellationToken cancellationToken = default
    );

    Task<bool> DeleteMemeOrderAsync(Guid id, CancellationToken cancellationToken = default);

    Task<MemeOrder?> GetRandomMemeAsync(
        int? typeId = null,
        CancellationToken cancellationToken = default
    );
    Task<MemeOrder?> GetNextMemeOrderAsync(
        string folderPath,
        CancellationToken cancellationToken = default
    );
    Task<int> GetMemeOrderCountAsync(
        int? typeId = null,
        CancellationToken cancellationToken = default
    );
    Task ReorderMemeOrdersAsync(int typeId, CancellationToken cancellationToken = default);
}
