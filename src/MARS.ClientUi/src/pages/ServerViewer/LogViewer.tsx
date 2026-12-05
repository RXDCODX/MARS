import { Button, Input, Select, Space } from "antd";
import { motion } from "framer-motion";
import { memo, useCallback, useEffect, useMemo, useRef, useState } from "react";

import { StateBlock } from "@/components/ui";

export interface LogEntry {
  timestamp: string;
  level: string;
  message: string;
  exception?: string;
}

export interface LogViewerProperties {
  logs: LogEntry[];
  loading: boolean;
  onClose: () => void;
  serviceName?: string;
}

const levelOptions = [
  { value: "", label: "Все" },
  { value: "Error", label: "Error" },
  { value: "Warning", label: "Warning" },
  { value: "Info", label: "Info" },
];

const levelColor = (level: string) => {
  switch (level) {
    case "Error": {
      return "text-red-600 dark:text-red-400";
    }
    case "Warning": {
      return "text-amber-600 dark:text-amber-400";
    }
    default: {
      return "text-emerald-700 dark:text-emerald-400";
    }
  }
};

const LogRow = memo(({ entry }: { entry: LogEntry }) => (
  <motion.div
    initial={{ opacity: 0, x: 30 }}
    animate={{ opacity: 1, x: 0 }}
    transition={{ duration: 0.2 }}
    className="mb-2 break-words text-[13px] leading-relaxed"
  >
    <span className={levelColor(entry.level)}>
      [{new Date(entry.timestamp).toLocaleTimeString()}] {entry.level}:
    </span>{" "}
    <span>{entry.message}</span>
    {entry.exception && (
      <div className="mt-0.5 text-red-700 dark:text-red-300">
        Exception: {entry.exception}
      </div>
    )}
  </motion.div>
));
LogRow.displayName = "LogRow";

const LogViewer: React.FC<LogViewerProperties> = ({
  logs,
  loading,
  onClose,
  serviceName,
}) => {
  const containerReference = useRef<HTMLDivElement>(null);
  const [autoScroll, setAutoScroll] = useState(true);
  const [search, setSearch] = useState("");
  const [level, setLevel] = useState("");

  useEffect(() => {
    if (autoScroll && containerReference.current) {
      containerReference.current.scrollTop =
        containerReference.current.scrollHeight;
    }
  }, [logs, autoScroll]);

  const scrollToTop = useCallback(() => {
    if (containerReference.current) containerReference.current.scrollTop = 0;
    setAutoScroll(false);
  }, []);

  const scrollToBottom = useCallback(() => {
    if (containerReference.current) {
      containerReference.current.scrollTop =
        containerReference.current.scrollHeight;
    }
    setAutoScroll(true);
  }, []);

  const handleScroll = useCallback(() => {
    const container = containerReference.current;
    if (!container) return;
    const { scrollTop, scrollHeight, clientHeight } = container;
    setAutoScroll(scrollHeight - scrollTop - clientHeight <= 50);
  }, []);

  const normalizedSearch = search.trim().toLowerCase();

  const filteredLogs = useMemo(
    () =>
      logs.filter(
        entry =>
          (!level || entry.level === level) &&
          (!normalizedSearch ||
            entry.message.toLowerCase().includes(normalizedSearch) ||
            (entry.exception?.toLowerCase().includes(normalizedSearch) ??
              false))
      ),
    [logs, level, normalizedSearch]
  );

  return (
    <section
      className="flex h-[600px] flex-col bg-[color:var(--site-bg-card)] font-mono text-sm text-[color:var(--site-text-primary)]"
      aria-label={`Логи сервиса ${serviceName ?? ""}`}
    >
      <header className="flex items-center justify-between gap-2 border-b border-[color:var(--site-border-primary)] p-2">
        <b className="truncate">Логи сервиса: {serviceName}</b>
        <Button size="small" onClick={onClose}>
          Закрыть
        </Button>
      </header>

      <div className="flex flex-wrap items-center gap-2 p-2">
        <Input
          size="small"
          placeholder="Поиск по сообщению или exception..."
          value={search}
          onChange={event => setSearch(event.target.value)}
          className="max-w-[220px]"
          allowClear
          aria-label="Поиск по логам"
        />
        <Select
          size="small"
          value={level}
          onChange={value => setLevel(value)}
          options={levelOptions}
          className="max-w-[120px] min-w-[110px]"
          aria-label="Уровень логов"
        />
      </div>

      <Space className="mx-2 mb-2" wrap>
        <Button size="small" onClick={scrollToTop}>
          В начало
        </Button>
        <Button size="small" onClick={scrollToBottom}>
          В конец
        </Button>
        <Button
          size="small"
          type={autoScroll ? "primary" : "default"}
          onClick={() => setAutoScroll(value => !value)}
          aria-pressed={autoScroll}
        >
          {autoScroll ? "Автоскролл" : "Без автоскролла"}
        </Button>
      </Space>

      <div
        ref={containerReference}
        onScroll={handleScroll}
        role="log"
        aria-live="polite"
        aria-relevant="additions"
        className="flex-1 overflow-y-auto p-3"
      >
        {loading ? (
          <StateBlock.Loading message="Загрузка логов..." />
        ) : filteredLogs.length === 0 ? (
          <StateBlock.Empty
            description={
              search || level
                ? "Нет логов, подходящих под фильтр"
                : "Нет доступных логов"
            }
          />
        ) : (
          filteredLogs.map((entry, index) => (
            <LogRow
              key={`${entry.timestamp}-${entry.level}-${index}`}
              entry={entry}
            />
          ))
        )}
      </div>
    </section>
  );
};

export default LogViewer;
