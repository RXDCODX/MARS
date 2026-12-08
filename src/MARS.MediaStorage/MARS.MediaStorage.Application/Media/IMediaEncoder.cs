namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Запуск самого кодирования. Вынесено из <see cref="IMediaTranscoder"/>, чтобы
/// логику замены оригинала и работы с кэшем можно было проверять без ffmpeg:
/// на CI-раннере его может не быть, а результат теста не должен зависеть от
/// установленного бинарника.
/// </summary>
public interface IMediaEncoder
{
    /// <summary>
    /// Кодирует файл и возвращает <c>null</c> при успехе либо текст ошибки.
    /// </summary>
    Task<string?> EncodeAsync(
        string sourceFilePath,
        string outputFilePath,
        CancellationToken cancellationToken = default
    );
}
