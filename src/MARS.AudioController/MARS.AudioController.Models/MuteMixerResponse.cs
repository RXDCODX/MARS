using System.Collections.Generic;
using MARS.AudioController.Models;

namespace MARS.AudioController.Models;

/// <summary>
/// Ответ на mute микшера: сколько сессий было заглушено и какие именно.
/// </summary>
public sealed class MuteMixerResponse
{
    public int MutedSessionCount { get; set; }

    public IReadOnlyList<string> MutedProcessNames { get; set; } = [];
}
