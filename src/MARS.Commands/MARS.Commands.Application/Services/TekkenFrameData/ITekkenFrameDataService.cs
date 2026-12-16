namespace MARS.Commands.Application.Services.TekkenFrameData;

public interface ITekkenFrameDataService
{
    Task<TekkenFrameDataLookupResult> FindMoveAsync(
        string query,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Перечитывает список персонажей из sitemap Okizeme и заменяет им ростер в БД.
    /// </summary>
    Task RefreshRosterAsync(CancellationToken cancellationToken);
}
