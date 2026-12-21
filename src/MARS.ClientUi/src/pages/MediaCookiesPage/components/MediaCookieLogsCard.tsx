import type { TableProps } from "antd";
import { RefreshCw } from "lucide-react";
import {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from "react";

import {
  Alert,
  Badge,
  Button,
  Card,
  DataTable,
  StateBlock,
} from "@/components/ui";
import type {
  CookieEventDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import {
  formatDurationMs,
  formatLogTime,
  LOG_PROVIDER_OPTIONS,
  LOG_SOURCE_OPTIONS,
  logLevelColor,
  logLevelLabel,
  logSourceLabel,
  providerLabel,
} from "../userscriptUi";

export const LOGS_LIMIT = 200;
export const LOGS_REFRESH_INTERVAL_MS = 15_000;

const LOG_COLUMNS: TableProps<CookieEventDto>["columns"] = [
  {
    title: "Время",
    dataIndex: "occurredAtUtc",
    key: "occurredAtUtc",
    width: 170,
    render: value => (
      <time dateTime={String(value)}>{formatLogTime(value)}</time>
    ),
  },
  {
    title: "Провайдер",
    dataIndex: "provider",
    key: "provider",
    width: 130,
    render: value => providerLabel(value),
  },
  {
    title: "Источник",
    dataIndex: "source",
    key: "source",
    width: 140,
    render: value => logSourceLabel(value),
  },
  {
    title: "Действие",
    dataIndex: "action",
    key: "action",
    width: 140,
    render: value => String(value ?? "—"),
  },
  {
    title: "Результат",
    dataIndex: "outcome",
    key: "outcome",
    width: 140,
    render: value => String(value ?? "—"),
  },
  {
    title: "Уровень",
    dataIndex: "level",
    key: "level",
    width: 140,
    render: value => (
      <Badge color={logLevelColor(String(value ?? ""))}>
        {logLevelLabel(String(value ?? ""))}
      </Badge>
    ),
  },
  {
    title: "Сообщение",
    dataIndex: "message",
    key: "message",
    width: 300,
    render: value => (
      <span className="whitespace-pre-wrap break-words">
        {String(value ?? "—")}
      </span>
    ),
  },
  {
    title: "Длительность",
    dataIndex: "durationMs",
    key: "durationMs",
    width: 110,
    render: value => formatDurationMs(value),
  },
  {
    title: "Ревизия",
    dataIndex: "revision",
    key: "revision",
    width: 90,
    render: value =>
      value === null || value === undefined ? "—" : `#${String(value)}`,
  },
];

const sortLogsNewestFirst = (logs: CookieEventDto[]): CookieEventDto[] =>
  logs.toSorted((left, right) => {
    const leftTime = Date.parse(left.occurredAtUtc);
    const rightTime = Date.parse(right.occurredAtUtc);
    const safeLeft = Number.isNaN(leftTime) ? 0 : leftTime;
    const safeRight = Number.isNaN(rightTime) ? 0 : rightTime;

    return safeRight - safeLeft || right.id - left.id;
  });

interface MediaCookieLogsCardProperties {
  api: YouTubeCookiesApi;
}

const MediaCookieLogsCard = ({ api }: MediaCookieLogsCardProperties) => {
  const headingId = useId();
  const providerFieldId = useId();
  const sourceFieldId = useId();
  const [provider, setProvider] = useState("");
  const [source, setSource] = useState("");
  const [logs, setLogs] = useState<CookieEventDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error>();
  const [refreshKey, setRefreshKey] = useState(0);
  const [visible, setVisible] = useState(
    () =>
      typeof document === "undefined" || document.visibilityState !== "hidden"
  );
  const abortReference = useRef<AbortController>();
  const requestIdReference = useRef(0);

  useEffect(() => {
    const handleVisibilityChange = () => {
      setVisible(document.visibilityState !== "hidden");
    };

    handleVisibilityChange();
    document.addEventListener("visibilitychange", handleVisibilityChange);

    return () => {
      document.removeEventListener("visibilitychange", handleVisibilityChange);
    };
  }, []);

  const loadLogs = useCallback(
    async (options: { background?: boolean } = {}) => {
      abortReference.current?.abort();
      const controller = new AbortController();
      abortReference.current = controller;
      const requestId = ++requestIdReference.current;

      if (!options.background) {
        setLoading(true);
      }

      try {
        const envelope = await api.getLogs({
          provider: provider || undefined,
          source: source || undefined,
          limit: LOGS_LIMIT,
          signal: controller.signal,
        });

        if (
          controller.signal.aborted ||
          requestId !== requestIdReference.current
        ) {
          return;
        }

        if (!envelope.success || !Array.isArray(envelope.result)) {
          throw new Error(
            envelope.errorMessage?.trim() || "Сервис не вернул логи cookies."
          );
        }

        setLogs(envelope.result);
        setError(undefined);
      } catch (error_) {
        if (
          controller.signal.aborted ||
          requestId !== requestIdReference.current
        ) {
          return;
        }

        setError(error_ instanceof Error ? error_ : new Error(String(error_)));
      } finally {
        if (
          requestId === requestIdReference.current &&
          !controller.signal.aborted
        ) {
          setLoading(false);
        }
      }
    },
    [api, provider, source]
  );

  // Старые строки не должны выглядеть под новым фильтром, если запрос упадёт.
  useEffect(() => {
    setLogs([]);
    setError(undefined);
  }, [provider, source]);

  useEffect(() => {
    void loadLogs();

    return () => {
      requestIdReference.current += 1;
      abortReference.current?.abort();
    };
  }, [loadLogs, refreshKey]);

  useEffect(() => {
    if (!visible) {
      return;
    }

    const timer = setInterval(() => {
      void loadLogs({ background: true });
    }, LOGS_REFRESH_INTERVAL_MS);

    return () => clearInterval(timer);
  }, [loadLogs, visible]);

  const sortedLogs = useMemo(() => sortLogsNewestFirst(logs), [logs]);
  const refreshLogs = useCallback(() => {
    setRefreshKey(value => value + 1);
  }, []);

  return (
    <Card
      role="region"
      aria-labelledby={headingId}
      aria-busy={loading}
      data-testid="media-cookie-logs"
    >
      <section className="flex flex-col gap-4">
        <header className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 id={headingId} className="m-0 text-[17px] font-semibold">
              Логи cookies
            </h2>
            <p className="mt-1 mb-0 max-w-[820px] text-xs leading-relaxed text-[var(--site-text-secondary)]">
              Последние {LOGS_LIMIT} событий работы с cookies, новые сверху.
              Автообновление раз в 15 секунд, пока вкладка активна. Значения
              cookies в логи не попадают.
            </p>
          </div>
          <Button
            size="sm"
            loading={loading}
            onClick={refreshLogs}
            aria-label="Обновить логи cookies"
            icon={
              loading ? undefined : <RefreshCw size={14} aria-hidden="true" />
            }
          >
            Обновить
          </Button>
        </header>

        <div className="flex flex-wrap items-end gap-3">
          <div className="flex flex-col gap-1">
            <label
              htmlFor={providerFieldId}
              className="text-xs font-medium text-[var(--site-text-primary)]"
            >
              Провайдер
            </label>
            <select
              id={providerFieldId}
              value={provider}
              onChange={event => setProvider(event.currentTarget.value)}
              className="min-h-8 cursor-pointer rounded-md border border-[var(--site-border-secondary)] bg-[var(--site-bg-card)] px-2.5 py-1.5 text-sm text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)]"
            >
              {LOG_PROVIDER_OPTIONS.map(option => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </div>
          <div className="flex flex-col gap-1">
            <label
              htmlFor={sourceFieldId}
              className="text-xs font-medium text-[var(--site-text-primary)]"
            >
              Источник
            </label>
            <select
              id={sourceFieldId}
              value={source}
              onChange={event => setSource(event.currentTarget.value)}
              className="min-h-8 cursor-pointer rounded-md border border-[var(--site-border-secondary)] bg-[var(--site-bg-card)] px-2.5 py-1.5 text-sm text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)]"
            >
              {LOG_SOURCE_OPTIONS.map(option => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </div>
        </div>

        {loading && logs.length === 0 ? (
          <StateBlock.Loading description="Загрузка логов cookies..." />
        ) : error && logs.length === 0 ? (
          <StateBlock.Error
            title="Не удалось загрузить логи cookies"
            subTitle={messageOf(error, "Неизвестная ошибка")}
            extra={<Button onClick={refreshLogs}>Повторить</Button>}
          />
        ) : sortedLogs.length === 0 ? (
          <StateBlock.Empty description="Логов cookies пока нет." />
        ) : (
          <>
            {error && (
              <Alert
                variant="warning"
                showIcon
                role="alert"
                title="Не удалось обновить логи cookies"
                description={messageOf(error, "Неизвестная ошибка")}
                action={
                  <Button size="sm" onClick={refreshLogs}>
                    Повторить
                  </Button>
                }
              />
            )}
            <div
              className="overflow-x-auto"
              data-testid="media-cookie-logs-table"
            >
              <DataTable<CookieEventDto>
                columns={LOG_COLUMNS}
                dataSource={sortedLogs}
                rowKey="id"
                pagination={false}
                size="small"
                scroll={{ x: 1180 }}
              />
            </div>
          </>
        )}
      </section>
    </Card>
  );
};

export default MediaCookieLogsCard;
