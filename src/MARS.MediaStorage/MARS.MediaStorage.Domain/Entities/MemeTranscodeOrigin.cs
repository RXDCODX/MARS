namespace MARS.MediaStorage.Domain.Entities;

/// <summary>
/// Откуда пришла конвертация: фоновый обход мемов или подготовка к показу.
/// </summary>
public enum MemeTranscodeOrigin
{
    Worker = 0,
    Playback = 1,
}
