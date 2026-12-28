/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */

import type { ColumnsType } from "antd/es/table";
import { RefreshCw } from "lucide-react";

import { Alert, Badge, Button, Card, StateBlock, Table } from "@/components/ui";
import type { VoiceClipHistoryEntryDto } from "@/shared/api/manual/voiceClips";
import { messageOf } from "@/shared/types/OperationResult";

import type { UseVoiceClipsHistoryResult } from "../useVoiceClipsHistory";
import {
  formatDateTime,
  voiceClipSourceLabel,
  voiceClipStatusLabel,
} from "../voiceClipsUi";

interface VoiceClipsHistoryCardProperties {
  history: UseVoiceClipsHistoryResult;
}

type BadgeStatus = "processing" | "success" | "error" | "default";

function statusBadge(status: string): BadgeStatus {
  switch (status) {
    case "creating": {
      return "processing";
    }
    case "ready": {
      return "success";
    }
    case "failed": {
      return "error";
    }
    default: {
      return "default";
    }
  }
}

const linkClass =
  "font-medium text-[var(--site-text-accent)] underline underline-offset-2 hover:text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]";

const VoiceClipsHistoryCard: React.FC<VoiceClipsHistoryCardProperties> = ({
  history,
}) => {
  const {
    entries,
    loading,
    refreshing,
    error,
    pollError,
    pollTimedOut,
    refresh,
  } = history;

  const columns: ColumnsType<VoiceClipHistoryEntryDto> = [
    {
      title: "Время",
      dataIndex: "createdAtUtc",
      key: "createdAtUtc",
      width: 190,
      render: (value: string) => (
        <time dateTime={value} className="whitespace-nowrap">
          {formatDateTime(value)}
        </time>
      ),
    },
    {
      title: "Фраза",
      dataIndex: "phrase",
      key: "phrase",
      render: (value: string) => <span className="break-words">{value}</span>,
    },
    {
      title: "Источник",
      dataIndex: "source",
      key: "source",
      width: 110,
      render: (value: string) => voiceClipSourceLabel(value),
    },
    {
      title: "Статус",
      dataIndex: "status",
      key: "status",
      width: 190,
      render: (value: string, entry) => (
        <div className="flex flex-col gap-1">
          <Badge
            status={statusBadge(value)}
            text={voiceClipStatusLabel(value)}
          />
          {value === "failed" && entry.error && (
            <span
              role="note"
              className="text-xs leading-snug text-[var(--site-text-danger)]"
            >
              {entry.error}
            </span>
          )}
        </div>
      ),
    },
    {
      title: "Клип",
      key: "links",
      width: 190,
      render: (_, entry) => (
        <div className="flex flex-col gap-1">
          {entry.status === "ready" && entry.clipUrl && (
            <a
              href={entry.clipUrl}
              target="_blank"
              rel="noreferrer"
              className={linkClass}
            >
              Открыть клип
            </a>
          )}
          {entry.editUrl && (
            <a
              href={entry.editUrl}
              target="_blank"
              rel="noreferrer"
              className={linkClass}
            >
              Редактировать
            </a>
          )}
          {(entry.status !== "ready" || !entry.clipUrl) && !entry.editUrl && (
            <span className="text-[var(--site-text-secondary)]">—</span>
          )}
        </div>
      ),
    },
  ];

  return (
    <Card data-testid="voice-clips-history-card">
      <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="m-0 text-[17px] font-semibold">История клипов</h2>
          <p className="mt-2 mb-0 max-w-[720px] text-sm leading-relaxed text-[var(--site-text-secondary)]">
            Последние 50 клипов, новые сверху. Клипы Twitch захватывают примерно
            30 секунд до момента создания; точные границы определяет Twitch.
            Статус «Создаётся» обновляется автоматически.
          </p>
        </div>
        <Button
          type="default"
          size="sm"
          onClick={refresh}
          loading={refreshing || loading}
          disabled={refreshing || loading}
          icon={
            refreshing || loading ? undefined : (
              <RefreshCw size={14} aria-hidden="true" />
            )
          }
        >
          Обновить
        </Button>
      </div>

      {error && entries.length > 0 && (
        <Alert
          className="mb-4"
          variant="warning"
          showIcon
          role="alert"
          data-testid="voice-clips-history-refresh-error"
          title="Не удалось обновить историю клипов"
          description={messageOf(error, "Неизвестная ошибка")}
          action={
            <Button size="sm" onClick={refresh}>
              Повторить
            </Button>
          }
        />
      )}

      {pollError && (
        <Alert
          className="mb-4"
          variant="warning"
          showIcon
          role="status"
          data-testid="voice-clips-history-poll-error"
          title="Не удалось обновить статус клипа"
          description={pollError}
        />
      )}

      {pollTimedOut && (
        <Alert
          className="mb-4"
          variant="info"
          showIcon
          role="status"
          data-testid="voice-clips-history-poll-timeout"
          title="Статус некоторых клипов ещё не готов"
          description="Прошло больше двух минут. Нажмите «Обновить», чтобы проверить статус снова."
        />
      )}

      {loading && entries.length === 0 ? (
        <StateBlock.Loading description="Загрузка истории клипов..." />
      ) : error && entries.length === 0 ? (
        <StateBlock.Error
          title="Не удалось загрузить историю клипов"
          subTitle={messageOf(error, "Неизвестная ошибка")}
          extra={<Button onClick={refresh}>Повторить</Button>}
        />
      ) : entries.length === 0 ? (
        <StateBlock.Empty description="Клипов пока нет. Запустите прослушивание или создайте клип вручную." />
      ) : (
        <Table<VoiceClipHistoryEntryDto>
          rowKey="id"
          columns={columns}
          dataSource={entries}
          pagination={false}
          size="small"
          scroll={{ x: 760 }}
        />
      )}
    </Card>
  );
};

export default VoiceClipsHistoryCard;
