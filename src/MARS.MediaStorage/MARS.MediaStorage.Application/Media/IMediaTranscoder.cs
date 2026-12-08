namespace MARS.MediaStorage.Application.Media;

public interface IMediaTranscoder
{
    Task<TranscodeOutcome> EnsurePlayableAsync(
        string sourceFullPath,
        CancellationToken cancellationToken = default
    );
}
