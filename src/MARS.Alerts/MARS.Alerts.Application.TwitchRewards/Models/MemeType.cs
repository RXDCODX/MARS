namespace MARS.Alerts.Application.TwitchRewards.Models;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.MediaStorage.Domain.Entities.MemeType"/>.
public class MemeType
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string FolderPath { get; set; }
}
