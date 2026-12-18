namespace MARS.SoundRequest.Application.Models;

/// <summary>Элемент очереди в форме REST-контракта клиента.</summary>
public class QueueItemHubDto
{
    public string Id { get; set; } = string.Empty;

    public TrackInfoHubDto? Track { get; set; }

    public string RequestedByTwitchId { get; set; } = string.Empty;

    public string RequestedByDisplayName { get; set; } = string.Empty;

    public string RequestedAt { get; set; } = string.Empty;
}
