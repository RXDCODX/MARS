namespace MARS.Commands.Application.Services.TekkenFrameData;

public interface ITekkenFrameDataService
{
    Task<TekkenFrameDataLookupResult> FindMoveAsync(
        string query,
        CancellationToken cancellationToken
    );

    Task RefreshRosterAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TekkenCharacterSummaryDto>> GetCharactersAsync(
        CancellationToken cancellationToken
    );

    Task<TekkenCharacterDetailDto?> GetCharacterAsync(
        string slug,
        CancellationToken cancellationToken
    );

    Task<TekkenSearchResponseDto> SearchAsync(
        string query,
        int limit,
        int offset,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<string>> AddAliasAsync(
        string slug,
        string alias,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<string>> RemoveAliasAsync(
        string slug,
        string alias,
        CancellationToken cancellationToken
    );

    Task<TekkenCharacterImageData?> GetCharacterImageAsync(
        string slug,
        CancellationToken cancellationToken
    );
}
