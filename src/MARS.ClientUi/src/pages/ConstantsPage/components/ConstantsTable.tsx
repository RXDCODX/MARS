import { Button, Popconfirm, Tooltip } from "antd";
import type { ColumnsType } from "antd/es/table";
import { AlertTriangle } from "lucide-react";
import { useEffect, useMemo, useRef } from "react";

import { DataTable } from "@/components/ui";
import { useIsMobile } from "@/shared/hooks";

import styles from "../ConstantsPage.module.scss";
import type { ConstantRow } from "../ConstantsPage.types";
import { formatDateTime } from "../utils/formatDateTime";
import ConstantStatusTag from "./ConstantStatusTag";

const TABLE_SCROLL = { x: 1305, y: "calc(100vh - 26rem)" } as const;

interface ConstantsTableProperties {
  rows: ConstantRow[];
  loading: boolean;
  hasActiveQuery: boolean;
  resettingKeys: ReadonlySet<string>;
  mutationPending: boolean;
  onEdit: (row: ConstantRow) => void;
  onReset: (row: ConstantRow) => void;
}

const TruncatedText: React.FC<{ value?: string; mono?: boolean }> = ({
  value,
  mono,
}) => {
  const text = value?.trim() ? value : "—";

  return (
    <Tooltip title={text === "—" ? undefined : text} mouseEnterDelay={0.4}>
      <span className={mono ? styles.monoCell : styles.textCell}>{text}</span>
    </Tooltip>
  );
};

interface OverrideActionProperties {
  row: ConstantRow;
  resettingKeys: ReadonlySet<string>;
  mutationPending: boolean;
  onReset: (row: ConstantRow) => void;
}

const OverrideAction: React.FC<OverrideActionProperties> = ({
  row,
  resettingKeys,
  mutationPending,
  onReset,
}) => (
  <Popconfirm
    title={
      row.orphan ? "Удалить переопределение?" : "Сбросить переопределение?"
    }
    description={
      row.orphan
        ? "Ключа нет в .constants: переопределение будет удалено из базы."
        : `Вернётся значение из .constants: ${row.value ?? "пусто"}.`
    }
    okText={row.orphan ? "Удалить" : "Сбросить"}
    cancelText="Отмена"
    okButtonProps={{ danger: row.orphan, disabled: mutationPending }}
    onConfirm={() => {
      if (!mutationPending) {
        onReset(row);
      }
    }}
  >
    <Button
      size="small"
      danger={row.orphan}
      loading={resettingKeys.has(row.key)}
      disabled={mutationPending}
      aria-label={`${row.orphan ? "Удалить" : "Сбросить"} ${row.key}`}
    >
      {row.orphan ? "Удалить" : "Сбросить"}
    </Button>
  </Popconfirm>
);

interface ConstantCardsProperties {
  rows: ConstantRow[];
  resettingKeys: ReadonlySet<string>;
  mutationPending: boolean;
  onEdit: (row: ConstantRow) => void;
  onReset: (row: ConstantRow) => void;
}

/** Узкий экран: таблица с восемью колонками нечитаема, показываем карточки. */
const ConstantCards: React.FC<ConstantCardsProperties> = ({
  rows,
  resettingKeys,
  mutationPending,
  onEdit,
  onReset,
}) => (
  <ul className={styles.cards} aria-label="Список констант">
    {rows.map(row => (
      <li key={row.key} className={styles.constantCard}>
        <div className={styles.cardHeader}>
          <span
            className={`${styles.cardKey} ${
              row.orphan ? styles.orphanKey : ""
            }`}
          >
            {row.key}
          </span>
          <ConstantStatusTag row={row} />
        </div>
        {row.description && (
          <p className={styles.cardDescription}>{row.description}</p>
        )}
        <dl className={styles.cardFacts}>
          <dt>По умолчанию</dt>
          <dd>
            <code>{row.value ?? "—"}</code>
          </dd>
          <dt>Текущее</dt>
          <dd>
            <code
              className={row.isOverridden ? styles.overriddenValue : undefined}
            >
              {row.effectiveValue || "—"}
            </code>
          </dd>
          <dt>C#</dt>
          <dd>
            <code className={styles.cardReference}>
              {row.csharpReference || "—"}
            </code>
          </dd>
          {row.updatedAt && (
            <>
              <dt>Обновлено</dt>
              <dd>{formatDateTime(row.updatedAt)}</dd>
            </>
          )}
        </dl>
        <div className={styles.actions}>
          <Button
            size="small"
            onClick={() => onEdit(row)}
            aria-label={`Изменить ${row.key}`}
          >
            Изменить
          </Button>
          {row.isOverridden && (
            <OverrideAction
              row={row}
              resettingKeys={resettingKeys}
              mutationPending={mutationPending}
              onReset={onReset}
            />
          )}
        </div>
      </li>
    ))}
  </ul>
);

const ConstantsTable: React.FC<ConstantsTableProperties> = ({
  rows,
  loading,
  hasActiveQuery,
  resettingKeys,
  mutationPending,
  onEdit,
  onReset,
}) => {
  const isMobile = useIsMobile();
  const tableHostReference = useRef<HTMLDivElement | null>(null);

  /**
   * AntD не отдаёт доступ к своему скролл-контейнеру, а без `tabindex`
   * область с `overflow` недоступна с клавиатуры (WCAG 2.1.1).
   */
  useEffect(() => {
    const scroller =
      tableHostReference.current?.querySelector<HTMLElement>(".ant-table-body");

    if (!scroller) {
      return;
    }

    scroller.tabIndex = 0;
    scroller.setAttribute("role", "region");
    scroller.setAttribute(
      "aria-label",
      "Таблица констант, прокручиваемая область"
    );
  }, [rows.length, loading, isMobile]);

  const columns: ColumnsType<ConstantRow> = useMemo(
    () => [
      {
        title: "Ключ",
        key: "key",
        width: 270,
        fixed: "left",
        render: (_: unknown, row: ConstantRow) => (
          <span className={styles.keyCell}>
            <span
              className={row.orphan ? styles.orphanKey : undefined}
              title={row.key}
            >
              {row.key}
            </span>
            {row.orphan && (
              <Tooltip title="Ключа нет в .constants: переопределение осталось от прежней версии">
                <AlertTriangle
                  size={14}
                  className={styles.orphanIcon}
                  aria-label="Ключ отсутствует в .constants"
                />
              </Tooltip>
            )}
          </span>
        ),
      },
      {
        title: "Описание",
        key: "description",
        width: 150,
        render: (_: unknown, row: ConstantRow) => (
          <TruncatedText value={row.description} />
        ),
      },
      {
        title: "Где в C#",
        key: "csharpReference",
        width: 180,
        render: (_: unknown, row: ConstantRow) => (
          <TruncatedText value={row.csharpReference} mono />
        ),
      },
      {
        title: "По умолчанию",
        key: "value",
        width: 115,
        render: (_: unknown, row: ConstantRow) => (
          <TruncatedText value={row.value} mono />
        ),
      },
      {
        title: "Текущее",
        key: "effectiveValue",
        width: 135,
        render: (_: unknown, row: ConstantRow) => (
          <Tooltip title={row.effectiveValue || "—"}>
            <span
              className={`${styles.monoCell} ${
                row.isOverridden ? styles.overriddenValue : ""
              }`}
            >
              {row.effectiveValue || "—"}
            </span>
          </Tooltip>
        ),
      },
      {
        title: "Статус",
        key: "status",
        width: 125,
        render: (_: unknown, row: ConstantRow) => (
          <ConstantStatusTag row={row} />
        ),
      },
      {
        title: "Обновлено",
        key: "updatedAt",
        width: 130,
        render: (_: unknown, row: ConstantRow) => (
          <span className={styles.timestamp}>
            {formatDateTime(row.updatedAt)}
          </span>
        ),
      },
      {
        title: "Действия",
        key: "actions",
        width: 200,
        fixed: "right",
        render: (_: unknown, row: ConstantRow) => (
          <div className={styles.actions}>
            <Button
              size="small"
              onClick={() => onEdit(row)}
              aria-label={`Изменить ${row.key}`}
            >
              Изменить
            </Button>
            {row.isOverridden && (
              <OverrideAction
                row={row}
                resettingKeys={resettingKeys}
                mutationPending={mutationPending}
                onReset={onReset}
              />
            )}
          </div>
        ),
      },
    ],
    [onEdit, onReset, mutationPending, resettingKeys]
  );

  if (isMobile) {
    return (
      <ConstantCards
        rows={rows}
        resettingKeys={resettingKeys}
        mutationPending={mutationPending}
        onEdit={onEdit}
        onReset={onReset}
      />
    );
  }

  return (
    <div ref={tableHostReference}>
      <DataTable<ConstantRow>
        columns={columns}
        dataSource={rows}
        rowKey="key"
        loading={loading}
        size="small"
        pagination={false}
        scroll={TABLE_SCROLL}
        className={styles.table}
        rowClassName={row => (row.orphan ? styles.orphanRow : "")}
        emptyText={
          hasActiveQuery
            ? "Ничего не найдено — измените поиск или фильтр"
            : "В .constants нет ни одной константы"
        }
      />
    </div>
  );
};

export default ConstantsTable;
