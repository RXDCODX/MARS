import { Modal, Tag, Typography } from "antd";

import { DataTable } from "@/components/ui";

import type { DashboardService } from "@/shared/api/dashboard";

import { formatBytes, formatUptime } from "../welcomeFormatters";
import { grafanaServicesUrl } from "../grafanaLinks";

export interface MetricModalProperties {
  open: boolean;
  title: string;
  services: DashboardService[];
  generatedAtUtc?: string;
  onClose: () => void;
}

const statusColor = (status: string): string => {
  switch (status.toLowerCase()) {
    case "running":
    case "online": {
      return "green";
    }
    case "starting": {
      return "blue";
    }
    case "error": {
      return "red";
    }
    default: {
      return "default";
    }
  }
};

const statusLabel = (status: string): string => {
  switch (status.toLowerCase()) {
    case "running": {
      return "Работает";
    }
    case "online": {
      return "Онлайн";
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

const columns = [
  {
    title: "Сервис",
    key: "service",
    render: (_: unknown, record: DashboardService) => (
      <Typography.Text strong>{record.displayName || record.name}</Typography.Text>
    ),
  },
  {
    title: "Статус",
    key: "status",
    render: (_: unknown, record: DashboardService) => (
      <Tag color={statusColor(record.status)}>{statusLabel(record.status)}</Tag>
    ),
  },
  {
    title: "CPU",
    key: "cpu",
    render: (_: unknown, record: DashboardService) =>
      record.cpuPercent == null ? "—" : `${record.cpuPercent.toFixed(1)}%`,
  },
  {
    title: "RAM",
    key: "memory",
    render: (_: unknown, record: DashboardService) =>
      formatBytes(record.memoryBytes),
  },
  {
    title: "GC Heap",
    key: "gc",
    render: (_: unknown, record: DashboardService) =>
      formatBytes(record.gcHeapBytes),
  },
  {
    title: "Потоки",
    key: "threads",
    render: (_: unknown, record: DashboardService) =>
      record.threadsCount == null ? "—" : String(record.threadsCount),
  },
  {
    title: "Аптайм",
    key: "uptime",
    render: (_: unknown, record: DashboardService) =>
      formatUptime(record.uptimeSeconds),
  },
];

/** Модалка с разбивкой показателя по всем контейнерам и ссылкой в Grafana. */
const MetricModal = ({
  open,
  title,
  services,
  generatedAtUtc,
  onClose,
}: MetricModalProperties) => (
  <Modal
    open={open}
    title={`${title}: по сервисам`}
    footer={null}
    width={960}
    onCancel={onClose}
    destroyOnHidden
  >
    <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
      <Typography.Text type="secondary" className="text-xs">
        {generatedAtUtc
          ? `Данные на ${new Date(generatedAtUtc).toLocaleTimeString()}`
          : "Данные обновляются автоматически"}
      </Typography.Text>
      <a
        href={grafanaServicesUrl()}
        target="_blank"
        rel="noopener noreferrer"
        className="text-sm"
      >
        Открыть в Grafana
      </a>
    </div>

    <DataTable<DashboardService>
      size="small"
      rowKey="name"
      dataSource={services}
      columns={columns}
      pagination={false}
      scroll={{ x: 760 }}
      emptyText="Нет данных о сервисах"
    />
  </Modal>
);

export default MetricModal;
