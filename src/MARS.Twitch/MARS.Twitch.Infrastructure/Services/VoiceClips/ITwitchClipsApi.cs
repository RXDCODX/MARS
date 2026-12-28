namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

/// <summary>
/// Минимальный адаптер Twitch Helix для голосовых клипов.
/// </summary>
public interface ITwitchClipsApi
{
    Task<TwitchCreatedClip> CreateClipAsync(string title, CancellationToken cancellationToken);

    Task<string?> GetClipUrlAsync(string clipId, CancellationToken cancellationToken);
}
