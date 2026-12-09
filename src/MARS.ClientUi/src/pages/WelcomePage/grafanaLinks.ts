export const GRAFANA_BASE_PATH = "/grafana";

export const GRAFANA_SERVICES_DASHBOARD = "mars-services";
export const GRAFANA_LOGS_DASHBOARD = "mars-logs";

export interface GrafanaLinkOptions {
  instance?: string;
  from?: string;
  to?: string;
}

/**
 * Ссылка на провиженный дашборд Grafana за Gateway. Период фиксированный:
 * у Grafana есть свой time picker, а страница не должна навязывать чужой выбор.
 */
export const grafanaDashboardUrl = (
  uid: string,
  { instance, from = "now-6h", to = "now" }: GrafanaLinkOptions = {}
): string => {
  const params = new URLSearchParams({ from, to });
  if (instance) {
    params.set("var-instance", instance);
  }

  return `${GRAFANA_BASE_PATH}/d/${uid}?${params.toString()}`;
};

export const grafanaServicesUrl = (instance?: string): string =>
  grafanaDashboardUrl(GRAFANA_SERVICES_DASHBOARD, { instance });

export const grafanaLogsUrl = (): string =>
  grafanaDashboardUrl(GRAFANA_LOGS_DASHBOARD);
