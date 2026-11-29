using MARS.AudioController.Models;

namespace MARS.AudioController.Models;

/// <summary>
/// Ответ на unmute микшера: сколько сессий было разблокировано.
/// </summary>
public sealed class UnmuteMixerResponse
{
    public int UnmutedSessionCount { get; set; }
}
