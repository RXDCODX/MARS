using System.Diagnostics.CodeAnalysis;

namespace MARS.MediaStorage.Domain.Entities;

/// <summary>
/// Одна попытка перекодирования медиафайла. Копится для суточного дайджеста:
/// пока запись не доставлена, она попадает в следующее сообщение, поэтому
/// рестарт контейнера не теряет события.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class MemeTranscodeConversion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string FilePath { get; set; } = string.Empty;

    public MemeTranscodeOrigin Origin { get; set; } = MemeTranscodeOrigin.Worker;

    public bool Succeeded { get; set; }

    public bool ReplacedOriginal { get; set; }

    public string? Error { get; set; }

    public long? SourceBitrateKbps { get; set; }

    public long? OutputBitrateKbps { get; set; }

    public long? OutputSizeBytes { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? DeliveredAtUtc { get; set; }
}
