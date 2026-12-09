import { Table, Tag, Typography } from "antd";
import type { ColumnsType } from "antd/es/table";

import type { BusinessActivity } from "@/shared/api/activity";

const CATEGORY_LABELS: Record<string, string> = {
  chat: "Чат",
  command: "Команды",
  reward: "Награды",
  waifu: "Вайфу",
  scoreboard: "Табло",
  media: "Медиа",
  "sound-request": "Звук",
  "discord-tts-relay": "Discord TTS",
};

const ACTION_LABELS: Record<string, string> = {
  "message-sent": "Сообщение отправлено",
  "command-requested": "Запрос команды",
  "command-failed": "Ошибка команды",
  "waifu-rolled": "Ролл вайфу",
  "scoreboard-updated": "Табло обновлено",
  "voice-connected": "Голос подключён",
  "playback-failed": "Ошибка воспроизведения",
  "relay-enabled": "Релей включён",
  "relay-disabled": "Релей выключен",
};

const levelColor = (level: string): string => {
  switch (level.toLowerCase()) {
    case "error":
    case "fatal": {
      return "red";
    }
    case "warning": {
      return "orange";
    }
    case "debug": {
      return "default";
    }
    default: {
      return "blue";
    }
  }
};

const columns: ColumnsType<BusinessActivity> = [
  {
    title: "Время",
    dataIndex: "occurredAtUtc",
    key: "time",
    width: 170,
    render: (value: string) => new Date(value).toLocaleString(),
  },
  {
    title: "Уровень",
    dataIndex: "level",
    key: "level",
    width: 120,
    render: (level: string) => <Tag color={levelColor(level)}>{level}</Tag>,
  },
  {
    title: "Сервис",
    dataIndex: "service",
    key: "service",
    width: 140,
  },
  {
    title: "Категория",
    dataIndex: "category",
    key: "category",
    width: 140,
    render: (value?: string | null) =>
      value ? (CATEGORY_LABELS[value] ?? value) : "—",
  },
  {
    title: "Действие",
    dataIndex: "activityType",
    key: "action",
    width: 180,
    render: (value?: string | null) =>
      value ? (ACTION_LABELS[value] ?? value) : "—",
  },
  {
    title: "Автор",
    dataIndex: "actorDisplayName",
    key: "actor",
    width: 140,
    render: (value?: string | null) => value ?? "система",
  },
  {
    title: "Сообщение",
    dataIndex: "message",
    key: "message",
    render: (value: string) => (
      <Typography.Paragraph
        className="m-0"
        ellipsis={{ rows: 3, expandable: true, symbol: "ещё" }}
      >
        {value}
      </Typography.Paragraph>
    ),
  },
  {
    title: "",
    key: "details",
    width: 110,
    render: (_: unknown, record: BusinessActivity) => {
      const raw = record.rawMessage ?? record.message;
      return (
        <details>
          <summary className="cursor-pointer text-xs">Сырой лог</summary>
          <pre className="mt-1 max-h-48 max-w-[420px] overflow-auto text-[11px] whitespace-pre-wrap">
            {raw}
          </pre>
        </details>
      );
    },
  },
];

export interface ActivityTableProperties {
  items: BusinessActivity[];
  loading?: boolean;
  pageSize?: number;
  emptyText?: string;
}

/** Таблица бизнес-активностей; сырой лог всегда спрятан за спойлером. */
const ActivityTable = ({
  items,
  loading = false,
  pageSize = 20,
  emptyText = "За выбранный период активностей нет",
}: ActivityTableProperties) => (
  <Table<BusinessActivity>
    size="small"
    rowKey={(record, index) =>
      `${record.occurredAtUtc}-${record.service}-${index ?? 0}`
    }
    dataSource={items}
    columns={columns}
    loading={loading}
    scroll={{ x: 1100 }}
    locale={{ emptyText }}
    pagination={
      pageSize > 0
        ? { pageSize, hideOnSinglePage: true, showSizeChanger: false }
        : false
    }
  />
);

export default ActivityTable;
