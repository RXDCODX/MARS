namespace MARS.SoundRequest.Application.Models;

/// <summary>Применённая громкость и её монотонная версия для отсечения устаревших echo.</summary>
public class VolumeUpdateResult
{
    public float Volume { get; set; }

    public long VolumeRevision { get; set; }
}
