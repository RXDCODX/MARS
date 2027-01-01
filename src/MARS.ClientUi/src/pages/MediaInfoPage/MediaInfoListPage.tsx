import "./MediaInfoPage.scss";

import { Alert, Button, Flex, Input, Select, Switch, Tag } from "antd";
import type { ColumnsType } from "antd/es/table";
import { useCallback, useMemo, useState } from "react";
import { Link, useNavigate } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import DataTable from "@/components/ui/DataTable/DataTable";
import { ApiMediaInfo, MediaAlerts, MediaInfoApi } from "@/shared/api";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import { MediaInfoThumbnail } from "./components";
import { VoiceActivationControls } from "./components/VoiceActivationControls";
import {
  formatMediaDuration,
  formatMediaRewardId,
  getMediaFileBaseName,
  mediaInfoFileTypes,
  mediaInfoPriorities,
  resolveMediaDisplayName,
} from "./mediaInfoPageHelpers";
import { useVoiceActivationPause } from "./useVoiceActivationPause";

type MediaInfoSortField =
  | "metaInfo.displayName"
  | "fileInfo.filePath"
  | "fileInfo.type"
  | "metaInfo.duration"
  | "metaInfo.priority"
  | "metaInfo.twitchPointsCost";

type MediaInfoFilters = {
  search: string;
  type: string;
  priority: string;
  localFile: string;
  rewardState: string;
  keywords: string;
};

const defaultFilters: MediaInfoFilters = {
  search: "",
  type: "",
  priority: "",
  localFile: "",
  rewardState: "",
  keywords: "",
};

const columnLabels: Record<MediaInfoSortField, string> = {
  "metaInfo.displayName": "Название",
  "fileInfo.filePath": "Путь",
  "fileInfo.type": "Тип",
  "metaInfo.duration": "Длительность",
  "metaInfo.priority": "Приоритет",
  "metaInfo.twitchPointsCost": "Баллы",
};

const priorityTagColor: Record<string, string> = {
  Low: "default",
  Normal: "default",
  High: "red",
};

export const MediaInfoListPage: React.FC = () => {
  const [deletedIds, setDeletedIds] = useState<Set<string>>(new Set());
  const [itemOverrides, setItemOverrides] = useState<
    Record<string, ApiMediaInfo>
  >({});
  const [savingVoiceIds, setSavingVoiceIds] = useState<Set<string>>(new Set());
  const [launchingIds, setLaunchingIds] = useState<Set<string>>(new Set());
  const [actionError, setActionError] = useState<string | null>(null);
  const [alertSuccess, setAlertSuccess] = useState<string | null>(null);
  const [filters, setFilters] = useState<MediaInfoFilters>(defaultFilters);
  const [sortField, setSortField] = useState<MediaInfoSortField>(
    "metaInfo.displayName"
  );
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("asc");

  const navigate = useNavigate();
  const mediaInfoApi = useMemo(() => new MediaInfoApi(), []);
  const mediaAlertsApi = useMemo(() => new MediaAlerts(), []);
  const voiceActivation = useVoiceActivationPause();

  const {
    data: loadedItems,
    loading,
    error: loadError,
    retry: loadItems,
  } = useAsyncResource<ApiMediaInfo[]>(async () => {
    const response = await mediaInfoApi.mediaInfoApiList();
    const payload = response.data;

    if (payload.success) {
      return payload.data ?? [];
    }

    throw new Error(payload.message ?? "Не удалось загрузить список медиа");
  }, [mediaInfoApi]);

  const error = actionError ?? loadError?.message ?? null;

  const items = useMemo(
    () =>
      (loadedItems ?? [])
        .filter(item => !deletedIds.has(item.id))
        .map(item => itemOverrides[item.id] ?? item),
    [loadedItems, deletedIds, itemOverrides]
  );

  const filteredItems = useMemo(() => {
    const search = filters.search.trim().toLowerCase();

    return items.filter(item => {
      const rewardId = item.metaInfo.twitchGuid ?? "";
      const searchable = [
        item.metaInfo.displayName,
        item.fileInfo.fileName,
        item.fileInfo.filePath,
        item.textInfo.triggerWord,
        rewardId,
      ]
        .filter(Boolean)
        .join(" ")
        .toLowerCase();

      if (search && !searchable.includes(search)) {
        return false;
      }

      if (filters.type && item.fileInfo.type !== filters.type) {
        return false;
      }

      if (filters.priority && item.metaInfo.priority !== filters.priority) {
        return false;
      }

      if (filters.localFile === "true" && item.fileInfo.isLocalFile !== true) {
        return false;
      }

      if (
        filters.localFile === "false" &&
        item.fileInfo.isLocalFile !== false
      ) {
        return false;
      }

      if (filters.rewardState === "linked" && !rewardId) {
        return false;
      }

      if (filters.rewardState === "unlinked" && rewardId) {
        return false;
      }

      const hasKeyword = (item.textInfo.triggerWord ?? "").trim().length > 0;
      if (filters.keywords === "present" && !hasKeyword) {
        return false;
      }

      return !(filters.keywords === "absent" && hasKeyword);
    });
  }, [filters, items]);

  const sortedItems = useMemo(() => {
    const sorted = [...filteredItems].sort((left, right) => {
      const leftValue = getSortValue(left, sortField);
      const rightValue = getSortValue(right, sortField);

      if (leftValue < rightValue) {
        return sortDirection === "asc" ? -1 : 1;
      }

      if (leftValue > rightValue) {
        return sortDirection === "asc" ? 1 : -1;
      }

      return 0;
    });

    return sorted;
  }, [filteredItems, sortDirection, sortField]);

  const handleSort = useCallback((field: MediaInfoSortField) => {
    setSortField(previousField => {
      if (previousField === field) {
        setSortDirection(previousDirection =>
          previousDirection === "asc" ? "desc" : "asc"
        );
        return previousField;
      }

      setSortDirection("asc");
      return field;
    });
  }, []);

  const handleDelete = useCallback(
    async (item: ApiMediaInfo) => {
      const confirmDelete = globalThis.confirm(
        `Удалить медиа «${resolveMediaDisplayName(item)}»?`
      );

      if (!confirmDelete) {
        return;
      }

      try {
        await mediaInfoApi.mediaInfoApiDelete(item.id);
        setDeletedIds(previous => new Set(previous).add(item.id));
        setActionError(null);
      } catch (deleteError) {
        setActionError(
          deleteError instanceof Error
            ? deleteError.message
            : "Не удалось удалить запись"
        );
      }
    },
    [mediaInfoApi]
  );

  const handleVoiceActivationToggle = useCallback(
    async (record: ApiMediaInfo, shouldEnable: boolean) => {
      if (savingVoiceIds.has(record.id)) return;

      const updated: ApiMediaInfo = {
        ...record,
        metaInfo: {
          ...record.metaInfo,
          isVoiceActivationEnabled: shouldEnable,
        },
      };

      setSavingVoiceIds(previous => new Set(previous).add(record.id));
      try {
        // Транспорт generated-клиента сам разворачивает OperationResult и
        // бросает Error с текстом сервиса при success=false.
        const response = await mediaInfoApi.mediaInfoApiUpdate(record.id, {
          AlertJson: JSON.stringify(updated),
        } as { AlertJson: string; File: File });
        const saved = response.data.data;
        const resolved: ApiMediaInfo = saved
          ? {
              ...updated,
              ...saved,
              metaInfo: {
                ...updated.metaInfo,
                ...saved.metaInfo,
                isVoiceActivationEnabled: shouldEnable,
              },
            }
          : updated;
        setItemOverrides(previous => ({
          ...previous,
          [record.id]: resolved,
        }));
        setActionError(null);
      } catch (updateError) {
        setActionError(
          updateError instanceof Error
            ? updateError.message
            : "Не удалось обновить голосовую активацию"
        );
      } finally {
        setSavingVoiceIds(previous => {
          const next = new Set(previous);
          next.delete(record.id);
          return next;
        });
      }
    },
    [mediaInfoApi, savingVoiceIds]
  );

  const handleLaunchAlert = useCallback(
    async (record: ApiMediaInfo) => {
      if (launchingIds.has(record.id)) {
        return;
      }

      if (!(record.fileInfo.filePath?.trim() ?? "")) {
        setAlertSuccess(null);
        setActionError("У медиа не указан путь к файлу");
        return;
      }

      setLaunchingIds(previous => new Set(previous).add(record.id));
      setAlertSuccess(null);
      try {
        await mediaAlertsApi.alertsMediaAlertsCreate(record);
        setActionError(null);
        setAlertSuccess("Алерт отправлен в /pyroalerts");
      } catch (sendError) {
        setAlertSuccess(null);
        setActionError(messageOf(sendError, "Не удалось отправить алерт"));
      } finally {
        setLaunchingIds(previous => {
          const next = new Set(previous);
          next.delete(record.id);
          return next;
        });
      }
    },
    [launchingIds, mediaAlertsApi]
  );

  const handleRowDoubleClick = useCallback(
    (record: ApiMediaInfo, event: React.MouseEvent<HTMLElement>) => {
      if (isInteractiveTarget(event.target)) {
        return;
      }

      navigate(`/media-info/edit/${record.id}`);
    },
    [navigate]
  );

  const resetFilters = useCallback(() => {
    setFilters(defaultFilters);
  }, []);

  const tableColumns: ColumnsType<ApiMediaInfo> = useMemo(
    () => [
      {
        title: <span data-testid="column-thumbnail">Превью</span>,
        key: "thumbnail",
        width: 118,
        render: (_: unknown, record: ApiMediaInfo) => (
          <div
            className="thumbnail-cell"
            data-testid={`cell-thumbnail-${record.id}`}
          >
            <MediaInfoThumbnail item={record} />
          </div>
        ),
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "metaInfo.displayName" ? "active" : ""}`}
            onClick={() => handleSort("metaInfo.displayName")}
          >
            <span>{columnLabels["metaInfo.displayName"]}</span>
            <span className="sort-icon">
              {sortField === "metaInfo.displayName"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["metaInfo", "displayName"],
        key: "displayName",
        render: (_: unknown, record: ApiMediaInfo) => {
          const displayName = record.metaInfo.displayName?.trim() ?? "";
          const title = resolveMediaDisplayName(record);
          const subtitle = displayName
            ? getMediaFileBaseName(record) || "Без файла"
            : title === "Без названия"
              ? "Без файла"
              : "";

          return (
            <div className="title-cell" data-testid={`cell-title-${record.id}`}>
              <strong>{title}</strong>
              {subtitle ? <span>{subtitle}</span> : null}
              {record.textInfo.triggerWord ? (
                <span className="muted-line">
                  Триггер: {record.textInfo.triggerWord}
                </span>
              ) : null}
            </div>
          );
        },
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "fileInfo.filePath" ? "active" : ""}`}
            onClick={() => handleSort("fileInfo.filePath")}
          >
            <span>{columnLabels["fileInfo.filePath"]}</span>
            <span className="sort-icon">
              {sortField === "fileInfo.filePath"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["fileInfo", "filePath"],
        key: "filePath",
        render: (_: unknown, record: ApiMediaInfo) => (
          <div
            className="muted-line path-cell"
            data-testid={`cell-path-${record.id}`}
          >
            {record.fileInfo.filePath || "—"}
          </div>
        ),
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "fileInfo.type" ? "active" : ""}`}
            onClick={() => handleSort("fileInfo.type")}
          >
            <span>{columnLabels["fileInfo.type"]}</span>
            <span className="sort-icon">
              {sortField === "fileInfo.type"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["fileInfo", "type"],
        key: "type",
        render: (_: unknown, record: ApiMediaInfo) => (
          <Tag data-testid={`tag-type-${record.id}`}>
            {record.fileInfo.type}
          </Tag>
        ),
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "metaInfo.duration" ? "active" : ""}`}
            onClick={() => handleSort("metaInfo.duration")}
          >
            <span>{columnLabels["metaInfo.duration"]}</span>
            <span className="sort-icon">
              {sortField === "metaInfo.duration"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["metaInfo", "duration"],
        key: "duration",
        render: (duration: number) => formatMediaDuration(duration),
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "metaInfo.priority" ? "active" : ""}`}
            onClick={() => handleSort("metaInfo.priority")}
          >
            <span>{columnLabels["metaInfo.priority"]}</span>
            <span className="sort-icon">
              {sortField === "metaInfo.priority"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["metaInfo", "priority"],
        key: "priority",
        render: (_: unknown, record: ApiMediaInfo) => (
          <Tag
            color={priorityTagColor[record.metaInfo.priority] || "default"}
            data-testid={`tag-priority-${record.id}`}
          >
            {record.metaInfo.priority}
          </Tag>
        ),
      },
      {
        title: (
          <button
            type="button"
            className={`sort-button ${sortField === "metaInfo.twitchPointsCost" ? "active" : ""}`}
            onClick={() => handleSort("metaInfo.twitchPointsCost")}
          >
            <span>{columnLabels["metaInfo.twitchPointsCost"]}</span>
            <span className="sort-icon">
              {sortField === "metaInfo.twitchPointsCost"
                ? sortDirection === "asc"
                  ? "↑"
                  : "↓"
                : "↕"}
            </span>
          </button>
        ),
        dataIndex: ["metaInfo", "twitchPointsCost"],
        key: "points",
      },
      {
        title: "Состояние",
        key: "status",
        render: (_: unknown, record: ApiMediaInfo) => (
          <div
            className="status-stack"
            data-testid={`cell-status-${record.id}`}
          >
            <Tag>
              {record.fileInfo.isLocalFile ? "Локальный файл" : "Внешний файл"}
            </Tag>{" "}
            <Tag color={record.metaInfo.twitchGuid ? "green" : "default"}>
              {record.metaInfo.twitchGuid
                ? formatMediaRewardId(record.metaInfo.twitchGuid)
                : "Награда не привязана"}
            </Tag>
            {record.metaInfo.isFreezeRequired && <Tag>Freeze</Tag>}
            <label
              className="voice-activation-toggle"
              data-testid={`cell-voice-activation-${record.id}`}
            >
              <Switch
                size="small"
                checked={record.metaInfo.isVoiceActivationEnabled !== false}
                loading={savingVoiceIds.has(record.id)}
                disabled={savingVoiceIds.has(record.id)}
                onChange={checked =>
                  void handleVoiceActivationToggle(record, checked)
                }
                aria-label={`Голосовая активация: ${resolveMediaDisplayName(record)}`}
                data-testid={`switch-voice-activation-${record.id}`}
              />
              <span>Голосовая активация</span>
            </label>
          </div>
        ),
      },
      {
        title: "Действия",
        key: "actions",
        render: (_: unknown, record: ApiMediaInfo) => (
          <Flex gap={8} wrap="wrap" data-testid={`cell-actions-${record.id}`}>
            <Link to={`/media-info/edit/${record.id}`}>
              <Button type="primary" size="small">
                Редактировать
              </Button>
            </Link>
            <Button
              size="small"
              loading={launchingIds.has(record.id)}
              disabled={launchingIds.has(record.id)}
              onClick={() => void handleLaunchAlert(record)}
              data-testid={`button-launch-${record.id}`}
            >
              Запустить
            </Button>
            <Button
              danger
              size="small"
              onClick={() => handleDelete(record)}
              data-testid={`button-delete-${record.id}`}
            >
              Удалить
            </Button>
          </Flex>
        ),
      },
    ],
    [
      sortField,
      sortDirection,
      handleSort,
      handleDelete,
      handleLaunchAlert,
      handleVoiceActivationToggle,
      launchingIds,
      savingVoiceIds,
    ]
  );

  return (
    <div
      className="media-info-page media-info-list-page"
      data-testid="media-info-list-page"
    >
      <header className="media-info-header">
        <div className="header-copy">
          <h1>Медиа-алерты и кастомные награды</h1>
          <p className="header-description">
            Медиа для алертов, кастомных наград и их параметров.
          </p>
        </div>

        <div className="header-actions">
          <Link to="/media-info/voice">
            <Button data-testid="button-voice-settings">
              Настройки голоса
            </Button>
          </Link>
          <Link to="/media-info/create">
            <Button type="primary" data-testid="button-create">
              Создать запись
            </Button>
          </Link>
          <Button onClick={loadItems} data-testid="button-refresh">
            Обновить
          </Button>
        </div>
      </header>

      <section className="card-shell media-info-voice-status">
        <VoiceActivationControls status={voiceActivation} />
      </section>

      <section className="media-info-toolbar card-shell">
        <Flex
          gap={14}
          align="flex-end"
          wrap="wrap"
          style={{ marginBottom: 18 }}
        >
          <div style={{ flex: 1, minWidth: 200 }}>
            <Input.Search
              value={filters.search}
              onChange={event =>
                setFilters(previous => ({
                  ...previous,
                  search: event.target.value,
                }))
              }
              placeholder="Название, путь, триггер, reward id"
              allowClear
              data-testid="input-search"
            />
          </div>

          <Button onClick={resetFilters} data-testid="button-reset-filters">
            Сбросить фильтры
          </Button>
        </Flex>

        <Flex gap={14} wrap="wrap" style={{ marginBottom: 16 }}>
          <div style={{ flex: 1, minWidth: 150 }}>
            <Select
              value={filters.type || undefined}
              onChange={value =>
                setFilters(previous => ({
                  ...previous,
                  type: value ?? "",
                }))
              }
              placeholder="Тип"
              allowClear
              style={{ width: "100%" }}
              options={[
                { label: "Все", value: "" },
                ...mediaInfoFileTypes.map(type => ({
                  label: type,
                  value: type,
                })),
              ]}
              data-testid="select-type-filter"
            />
          </div>

          <div style={{ flex: 1, minWidth: 150 }}>
            <Select
              value={filters.priority || undefined}
              onChange={value =>
                setFilters(previous => ({
                  ...previous,
                  priority: value ?? "",
                }))
              }
              placeholder="Приоритет"
              allowClear
              style={{ width: "100%" }}
              options={[
                { label: "Все", value: "" },
                ...mediaInfoPriorities.map(priority => ({
                  label: priority,
                  value: priority,
                })),
              ]}
              data-testid="select-priority-filter"
            />
          </div>

          <div style={{ flex: 1, minWidth: 150 }}>
            <Select
              value={filters.localFile || undefined}
              onChange={value =>
                setFilters(previous => ({
                  ...previous,
                  localFile: value ?? "",
                }))
              }
              placeholder="Файл"
              allowClear
              style={{ width: "100%" }}
              options={[
                { label: "Все", value: "" },
                { label: "Локальные", value: "true" },
                { label: "Внешние", value: "false" },
              ]}
              data-testid="select-local-filter"
            />
          </div>

          <div style={{ flex: 1, minWidth: 150 }}>
            <Select
              value={filters.rewardState || undefined}
              onChange={value =>
                setFilters(previous => ({
                  ...previous,
                  rewardState: value ?? "",
                }))
              }
              placeholder="Награда"
              allowClear
              style={{ width: "100%" }}
              options={[
                { label: "Все", value: "" },
                { label: "Привязана", value: "linked" },
                { label: "Не привязана", value: "unlinked" },
              ]}
              data-testid="select-reward-filter"
            />
          </div>

          <div style={{ flex: 1, minWidth: 150 }}>
            <Select
              value={filters.keywords || undefined}
              onChange={value =>
                setFilters(previous => ({
                  ...previous,
                  keywords: value ?? "",
                }))
              }
              placeholder="Ключевые слова"
              allowClear
              style={{ width: "100%" }}
              options={[
                { label: "Все", value: "" },
                { label: "Есть", value: "present" },
                { label: "Нет", value: "absent" },
              ]}
              data-testid="select-keywords-filter"
            />
          </div>
        </Flex>

        <Flex gap={10} wrap="wrap" className="toolbar-summary">
          <span>
            Показано {sortedItems.length} из {items.length}
          </span>
        </Flex>
      </section>

      {error && (
        <Alert
          type="error"
          message={`Ошибка: ${error}`}
          closable
          onClose={() => setActionError(null)}
          style={{ marginBottom: 16 }}
          data-testid="error-alert"
        />
      )}

      {alertSuccess && (
        <Alert
          type="success"
          message={alertSuccess}
          closable
          onClose={() => setAlertSuccess(null)}
          style={{ marginBottom: 16 }}
          data-testid="success-alert"
        />
      )}

      <section className="media-info-table-shell card-shell">
        {loading ? (
          <StateBlock.Loading
            size="large"
            data-testid="loading-spinner"
            message="Загружаем медиа..."
          />
        ) : sortedItems.length === 0 ? (
          <StateBlock.Empty description="Ничего не найдено">
            <h2>Ничего не найдено</h2>
            <p>Измени фильтры или создай новую запись.</p>
            <div className="empty-actions">
              <Link to="/media-info/create">
                <Button type="primary" data-testid="button-create-empty">
                  Создать запись
                </Button>
              </Link>
              <Button
                onClick={resetFilters}
                data-testid="button-reset-filters-empty"
              >
                Сбросить фильтры
              </Button>
            </div>
          </StateBlock.Empty>
        ) : (
          <DataTable<ApiMediaInfo>
            columns={tableColumns}
            dataSource={sortedItems}
            rowKey="id"
            pagination={false}
            size="middle"
            onRow={record => ({
              onDoubleClick: event => handleRowDoubleClick(record, event),
            })}
            data-testid="media-info-table"
          />
        )}
      </section>
    </div>
  );
};

const interactiveRowTargetSelector = [
  "a",
  "button",
  "input",
  "select",
  "textarea",
  "label",
  "option",
  "[role='button']",
  "[role='link']",
  "[role='checkbox']",
  "[role='combobox']",
  "[role='switch']",
  "[contenteditable='true']",
  ".ant-switch",
  ".ant-select",
].join(", ");

function isInteractiveTarget(target: EventTarget | null): boolean {
  return (
    target instanceof Element &&
    target.closest(interactiveRowTargetSelector) !== null
  );
}

function getSortValue(
  item: ApiMediaInfo,
  field: MediaInfoSortField
): string | number {
  switch (field) {
    case "fileInfo.filePath": {
      return item.fileInfo.filePath || "";
    }
    case "fileInfo.type": {
      return item.fileInfo.type || "";
    }
    case "metaInfo.duration": {
      return item.metaInfo.duration;
    }
    case "metaInfo.priority": {
      return item.metaInfo.priority || "";
    }
    case "metaInfo.twitchPointsCost": {
      return item.metaInfo.twitchPointsCost ?? 0;
    }
    case "metaInfo.displayName":
    default: {
      return resolveMediaDisplayName(item);
    }
  }
}
