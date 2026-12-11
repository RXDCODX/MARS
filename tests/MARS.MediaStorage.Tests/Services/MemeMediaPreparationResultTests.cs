namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Итог подготовки файла: признак «файл реально перекодирован» выводится из
/// результата транскода, а не из сравнения путей, иначе переиспользованный кэш
/// попадал бы в отчёт как новая работа.
/// </summary>
public sealed class MemeMediaPreparationResultTests
{
    [Fact]
    public void MissingFileWasNotTranscoded()
    {
        var result = MemeMediaPreparationResult.Missing();

        Assert.False(result.FileExists);
        Assert.False(result.WasTranscoded);
        Assert.Null(result.Media);
        Assert.Null(result.Transcode);
    }
}
