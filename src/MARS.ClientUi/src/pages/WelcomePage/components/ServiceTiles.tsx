import { Card, Tag } from "antd";
import { memo } from "react";

import type { DashboardService } from "@/shared/api/dashboard";

import { grafanaServicesUrl } from "../grafanaLinks";
import { formatBytes } from "../welcomeFormatters";

const statusTone = (status: string): "ok" | "warning" | "error" | "neutral" => {
  switch (status.toLowerCase()) {
    case "running":
    case "online": {
      return "ok";
    }
    case "starting": {
      return "warning";
    }
    case "error": {
      return "error";
    }
    default: {
      return "neutral";
    }
  }
};

const statusLabel = (status: string): string => {
  switch (status.toLowerCase()) {
    case "running": {
      return "Работает";
    }
    case "starting": {
      return "Запуск";
    }
    case "error": {
      return "Ошибка";
    }
    case "stopped": {
      return "Остановлен";
    }
    default: {
      return status || "Неизвестно";
    }
  }
};

const ServiceTile = memo(({ service }: { service: DashboardService }) => {
  const tone = statusTone(service.status);

  return (
    <a
      href={grafanaServicesUrl(service.name)}
      target="_blank"
      rel="noopener noreferrer"
      className="no-underline"
      data-testid={`service-tile-${service.name}`}
      aria-label={`${service.displayName || service.name}: ${statusLabel(service.status)}. Открыть в Grafana`}
    >
      <Card size="small" className="h-full transition-colors" hoverable>
        <div className="flex items-start justify-between gap-2">
          <strong className="text-[14px] font-semibold text-[var(--site-text-primary)]">
            {service.displayName || service.name}
          </strong>
          <Tag
            color={
              tone === "ok" ? "green" : tone === "error" ? "red" : "default"
            }
          >
            {statusLabel(service.status)}
          </Tag>
        </div>
        <p className="m-0 mt-2 text-[12px] text-[var(--site-text-secondary)]">
          CPU:{" "}
          {service.cpuPercent == undefined
            ? "—"
            : `${service.cpuPercent.toFixed(1)}%`}
          {" · "}
          RAM: {formatBytes(service.memoryBytes)}
        </p>
      </Card>
    </a>
  );
});
ServiceTile.displayName = "ServiceTile";

export interface ServiceTilesProperties {
  services: DashboardService[];
  activeAlerts?: number | null;
  infrastructure?: Array<{ name: string; status: string }>;
}

/** Сетка контейнеров: клик открывает Grafana с фильтром по инстансу. */
const ServiceTiles = ({
  services,
  activeAlerts,
  infrastructure = [],
}: ServiceTilesProperties) => (
  <div>
    <div className="mb-2 flex flex-wrap items-center gap-2">
      <Tag color={(activeAlerts ?? 0) > 0 ? "red" : "green"}>
        Алерты: {activeAlerts ?? 0}
      </Tag>
      {infrastructure.map(item => (
        <Tag
          key={item.name}
          color={item.status.toLowerCase() === "online" ? "green" : "red"}
        >
          {item.name}: {item.status}
        </Tag>
      ))}
    </div>

    <div className="grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
      {services.map(service => (
        <ServiceTile key={service.name} service={service} />
      ))}
    </div>
  </div>
);

export default ServiceTiles;
