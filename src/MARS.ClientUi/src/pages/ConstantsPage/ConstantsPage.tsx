import { Alert, Button, Card } from "antd";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { StateBlock } from "@/components/ui";
import { defaultApiConfig } from "@/shared/api/api-config";
import { ConstantOverride } from "@/shared/api/http-clients/ConstantOverride";
import type {
  ConstantCatalogEntry,
  ConstantOverride as ConstantOverrideDto,
} from "@/shared/api/types/data-contracts";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import ConstantEditorModal from "./components/ConstantEditorModal";
import ConstantsHeader from "./components/ConstantsHeader";
import ConstantsTable from "./components/ConstantsTable";
import ConstantsToolbar from "./components/ConstantsToolbar";
import styles from "./ConstantsPage.module.scss";
import {
  type ConstantFilter,
  type ConstantRow,
  SEARCH_FIELDS,
} from "./ConstantsPage.types";

interface CatalogSnapshot {
  entries: ConstantCatalogEntry[];
  /** Время изменения переопределения по ключу: каталог его не отдаёт. */
  updatedAtByKey: Map<string, string>;
}

const EMPTY_SNAPSHOT: CatalogSnapshot = {
  entries: [],
  updatedAtByKey: new Map(),
};

const ConstantsPage: React.FC = () => {
  const { showToast } = useToastModal();
  const client = useMemo(() => new ConstantOverride(defaultApiConfig), []);

  const [search, setSearch] = useState("");
  const [filter, setFilter] = useState<ConstantFilter>("all");
  const [editorKey, setEditorKey] = useState<string>();
  const [saving, setSaving] = useState(false);
  const [resettingKeys, setResettingKeys] = useState<ReadonlySet<string>>(
    () => new Set()
  );
  const mutationInFlight = useRef(false);
  const mutationPending = saving || resettingKeys.size > 0;
  const [lastRefreshed, setLastRefreshed] = useState<Date>();

  const { data, loading, error, retry } = useAsyncResource<CatalogSnapshot>(
    async signal => {
      // Каталог обязателен. Список переопределений нужен только ради времени
      // изменения, поэтому его отказ не прячет каталог.
      const [catalogResult, overridesResult] = await Promise.allSettled([
        client.constantOverrideCatalogList(),
        client.constantOverrideList(),
      ]);

      if (signal.aborted) {
        return EMPTY_SNAPSHOT;
      }

      if (catalogResult.status === "rejected") {
        throw catalogResult.reason;
      }

      const catalog = catalogResult.value.data;

      if (!catalog.success) {
        throw new Error(
          catalog.message ?? "Не удалось загрузить каталог констант"
        );
      }

      const overridesResponse =
        overridesResult.status === "fulfilled"
          ? overridesResult.value.data
          : undefined;
      const overrides: ConstantOverrideDto[] =
        overridesResponse?.success && Array.isArray(overridesResponse.data)
          ? overridesResponse.data
          : [];

      return {
        entries: Array.isArray(catalog.data) ? catalog.data : [],
        updatedAtByKey: new Map(
          overrides
            .filter(entry => entry.key && entry.updatedAt)
            .map(entry => [entry.key, entry.updatedAt as string])
        ),
      };
    },
    [client]
  );

  useEffect(() => {
    if (data) {
      setLastRefreshed(new Date());
    }
  }, [data]);

  const rows = useMemo<ConstantRow[]>(
    () =>
      (data?.entries ?? []).map(entry => {
        const isOverridden = entry.overrideValue != undefined;

        return {
          ...entry,
          orphan: entry.orphan ?? false,
          isOverridden,
          effectiveValue: isOverridden
            ? (entry.overrideValue ?? "")
            : (entry.value ?? ""),
          updatedAt: data?.updatedAtByKey.get(entry.key) || undefined,
        };
      }),
    [data]
  );

  const counts = useMemo<Record<ConstantFilter, number>>(() => {
    const result: Record<ConstantFilter, number> = {
      all: rows.length,
      overridden: 0,
      default: 0,
      orphan: 0,
    };

    for (const row of rows) {
      if (row.orphan) {
        result.orphan += 1;
      } else if (row.isOverridden) {
        result.overridden += 1;
      } else {
        result.default += 1;
      }
    }

    return result;
  }, [rows]);

  const normalizedSearch = search.trim().toLowerCase();

  const filteredRows = useMemo(
    () =>
      rows.filter(row => {
        if (filter === "overridden" && (row.orphan || !row.isOverridden)) {
          return false;
        }

        if (filter === "default" && (row.orphan || row.isOverridden)) {
          return false;
        }

        if (filter === "orphan" && !row.orphan) {
          return false;
        }

        if (!normalizedSearch) {
          return true;
        }

        return SEARCH_FIELDS.some(field =>
          (row[field] ?? "").toLowerCase().includes(normalizedSearch)
        );
      }),
    [rows, filter, normalizedSearch]
  );

  const editorRow = useMemo(
    () => rows.find(row => row.key === editorKey),
    [rows, editorKey]
  );

  const handleSave = useCallback(
    async (row: ConstantRow, value: string): Promise<boolean> => {
      if (mutationInFlight.current) {
        return false;
      }

      mutationInFlight.current = true;
      setSaving(true);

      try {
        const response = row.isOverridden
          ? await client.constantOverrideValuePartialUpdate(row.key, { value })
          : await client.constantOverrideCreate({
              key: row.key,
              value,
              description: row.description,
            });
        const operation = response.data;

        if (!operation.success) {
          showToast({
            success: false,
            message: operation.message ?? `Не удалось сохранить ${row.key}`,
          });

          return false;
        }

        showToast({
          success: true,
          message: operation.message ?? `Сохранено: ${row.key}`,
        });
        setEditorKey(current => (current === row.key ? undefined : current));
        retry();

        return true;
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, `Не удалось сохранить ${row.key}`),
        });

        return false;
      } finally {
        setSaving(false);
        mutationInFlight.current = false;
      }
    },
    [client, retry, showToast]
  );

  const handleReset = useCallback(
    async (row: ConstantRow) => {
      if (mutationInFlight.current) {
        return;
      }

      mutationInFlight.current = true;
      setResettingKeys(current => new Set(current).add(row.key));

      try {
        const response = await client.constantOverrideDelete(row.key);
        const operation = response.data;

        if (!operation.success) {
          showToast({
            success: false,
            message: operation.message ?? `Не удалось удалить ${row.key}`,
          });

          return;
        }

        showToast({
          success: true,
          message: operation.message ?? `Переопределение ${row.key} удалено`,
        });

        setEditorKey(current => (current === row.key ? undefined : current));
        retry();
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, `Не удалось удалить ${row.key}`),
        });
      } finally {
        setResettingKeys(current => {
          const next = new Set(current);
          next.delete(row.key);
          return next;
        });
        mutationInFlight.current = false;
      }
    },
    [client, retry, showToast]
  );

  const handleCloseEditor = useCallback(() => {
    if (mutationInFlight.current) {
      return;
    }

    setEditorKey(undefined);
  }, []);

  if (error && !data) {
    return (
      <div className={styles.page}>
        <StateBlock.Error
          title="Не удалось загрузить константы"
          subTitle={error.message}
          extra={
            <Button onClick={retry} aria-label="Повторить загрузку">
              Повторить
            </Button>
          }
        />
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <ConstantsHeader
        total={counts.all}
        overridden={counts.overridden + counts.orphan}
        lastRefreshed={lastRefreshed}
        loading={loading}
        onRefresh={retry}
      />

      {error && data && (
        <Alert
          className={styles.errorAlert}
          type="error"
          showIcon
          title={error.message}
          action={
            <Button size="small" onClick={retry}>
              Повторить
            </Button>
          }
        />
      )}

      <ConstantsToolbar
        search={search}
        onSearchChange={setSearch}
        filter={filter}
        onFilterChange={setFilter}
        counts={counts}
        disabled={rows.length === 0}
      />

      <Card className={styles.card}>
        {loading && !data ? (
          <StateBlock.Loading message="Загрузка каталога констант..." />
        ) : rows.length === 0 ? (
          <StateBlock.Empty description="В .constants нет ни одной константы" />
        ) : (
          <ConstantsTable
            rows={filteredRows}
            loading={loading}
            hasActiveQuery={normalizedSearch.length > 0 || filter !== "all"}
            resettingKeys={resettingKeys}
            mutationPending={mutationPending}
            onEdit={row => setEditorKey(row.key)}
            onReset={row => void handleReset(row)}
          />
        )}
      </Card>

      <ConstantEditorModal
        row={editorRow}
        saving={saving}
        resetting={editorRow ? resettingKeys.has(editorRow.key) : false}
        busy={mutationPending}
        onClose={handleCloseEditor}
        onSave={handleSave}
        onReset={row => void handleReset(row)}
      />
    </div>
  );
};

export default ConstantsPage;
