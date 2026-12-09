using MARS.Admin.Api.Contracts;

namespace MARS.Admin.Api.Services;

/// <summary>
/// Снимок обзора дашборда: статусы сервисов, инфраструктура, алерты, подключения
/// и метрики Prometheus.
/// </summary>
public interface IDashboardOverviewService
{
    DashboardOverviewResponse? Current { get; }

    Task<DashboardOverviewResponse> GetSnapshotAsync(CancellationToken cancellationToken = default);

    Task<DashboardOverviewResponse> RefreshAsync(CancellationToken cancellationToken = default);
}
