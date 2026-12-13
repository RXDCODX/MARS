import { Button, Input, Popconfirm, Segmented, Select, Tooltip } from "antd";
import { Power, PowerOff, RefreshCw, RotateCw, Search } from "lucide-react";
import type { ReactElement } from "react";

import type {
  RewardSort,
  RewardStatusFilter,
  RewardSummary,
} from "../rewardsState";
import styles from "../TwitchRewardsPage.module.scss";

export interface BulkProgress {
  done: number;
  total: number;
}

interface RewardsToolbarProperties {
  summary: RewardSummary;
  visibleCount: number;
  dirtyCount: number;
  query: string;
  status: RewardStatusFilter;
  sort: RewardSort;
  refreshing: boolean;
  syncing: boolean;
  bulk?: BulkProgress;
  isBusy: boolean;
  onQueryChange: (query: string) => void;
  onStatusChange: (status: RewardStatusFilter) => void;
  onSortChange: (sort: RewardSort) => void;
  onReload: () => void;
  onSync: () => void;
  onBulk: (shouldEnable: boolean) => void;
}

const statusOptions: Array<{ label: string; value: RewardStatusFilter }> = [
  { label: "Все", value: "all" },
  { label: "Включённые", value: "enabled" },
  { label: "Выключенные", value: "disabled" },
];

const sortOptions: Array<{ label: string; value: RewardSort }> = [
  { label: "Порядок Twitch", value: "source" },
  { label: "По названию", value: "title" },
  { label: "Сначала дорогие", value: "cost-desc" },
  { label: "Сначала дешёвые", value: "cost-asc" },
];

const bulkButton = (
  shouldEnable: boolean,
  count: number,
  isBusy: boolean,
  onBulk: (shouldEnable: boolean) => void
): ReactElement => {
  const done = shouldEnable ? "Включить все" : "Отключить все";

  return (
    <Popconfirm
      title={`${shouldEnable ? "Включить" : "Отключить"} ${count} наград?`}
      description={`Действие применится к текущей выборке из ${count} наград, затем синхронизируется с Twitch.`}
      okText={shouldEnable ? "Включить" : "Отключить"}
      cancelText="Отмена"
      okButtonProps={shouldEnable ? undefined : { danger: true }}
      onConfirm={() => onBulk(shouldEnable)}
      disabled={isBusy || count === 0}
    >
      <Button
        danger={!shouldEnable}
        icon={shouldEnable ? <Power size={16} /> : <PowerOff size={16} />}
        disabled={isBusy || count === 0}
        aria-label={`${done}: награды текущей выборки`}
      >
        {done}
      </Button>
    </Popconfirm>
  );
};

const RewardsToolbar: React.FC<RewardsToolbarProperties> = ({
  summary,
  visibleCount,
  dirtyCount,
  query,
  status,
  sort,
  refreshing,
  syncing,
  bulk,
  isBusy,
  onQueryChange,
  onStatusChange,
  onSortChange,
  onReload,
  onSync,
  onBulk,
}) => (
  <div className={styles.toolbarRegion}>
    <div className={styles.header}>
      <div className={styles.titleBlock}>
        <h1>Твич награды</h1>
        <p className={styles.summary} data-testid="rewards-summary">
          {summary.total} наград · {summary.enabled} включено ·{" "}
          {summary.disabled} выключено
          {dirtyCount > 0 ? ` · ${dirtyCount} изменено` : ""}
        </p>
      </div>
      <div className={styles.headerActions}>
        <Tooltip title="Перечитать сохранённые награды">
          <Button
            onClick={onReload}
            loading={refreshing}
            disabled={isBusy}
            aria-label="Обновить список наград"
            icon={<RotateCw size={16} />}
          />
        </Tooltip>
        <Button onClick={onSync} loading={syncing} disabled={isBusy}>
          <RefreshCw size={16} aria-hidden="true" />
          Синхронизировать
        </Button>
      </div>
    </div>

    <section className={styles.controls} aria-label="Поиск и фильтры наград">
      <Input
        className={styles.search}
        prefix={<Search size={16} aria-hidden="true" />}
        placeholder="Поиск по названию или промпту"
        value={query}
        onChange={event => onQueryChange(event.target.value)}
        allowClear
        aria-label="Поиск наград"
      />
      <div
        className={styles.statusFilter}
        role="group"
        aria-label="Фильтр по статусу наград"
      >
        <Segmented
          options={statusOptions}
          value={status}
          onChange={value => onStatusChange(value as RewardStatusFilter)}
        />
      </div>
      <Select<RewardSort>
        className={styles.sort}
        options={sortOptions}
        value={sort}
        onChange={onSortChange}
        aria-label="Сортировка наград"
      />
    </section>

    <div className={styles.bulkRow}>
      <span className={styles.bulkHint}>
        Массовые действия: {visibleCount} наград в выборке
      </span>
      <div className={styles.bulkActions}>
        {bulkButton(true, visibleCount, isBusy, onBulk)}
        {bulkButton(false, visibleCount, isBusy, onBulk)}
      </div>
      {bulk ? (
        <span className={styles.bulkProgress} role="status" aria-live="polite">
          {bulk.done} из {bulk.total}
        </span>
      ) : undefined}
    </div>
  </div>
);

export default RewardsToolbar;
