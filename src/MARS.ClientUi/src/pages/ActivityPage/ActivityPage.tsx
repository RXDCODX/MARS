import { ReloadOutlined } from "@ant-design/icons";
import { Button, Card, Input, Select, Space } from "antd";
import { useCallback, useMemo, useState } from "react";
import { Link } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { activityApi } from "@/shared/api/activity";
import { dashboardApi } from "@/shared/api/dashboard";
import { useAsyncResource, useCachedResource } from "@/shared/hooks";

import ActivityTable from "@/pages/WelcomePage/components/ActivityTable";
import { grafanaLogsUrl } from "@/pages/WelcomePage/grafanaLinks";

const HOURS_OPTIONS = [
  { value: 1, label: "1 час" },
  { value: 6, label: "6 часов" },
  { value: 24, label: "24 часа" },
  { value: 168, label: "7 дней" },
];

const CATEGORY_OPTIONS = [
  { value: "all", label: "Все категории" },
  { value: "chat", label: "Чат" },
  { value: "command", label: "Команды" },
  { value: "reward", label: "Награды" },
  { value: "waifu", label: "Вайфу" },
  { value: "scoreboard", label: "Табло" },
  { value: "media", label: "Медиа" },
  { value: "sound-request", label: "Звук" },
  { value: "discord-tts-relay", label: "Discord TTS" },
];

const OUTCOME_OPTIONS = [
  { value: "all", label: "Все исходы" },
  { value: "accepted", label: "Принято" },
  { value: "succeeded", label: "Успешно" },
  { value: "rejected", label: "Отказ" },
  { value: "failed", label: "Ошибка" },
  { value: "cancelled", label: "Отменено" },
];

const ActivityPage = () => {
  const [hours, setHours] = useState(24);
  const [service, setService] = useState("all");
  const [category, setCategory] = useState("all");
  const [outcome, setOutcome] = useState("all");
  const [search, setSearch] = useState("");

  const overview = useCachedResource(
    "activity-service-options",
    signal => dashboardApi.overview(signal),
    { pollMs: 60_000 }
  );

  const serviceOptions = useMemo(
    () => [
      { value: "all", label: "Все сервисы" },
      ...(overview.data?.services ?? []).map(item => ({
        value: item.name,
        label: item.displayName || item.name,
      })),
    ],
    [overview.data]
  );

  const fetchActivities = useCallback(
    (signal: AbortSignal) =>
      activityApi.list(
        {
          hours,
          service: service === "all" ? undefined : service,
          category: category === "all" ? undefined : category,
          outcome: outcome === "all" ? undefined : outcome,
          search: search.trim() || undefined,
          limit: 200,
        },
        signal
      ),
    [hours, service, category, outcome, search]
  );

  const { data, loading, error, retry } = useAsyncResource(fetchActivities, [
    hours,
    service,
    category,
    outcome,
    search,
  ]);

  return (
    <div
      className="mx-auto max-w-[1500px] px-6 py-8"
      data-testid="page-activity"
    >
      <header className="mb-6 flex flex-wrap items-start justify-between gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
            Бизнес-активности
          </h1>
          <p className="m-0 text-sm text-[var(--site-text-secondary)]">
            Действия сервисов за выбранный период.
          </p>
        </div>
        <Space wrap size="small">
          <a
            className="text-sm text-[var(--site-text-secondary)] hover:text-[var(--site-text-primary)]"
            href={grafanaLogsUrl()}
            target="_blank"
            rel="noopener noreferrer"
          >
            Открыть в Grafana
          </a>
          <Link
            className="text-sm text-[var(--site-text-secondary)] hover:text-[var(--site-text-primary)]"
            to="/"
          >
            На главную
          </Link>
        </Space>
      </header>

      <Card size="small" className="mb-4">
        <Space wrap>
          <Select
            value={hours}
            onChange={setHours}
            options={HOURS_OPTIONS}
            style={{ width: 120 }}
            aria-label="Период"
          />
          <Select
            value={service}
            onChange={setService}
            options={serviceOptions}
            style={{ width: 190 }}
            showSearch
            optionFilterProp="label"
            aria-label="Сервис"
          />
          <Select
            value={category}
            onChange={setCategory}
            options={CATEGORY_OPTIONS}
            style={{ width: 190 }}
            aria-label="Категория"
          />
          <Select
            value={outcome}
            onChange={setOutcome}
            options={OUTCOME_OPTIONS}
            style={{ width: 160 }}
            aria-label="Исход"
          />
          <Input.Search
            allowClear
            placeholder="Поиск по тексту"
            style={{ width: 240 }}
            onSearch={value => setSearch(value)}
            aria-label="Поиск по тексту"
          />
          <Button icon={<ReloadOutlined />} onClick={retry}>
            Обновить
          </Button>
        </Space>
      </Card>

      {error ? (
        <StateBlock.Error
          title="Не удалось загрузить активности"
          subTitle={error.message}
          extra={<Button onClick={retry}>Повторить</Button>}
        />
      ) : (
        <ActivityTable
          items={data ?? []}
          loading={loading && !data}
          pageSize={20}
          emptyText="За выбранный период активностей нет"
        />
      )}
    </div>
  );
};

export default ActivityPage;
