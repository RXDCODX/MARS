using System.Collections.Generic;
using MARS.AudioController.Models;

namespace MARS.AudioController.Models;

/// <summary>
/// Список сессий, которые сейчас заглушены микшером.
/// </summary>
public sealed class MutedSessionsResponse
{
    public IReadOnlyList<MutedSessionDto> Sessions { get; set; } = [];
}
