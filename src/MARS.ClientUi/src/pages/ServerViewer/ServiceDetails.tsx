import {
  Alert,
  Badge,
  Button,
  Card,
  Checkbox,
  Col,
  Input,
  Row,
  Select,
  Spin,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import axios from "axios";
import { memo, useCallback, useEffect, useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";

import { DataTable, StateBlock } from "@/components/ui";
import { useAsyncResource } from "@/shared/hooks";
import {
  readActionResult,
  readLogsList,
  type ServiceLog,
} from "@/shared/stores/serviceResponses";
import { useServiceStore } from "@/shared/stores/serviceStore";
import { messageOf } from "@/shared/types/OperationResult";

import { ErrorAlert } from "./ErrorAlert";

interface ServiceCommand {
  name: string;
  description: string;
}

type ServiceConfig = Record<string, object>;

interface ConfigRow {
  key: string;
  value: string;
}

const EMPTY_COMMANDS: ServiceCommand[] = [];
const EMPTY_CONFIG: ServiceConfig = {};

const configColumns: ColumnsType<ConfigRow> = [
  {
    title: "Параметр",
    dataIndex: "key",
    key: "key",
    render: text => (
      <span className="font-bold text-[color:var(--site-text-secondary)]">
        {text}:
      </span>
    ),
  },
  {
    title: "Значение",
    dataIndex: "value",
    key: "value",
    render: text => <span className="break-all">{text}</span>,
  },
];

const logLevelOptions = [
  { value: "all", label: "Все уровни" },
  { value: "debug", label: "Debug" },
  { value: "info", label: "Info" },
  { value: "warning", label: "Warning" },
  { value: "error", label: "Error" },
];

const statusBadgeColor = (status: string) => {
  switch (status) {
    case "Running": {
      return "green";
    }
    case "Error": {
      return "red";
    }
    case "Starting":
    case "Stopping": {
      return "gold";
    }
    default: {
      return "default";
    }
  }
};

const ServiceHeader = memo(
  ({
    title,
    status,
    isEnabled,
    onClose,
  }: {
    title: string;
    status: string;
    isEnabled: boolean;
    onClose: () => void;
  }) => (
    <header className="mb-4 flex flex-wrap items-start justify-between gap-3">
      <div>
        <h2 className="mb-1 text-xl font-semibold">{title}</h2>
        <div className="flex flex-wrap items-center gap-3">
          <Badge
            color={statusBadgeColor(status)}
            text={status}
            style={{ padding: "4px 12px", fontSize: 14 }}
          />
          <span>{isEnabled ? "Активен" : "Неактивен"}</span>
        </div>
      </div>
      <Button type="default" size="large" onClick={onClose}>
        ✕ Закрыть
      </Button>
    </header>
  )
);
ServiceHeader.displayName = "ServiceHeader";

const LogLine = memo(({ log }: { log: ServiceLog }) => (
  <div className="mb-1 border-b border-[color:var(--site-border-secondary)]/40 pb-2 last:border-none last:pb-0">
    {log.timestamp} [{log.level}] {log.message}
    {log.exception ? ` — ${log.exception}` : ""}
  </div>
));
LogLine.displayName = "LogLine";

const ServiceDetails: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const { selectedService, services, setSelectedService, fetchServices } =
    useServiceStore();
  const [searchParameters] = useSearchParams();
  const [execResult, setExecResult] = useState<string | null>(null);
  const [execLoading, setExecLoading] = useState<string | null>(null);
  const [toggleLoading, setToggleLoading] = useState(false);

  const [logs, setLogs] = useState<ServiceLog[]>([]);
  const [logsLoading, setLogsLoading] = useState(false);
  const [logsError, setLogsError] = useState<string | null>(null);
  const [logFilter, setLogFilter] = useState("");
  const [autoRefresh, setAutoRefresh] = useState(false);
  const [logLevel, setLogLevel] = useState<string>("all");

  useEffect(() => {
    const name = searchParameters.get("name");
    if (name && name !== selectedService) {
      setSelectedService(name);
    }
  }, [searchParameters, selectedService, setSelectedService]);

  useEffect(() => {
    if (services.length > 0) {
      return;
    }

    void fetchServices();
  }, [services.length, fetchServices]);

  const details = useAsyncResource(async () => {
    if (!selectedService) {
      return { commands: EMPTY_COMMANDS, config: EMPTY_CONFIG };
    }

    const [commandsResponse, configResponse] = await Promise.all([
      axios.get(`/api/ServiceManager/service/${selectedService}/commands`),
      axios.get(`/api/ServiceManager/service/${selectedService}/configuration`),
    ]);

    const rawCommands: unknown = commandsResponse.data;
    const commands = Array.isArray(rawCommands)
      ? (rawCommands as ServiceCommand[])
      : EMPTY_COMMANDS;

    const rawConfig: unknown = configResponse.data;
    const config =
      rawConfig && typeof rawConfig === "object" && !Array.isArray(rawConfig)
        ? (rawConfig as ServiceConfig)
        : EMPTY_CONFIG;

    return { commands, config };
  }, [selectedService]);

  const commands = details.data?.commands ?? EMPTY_COMMANDS;
  const config = details.data?.config ?? EMPTY_CONFIG;
  const loading = details.loading;
  const error = details.error?.message ?? undefined;

  const info =
    services.find(service => service.name === selectedService) ?? null;

  const handleExecute = useCallback(
    async (command: string) => {
      if (!selectedService) return;
      setExecLoading(command);
      setExecResult(null);
      try {
        const response = await axios.post(
          `/api/ServiceManager/service/${selectedService}/execute`,
          { command }
        );
        // Ответ — конверт `{ success, message, data }`, а не `true`. Сравнение
        // `res.data === true` не выполнялось никогда, и любая команда выглядела
        // невыполненной; хуже — отказ с кодом 200 проходил как ошибка,
        // показываемая пользователю вместо текста сервиса.
        const result = readActionResult(response.data);

        setExecResult(
          result.ok
            ? `Команда '${command}' выполнена успешно`
            : `Ошибка выполнения команды '${command}': ${result.message}`
        );
      } catch (executeError) {
        setExecResult(
          `Ошибка выполнения команды '${command}': ${messageOf(
            executeError,
            "сервис недоступен"
          )}`
        );
      } finally {
        setExecLoading(null);
      }
    },
    [selectedService]
  );

  const handleToggleService = useCallback(async () => {
    if (!selectedService || !info) return;
    setToggleLoading(true);
    try {
      const action = info.isEnabled ? "stop" : "start";
      const response = await axios.post(
        `/api/ServiceManager/service/${selectedService}/${action}`
      );
      // Отказ управления приходит кодом 200: без разбора тела страница писала
      // «сервис запущен» после неудачной попытки.
      const result = readActionResult(response.data);

      if (!result.ok) {
        setExecResult(
          `Ошибка ${info.isEnabled ? "остановки" : "запуска"} сервиса: ${result.message}`
        );

        return;
      }

      await fetchServices();
      setExecResult(
        `Сервис ${info.isEnabled ? "остановлен" : "запущен"} успешно`
      );
    } catch (toggleError) {
      setExecResult(
        `Ошибка ${info.isEnabled ? "остановки" : "запуска"} сервиса: ${messageOf(
          toggleError,
          "сервис недоступен"
        )}`
      );
    } finally {
      setToggleLoading(false);
    }
  }, [fetchServices, info, selectedService]);

  const fetchLogs = useCallback(async () => {
    if (!selectedService) return;
    setLogsLoading(true);
    setLogsError(null);
    try {
      const parameters = new URLSearchParams();
      if (logLevel !== "all") {
        parameters.append("level", logLevel);
        parameters.append("hours", "24");
      }
      const response = await axios.get(
        `/api/ServiceManager/service/${selectedService}/logs?${parameters}`
      );
      // Конверт `{ success, message, data }` разбирается тем же помощником, что и
      // в сторе сервисов: `Array.isArray(res.data)` всегда был `false`, и журнал
      // выглядел пустым без единой ошибки.
      const result = readLogsList(response.data);

      if (!result.ok) {
        setLogsError(result.message);

        return;
      }

      setLogs(result.logs);
    } catch (logsRequestError) {
      setLogsError(messageOf(logsRequestError, "Ошибка загрузки логов"));
    } finally {
      setLogsLoading(false);
    }
  }, [logLevel, selectedService]);

  useEffect(() => {
    if (!autoRefresh || !selectedService) return;
    const interval = setInterval(fetchLogs, 5000);
    return () => clearInterval(interval);
  }, [autoRefresh, selectedService, fetchLogs]);

  useEffect(() => {
    if (selectedService) {
      void fetchLogs();
    }
  }, [selectedService, logLevel, fetchLogs]);

  const configData = useMemo<ConfigRow[]>(
    () =>
      Object.entries(config).map(([key, value]) => ({
        key,
        value: String(value),
      })),
    [config]
  );

  const commandColumns = useMemo<ColumnsType<ServiceCommand>>(
    () => [
      {
        title: "Команда",
        dataIndex: "name",
        key: "name",
        render: text => (
          <code className="rounded bg-[color:var(--site-bg-tertiary)] px-2 py-0.5">
            {text}
          </code>
        ),
      },
      { title: "Описание", dataIndex: "description", key: "description" },
      {
        title: "Действие",
        key: "action",
        render: (_value, record) => (
          <Button
            size="small"
            type="primary"
            onClick={() => handleExecute(record.name)}
            disabled={execLoading === record.name}
            aria-label={`Выполнить команду ${record.name}`}
          >
            {execLoading === record.name ? (
              <Spin size="small" />
            ) : (
              "▶ Выполнить"
            )}
          </Button>
        ),
      },
    ],
    [execLoading, handleExecute]
  );

  const filteredLogs = useMemo(() => {
    const query = logFilter.trim().toLowerCase();
    if (!query) return logs;
    return logs.filter(log =>
      [log.timestamp, log.level, log.message, log.exception ?? ""]
        .join(" ")
        .toLowerCase()
        .includes(query)
    );
  }, [logs, logFilter]);

  if (!selectedService) {
    return (
      <div className="flex h-full items-center justify-center p-4">
        <StateBlock.Loading message="Загрузка информации о сервисе..." />
      </div>
    );
  }

  if (loading) {
    return (
      <div
        className="flex h-full flex-col items-center justify-center gap-2 p-4"
        aria-busy="true"
      >
        <StateBlock.Loading message="Загрузка деталей сервиса..." />
        <p className="text-[color:var(--site-text-secondary)]">
          Сервис: {selectedService}
        </p>
      </div>
    );
  }

  if (error) {
    return (
      <div className="flex h-full items-center justify-center p-4">
        <StateBlock.Error
          title="Ошибка загрузки"
          subTitle={error}
          extra={
            <div className="flex justify-end gap-2">
              <Button onClick={details.retry}>Повторить</Button>
              <Button danger ghost onClick={onClose}>
                Закрыть
              </Button>
            </div>
          }
          className="max-w-[600px]"
        />
      </div>
    );
  }

  if (!info) {
    return (
      <div className="flex h-full items-center justify-center p-4">
        <StateBlock.Empty
          description={
            <>
              Сервис "{selectedService}" не найден в списке доступных сервисов.
              <br />
              Доступные сервисы:{" "}
              <span className="text-[color:var(--site-text-secondary)]">
                {services.map(service => service.name).join(", ") || "нет"}
              </span>
            </>
          }
          className="max-w-[600px]"
        >
          <Button type="default" onClick={onClose}>
            Закрыть
          </Button>
        </StateBlock.Empty>
      </div>
    );
  }

  return (
    <div className="h-full p-4">
      <ServiceHeader
        title={info.displayName || info.name}
        status={info.status}
        isEnabled={info.isEnabled}
        onClose={onClose}
      />

      <Row gutter={[16, 16]} className="mb-4">
        <Col md={16}>
          <Card title="Информация о сервисе" className="h-full">
            <p className="mb-4 text-[color:var(--site-text-secondary)]">
              {info.description}
            </p>

            <Row gutter={[16, 16]}>
              <Col md={12}>
                <div className="mb-3">
                  <strong>Время старта:</strong>
                  <div className="text-[color:var(--site-text-secondary)]">
                    {info.startTime
                      ? new Date(info.startTime).toLocaleString()
                      : "-"}
                  </div>
                </div>
              </Col>
              <Col md={12}>
                <div className="mb-3">
                  <strong>Последняя активность:</strong>
                  <div className="text-[color:var(--site-text-secondary)]">
                    {info.lastActivity
                      ? new Date(info.lastActivity).toLocaleString()
                      : "-"}
                  </div>
                </div>
              </Col>
            </Row>

            <div className="mt-4">
              <Button
                type="primary"
                size="large"
                onClick={handleToggleService}
                disabled={toggleLoading}
                className={
                  info.isEnabled
                    ? "mr-3 border-amber-400! bg-amber-400!"
                    : "mr-3 border-green-500! bg-green-500!"
                }
              >
                {toggleLoading ? (
                  <>
                    <Spin size="small" className="mr-2" />
                    Обработка...
                  </>
                ) : info.isEnabled ? (
                  "⏹ Остановить сервис"
                ) : (
                  "▶ Запустить сервис"
                )}
              </Button>
            </div>
          </Card>
        </Col>

        <Col md={8}>
          <Card title="Конфигурация" className="h-full">
            <div className="max-h-[400px] overflow-y-auto">
              <DataTable<ConfigRow>
                columns={configColumns}
                dataSource={configData}
                rowKey="key"
                size="small"
                pagination={false}
                emptyText="Нет данных конфигурации"
                aria-label="Конфигурация сервиса"
              />
            </div>
          </Card>
        </Col>
      </Row>

      <Card title="Доступные команды" className="mb-4">
        <div className="max-h-[300px] overflow-y-auto">
          <DataTable<ServiceCommand>
            columns={commandColumns}
            dataSource={commands}
            rowKey="name"
            pagination={false}
            emptyText="Нет доступных команд"
            aria-label="Доступные команды сервиса"
          />
        </div>
      </Card>

      <Card
        title={
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span>📋 Логи сервиса</span>
            <div className="flex flex-wrap items-center gap-2">
              <Select
                size="small"
                value={logLevel}
                onChange={value => setLogLevel(value)}
                options={logLevelOptions}
                className="w-[120px]"
                aria-label="Уровень логов"
              />
              <Checkbox
                checked={autoRefresh}
                onChange={event => setAutoRefresh(event.target.checked)}
              >
                Автообновление
              </Checkbox>
              <Button
                size="small"
                type="primary"
                ghost
                onClick={() => void fetchLogs()}
                disabled={logsLoading}
                aria-label="Обновить логи"
              >
                {logsLoading ? <Spin size="small" /> : "🔄 Обновить"}
              </Button>
            </div>
          </div>
        }
      >
        <div className="mb-3">
          <Input
            placeholder="🔍 Фильтр логов..."
            value={logFilter}
            onChange={event => setLogFilter(event.target.value)}
            size="small"
            allowClear
            aria-label="Фильтр логов"
          />
        </div>

        <div className="max-h-[400px] overflow-y-auto rounded-md border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-primary)] p-4 font-mono text-sm">
          {logsError ? (
            <ErrorAlert
              kind="error"
              message="Ошибка загрузки логов"
              description={logsError}
            />
          ) : logsLoading ? (
            <StateBlock.Loading message="Загрузка логов..." />
          ) : filteredLogs.length > 0 ? (
            <div>
              {filteredLogs.map((log, index) => (
                <LogLine key={`${log.timestamp}-${index}`} log={log} />
              ))}
              <div className="mt-2 text-[color:var(--site-text-secondary)]">
                Показано {filteredLogs.length} из {logs.length} записей
                {logFilter && ` (отфильтровано по "${logFilter}")`}
              </div>
            </div>
          ) : (
            <StateBlock.Empty
              description={
                logFilter
                  ? "Нет логов, соответствующих фильтру"
                  : "Нет доступных логов"
              }
            />
          )}
        </div>
      </Card>

      {execResult && (
        <Alert
          type="info"
          message={execResult}
          closable
          onClose={() => setExecResult(null)}
          className="mt-3"
        />
      )}
    </div>
  );
};

export default ServiceDetails;
