import {
  faBolt,
  faCheckCircle,
  faClock,
  faExclamationTriangle,
  faEyeSlash,
  faList,
  faPlay,
  faRedo,
  faRefresh,
  faSearch,
  faStop,
  faSyncAlt,
  faTimesCircle,
} from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import {
  Badge,
  Button,
  Drawer,
  Input,
  Progress,
  Space,
  Switch,
  Tooltip,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import { memo, useCallback, useEffect, useMemo } from "react";
import { useNavigate } from "react-router-dom";

import { DataTable, StateBlock } from "@/components/ui";
import { useAsyncResource } from "@/shared/hooks";
import type { ServiceInfo } from "@/shared/stores/serviceStore";
import { useServiceStore } from "@/shared/stores/serviceStore";

import LogViewer from "./LogViewer";
import ServiceDetails from "./ServiceDetails";

const statusColors: Record<string, string> = {
  Running: "#198754",
  Stopped: "#6c757d",
  Starting: "#0dcaf0",
  Stopping: "#ffc107",
  Error: "#dc3545",
  Unknown: "#343a40",
};

const statusOrder = [
  "Running",
  "Stopped",
  "Starting",
  "Stopping",
  "Error",
  "Unknown",
];

const statusIcon = (status: string) => {
  switch (status) {
    case "Running": {
      return faCheckCircle;
    }
    case "Error": {
      return faExclamationTriangle;
    }
    case "Stopped": {
      return faTimesCircle;
    }
    case "Starting": {
      return faClock;
    }
    case "Stopping": {
      return faBolt;
    }
    default: {
      return faEyeSlash;
    }
  }
};

const StatusBadge = memo(({ status }: { status: string }) => (
  <Badge
    color={statusColors[status] ?? "#6c757d"}
    style={{ borderRadius: 16, padding: "2px 10px" }}
    text={
      <>
        <FontAwesomeIcon icon={statusIcon(status)} aria-hidden="true" />{" "}
        {status}
      </>
    }
  />
));
StatusBadge.displayName = "StatusBadge";

const formatDate = (value?: string) =>
  value ? new Date(value).toLocaleString() : "-";

function ServerViewerUI() {
  const {
    services,
    loading,
    error,
    actionLoading,
    logs,
    logsService,
    logsLoading,
    statusFilter,
    search,
    autoRefresh,
    progress,
    fetchServices,
    handleAction,
    handleShowLogs,
    handleCloseLogs,
    setStatusFilter,
    setSearch,
    setAutoRefresh,
    setProgress,
    showLogs,
    selectedService,
    setSelectedService,
    clearSelectedService,
  } = useServiceStore();

  const navigate = useNavigate();

  const { loading: initialLoading, retry } = useAsyncResource(
    async () => fetchServices(),
    [fetchServices]
  );

  useEffect(() => {
    let interval: ReturnType<typeof setInterval> | undefined;
    let progressInterval: ReturnType<typeof setInterval> | undefined;
    if (autoRefresh) {
      interval = setInterval(fetchServices, 5000);
      let percentage = 0;
      progressInterval = setInterval(() => {
        percentage = (percentage + 20) % 100;
        setProgress(percentage);
      }, 1000);
    }
    return () => {
      if (interval) clearInterval(interval);
      if (progressInterval) clearInterval(progressInterval);
      setProgress(0);
    };
  }, [autoRefresh, fetchServices, setProgress]);

  const filteredServices = useMemo(() => {
    const query = search.trim().toLowerCase();
    return services.filter(
      service =>
        (!statusFilter || service.status === statusFilter) &&
        (!query ||
          service.displayName.toLowerCase().includes(query) ||
          service.name.toLowerCase().includes(query))
    );
  }, [services, statusFilter, search]);

  const openDetails = useCallback(
    (name: string) => {
      setSelectedService(name);
      navigate(`/services/details?name=${encodeURIComponent(name)}`);
    },
    [navigate, setSelectedService]
  );

  const columns = useMemo<ColumnsType<ServiceInfo>>(
    () => [
      {
        title: "Имя",
        key: "name",
        render: (_value, record) => (
          <Button
            type="link"
            className="p-0! font-medium"
            onClick={() => openDetails(record.name)}
            aria-label={`Открыть сервис ${record.displayName || record.name}`}
          >
            {record.displayName || record.name}
          </Button>
        ),
      },
      {
        title: "Описание",
        dataIndex: "description",
        key: "description",
      },
      {
        title: "Статус",
        key: "status",
        render: (_value, record) => <StatusBadge status={record.status} />,
      },
      {
        title: "Время старта",
        key: "startTime",
        render: (_value, record) => formatDate(record.startTime),
      },
      {
        title: "Последняя активность",
        key: "lastActivity",
        render: (_value, record) => formatDate(record.lastActivity),
      },
      {
        title: "Включен",
        key: "isEnabled",
        render: (_value, record) => (
          <Tooltip
            title={record.isEnabled ? "Отключить сервис" : "Включить сервис"}
          >
            <Switch
              checked={record.isEnabled}
              onChange={() => handleAction(record.name, "toggle")}
              disabled={actionLoading === `${record.name}toggle`}
              aria-label={`${record.isEnabled ? "Отключить" : "Включить"} сервис ${record.name}`}
            />
          </Tooltip>
        ),
      },
      {
        title: "Действия",
        key: "actions",
        render: (_value, record) => (
          <Space>
            <Tooltip title="Старт">
              <Button
                size="small"
                type="primary"
                ghost
                disabled={actionLoading === `${record.name}start`}
                onClick={() => handleAction(record.name, "start")}
                aria-label={`Запустить сервис ${record.name}`}
              >
                <FontAwesomeIcon icon={faPlay} aria-hidden="true" />
              </Button>
            </Tooltip>
            <Tooltip title="Стоп">
              <Button
                size="small"
                danger
                ghost
                disabled={actionLoading === `${record.name}stop`}
                onClick={() => handleAction(record.name, "stop")}
                aria-label={`Остановить сервис ${record.name}`}
              >
                <FontAwesomeIcon icon={faStop} aria-hidden="true" />
              </Button>
            </Tooltip>
            <Tooltip title="Рестарт">
              <Button
                size="small"
                disabled={actionLoading === `${record.name}restart`}
                onClick={() => handleAction(record.name, "restart")}
                className="border-amber-400! text-amber-500!"
                aria-label={`Перезапустить сервис ${record.name}`}
              >
                <FontAwesomeIcon icon={faRedo} aria-hidden="true" />
              </Button>
            </Tooltip>
          </Space>
        ),
      },
      {
        title: "Логи",
        key: "logs",
        render: (_value, record) => (
          <Button
            size="small"
            type="primary"
            ghost
            onClick={() => handleShowLogs(record.name)}
            aria-label={`Показать логи сервиса ${record.name}`}
          >
            <FontAwesomeIcon icon={faList} aria-hidden="true" />
          </Button>
        ),
      },
    ],
    [actionLoading, handleAction, handleShowLogs, openDetails]
  );

  return (
    <div className="relative px-0 py-4">
      <header className="mb-3 flex flex-wrap items-center justify-between gap-3">
        <h2 className="mb-0 flex items-center gap-2 text-xl font-semibold">
          <FontAwesomeIcon icon={faList} aria-hidden="true" /> Service Manager
        </h2>
        <Space wrap>
          <Button
            type={autoRefresh ? "primary" : "default"}
            onClick={() => setAutoRefresh(!autoRefresh)}
            title={
              autoRefresh
                ? "Автообновление включено"
                : "Включить автообновление"
            }
            className={autoRefresh ? "bg-green-500! border-green-500!" : ""}
            aria-pressed={autoRefresh}
          >
            <FontAwesomeIcon icon={faSyncAlt} spin={autoRefresh} aria-hidden />
            {autoRefresh ? " Автообновление" : " Вручную"}
          </Button>
          <Button
            type="primary"
            onClick={() => void fetchServices()}
            title="Обновить сейчас"
            aria-label="Обновить список сервисов"
          >
            <FontAwesomeIcon icon={faRefresh} aria-hidden="true" /> Обновить
          </Button>
        </Space>
      </header>

      <div className="mb-3 flex flex-wrap items-center gap-3">
        <Input
          prefix={<FontAwesomeIcon icon={faSearch} aria-hidden="true" />}
          placeholder="Поиск по имени..."
          value={search}
          onChange={event => setSearch(event.target.value)}
          className="max-w-[300px]"
          allowClear
          aria-label="Поиск сервисов по имени"
        />
        <div
          className="flex flex-wrap gap-1"
          role="group"
          aria-label="Фильтр по статусу"
        >
          <Button
            size="small"
            type={statusFilter === "" ? "primary" : "default"}
            onClick={() => setStatusFilter("")}
            aria-pressed={statusFilter === ""}
          >
            Все
          </Button>
          {statusOrder.map(status => (
            <Button
              key={status}
              size="small"
              type={statusFilter === status ? "primary" : "default"}
              onClick={() => setStatusFilter(status)}
              className="min-w-[90px] normal-case"
              aria-pressed={statusFilter === status}
            >
              {status}
            </Button>
          ))}
        </div>
      </div>

      {error && (
        <div className="mb-3">
          <StateBlock.Error
            title="Ошибка загрузки сервисов"
            subTitle={error}
            extra={
              <Space>
                <Button onClick={retry}>Повторить</Button>
                <Button type="primary" onClick={() => void fetchServices()}>
                  Обновить
                </Button>
              </Space>
            }
          />
        </div>
      )}

      {autoRefresh && (
        <Progress
          percent={progress}
          showInfo={false}
          strokeWidth={3}
          className="mb-2"
        />
      )}

      <div className="max-h-[70vh] overflow-y-auto">
        <DataTable<ServiceInfo>
          columns={columns}
          dataSource={filteredServices}
          rowKey="name"
          size="small"
          bordered
          pagination={false}
          loading={loading || initialLoading}
          emptyText={
            search || statusFilter
              ? "Нет сервисов, подходящих под фильтр"
              : "Список сервисов пуст"
          }
          aria-label="Список сервисов"
        />
      </div>

      <Drawer
        open={!!selectedService}
        onClose={clearSelectedService}
        placement="right"
        maskClosable={false}
        width={600}
        styles={{ body: { padding: 0 } }}
      >
        {selectedService && <ServiceDetails onClose={clearSelectedService} />}
      </Drawer>
      <Drawer
        open={showLogs}
        onClose={handleCloseLogs}
        placement="right"
        maskClosable={false}
        width={500}
        styles={{ body: { padding: 0 } }}
      >
        <LogViewer
          logs={logs}
          loading={logsLoading}
          onClose={handleCloseLogs}
          serviceName={logsService || undefined}
        />
      </Drawer>
    </div>
  );
}

export default ServerViewerUI;
