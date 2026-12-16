namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Внешний источник фреймдаты Tekken 8 (Okizeme). Интерфейс отделён от HTTP,
/// чтобы синхронизацию можно было проверять без сети.
/// </summary>
public interface ITekkenFrameDataSource
{
    Task<IReadOnlyList<TekkenFrameSourceCharacter>> GetCharactersAsync(
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<TekkenFrameSourceMove>> GetMovesAsync(
        string slug,
        CancellationToken cancellationToken
    );
}
