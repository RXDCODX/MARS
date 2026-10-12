using System;

namespace MARS.TwitchCore.Services.Events;

public class TwitchMessageDeletedEvent
{
    public string MessageId { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public DateTime DeletedAt { get; set; } = DateTime.UtcNow;
}
