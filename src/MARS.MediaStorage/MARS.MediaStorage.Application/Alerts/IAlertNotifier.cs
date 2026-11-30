using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.Alerts;

public interface IAlertNotifier
{
    Task SendAlertAsync(MediaDto mediaDto, CancellationToken cancellationToken = default);
}
