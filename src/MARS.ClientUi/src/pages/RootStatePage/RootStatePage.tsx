import { Alert, Button, Card, Col, Input, Row, Spin } from "antd";
import type { ColumnsType } from "antd/es/table";
import { Search } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { DataTable, StateBlock } from "@/components/ui";
import { defaultApiConfig } from "@/shared/api/api-config";
import { RootState } from "@/shared/api/http-clients/RootState";
import type { RootState as RootStateDto } from "@/shared/api/types/data-contracts";
import { useAsyncResource } from "@/shared/hooks";
import type { OperationResult } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./RootStatePage.module.scss";

interface RootStateForm {
  name: string;
  value: string;
  description: string;
  typeDescription: string;
}

const defaultForm: RootStateForm = {
  name: "",
  value: "",
  description: "",
  typeDescription: "",
};

const SEARCH_FIELDS = [
  "name",
  "value",
  "description",
  "typeDescription",
] as const;

const TABLE_SCROLL = { x: 780, y: "calc(100vh - 24rem)" } as const;

const RootStatePage: React.FC = () => {
  const { showToast } = useToastModal();
  const appConfigService = useMemo(() => new RootState(defaultApiConfig), []);

  const [items, setItems] = useState<RootStateDto[]>([]);
  const [saving, setSaving] = useState(false);
  const [deletingName, setDeletingName] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [editingName, setEditingName] = useState<string | null>(null);
  const [form, setForm] = useState<RootStateForm>(defaultForm);
  const [search, setSearch] = useState("");
  const [canScrollHorizontally, setCanScrollHorizontally] = useState(false);
  const tableHostReference = useRef<HTMLDivElement | null>(null);

  const {
    data: loadedItems,
    loading: resourceLoading,
    error: resourceError,
    retry: reloadResource,
  } = useAsyncResource<RootStateDto[]>(
    async signal => {
      const response = await appConfigService.rootStateList();
      if (signal.aborted) {
        return [];
      }
      const operation = response.data;

      if (!operation.success) {
        const message = operation.message ?? "Не удалось загрузить RootState";
        throw new Error(message);
      }

      return Array.isArray(operation.data) ? operation.data : [];
    },
    [appConfigService]
  );

  useEffect(() => {
    if (loadedItems) {
      setItems(loadedItems);
    }
  }, [loadedItems]);

  const loadItems = useCallback(() => {
    setError("");
    reloadResource();
  }, [reloadResource]);

  useEffect(() => {
    if (!resourceError) {
      return;
    }

    const message = resourceError.message;
    setError(message);
    showToast({ success: false, message });
  }, [resourceError, showToast]);

  const normalizedSearch = search.trim().toLowerCase();

  const filteredItems = useMemo(() => {
    if (!normalizedSearch) {
      return items;
    }

    return items.filter(item =>
      SEARCH_FIELDS.some(field =>
        item[field]?.toLowerCase().includes(normalizedSearch)
      )
    );
  }, [items, normalizedSearch]);

  /**
   * AntD не даёт доступа к собственному скролл-контейнеру тела таблицы, а без
   * `tabindex` область с `overflow` недоступна с клавиатуры (WCAG 2.1.1).
   * Там же определяется, нужна ли подсказка про горизонтальную прокрутку.
   */
  useEffect(() => {
    const scroller =
      tableHostReference.current?.querySelector<HTMLElement>(".ant-table-body");

    if (!scroller) {
      setCanScrollHorizontally(false);
      return;
    }

    scroller.tabIndex = 0;
    scroller.setAttribute("role", "region");
    scroller.setAttribute(
      "aria-label",
      "Список RootState, прокручиваемая область"
    );

    const updateOverflow = () => {
      setCanScrollHorizontally(scroller.scrollWidth - scroller.clientWidth > 1);
    };

    updateOverflow();

    if (typeof ResizeObserver === "undefined") {
      return;
    }

    const observer = new ResizeObserver(updateOverflow);
    observer.observe(scroller);

    return () => observer.disconnect();
  }, [filteredItems.length, resourceLoading]);

  const resetForm = useCallback(() => {
    setForm(defaultForm);
    setEditingName(null);
  }, []);

  const handleEdit = (item: RootStateDto) => {
    setEditingName(item.name);
    setForm({
      name: item.name,
      value: item.value,
      description: item.description,
      typeDescription: item.typeDescription,
    });
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    const trimmedName = form.name.trim();

    if (!trimmedName) {
      showToast({
        success: false,
        message: "Имя RootState не может быть пустым",
      });
      return;
    }

    setSaving(true);
    setError("");

    try {
      let operation: OperationResult;

      if (editingName) {
        const response = await appConfigService.rootStateValuePartialUpdate(
          editingName,
          {
            value: form.value,
          }
        );
        operation = response.data;
      } else {
        const response = await appConfigService.rootStateCreate({
          name: trimmedName,
          value: form.value,
          description: form.description,
          typeDescription: form.typeDescription,
        });
        operation = response.data;
      }

      showToast(operation);

      if (operation.success) {
        resetForm();
        loadItems();
      }
    } catch (error_) {
      const message =
        error_ instanceof Error
          ? error_.message
          : editingName
            ? "Не удалось обновить значение RootState"
            : "Не удалось создать RootState";
      setError(message);
      showToast({ success: false, message });
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (name: string) => {
    if (!globalThis.confirm(`Удалить RootState '${name}'?`)) {
      return;
    }

    setDeletingName(name);
    setError("");

    try {
      const response = await appConfigService.rootStateDelete(name);
      const operation = response.data;
      showToast(operation);

      if (operation.success) {
        if (editingName === name) {
          resetForm();
        }
        loadItems();
      }
    } catch (error_) {
      const message =
        error_ instanceof Error
          ? error_.message
          : "Не удалось удалить RootState";
      setError(message);
      showToast({ success: false, message });
    } finally {
      setDeletingName(null);
    }
  };

  const columns: ColumnsType<RootStateDto> = useMemo(
    () => [
      {
        title: "Имя",
        dataIndex: "name",
        key: "name",
        width: 156,
        fixed: "left" as const,
        render: (text: string) => (
          <span className={styles.nameCell} title={text}>
            {text}
          </span>
        ),
      },
      {
        title: "Значение",
        dataIndex: "value",
        key: "value",
        width: 196,
        render: (text: string) => (
          <span className={styles.valueCell} title={text}>
            {text || "—"}
          </span>
        ),
      },
      {
        title: "Описание",
        dataIndex: "description",
        key: "description",
        width: 166,
        render: (text: string) => (
          <span className={styles.descriptionCell} title={text}>
            {text || "—"}
          </span>
        ),
      },
      {
        title: "Тип",
        dataIndex: "typeDescription",
        key: "typeDescription",
        width: 86,
        render: (text: string) => (
          <span className={styles.typeCell} title={text}>
            {text || "—"}
          </span>
        ),
      },
      {
        title: "Действия",
        key: "actions",
        width: 176,
        align: "right" as const,
        render: (_: unknown, record: RootStateDto) => (
          <div className={styles.actionsRight}>
            <Button
              size="small"
              onClick={() => handleEdit(record)}
              aria-label={`Изменить ${record.name}`}
            >
              Изменить
            </Button>
            <Button
              size="small"
              danger
              disabled={deletingName === record.name}
              onClick={() => void handleDelete(record.name)}
              aria-label={`Удалить ${record.name}`}
            >
              {deletingName === record.name ? "Удаление..." : "Удалить"}
            </Button>
          </div>
        ),
      },
    ],
    [deletingName]
  );

  const loading = resourceLoading;

  if (resourceError && items.length === 0) {
    return (
      <div className={styles.page}>
        <StateBlock.Error
          title="Ошибка загрузки RootState"
          subTitle={resourceError.message}
          extra={
            <Button onClick={loadItems} aria-label="Повторить загрузку">
              Повторить
            </Button>
          }
        />
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <h1>Управление RootState</h1>
        <Button onClick={() => void loadItems()}>Обновить</Button>
      </div>

      {!!error && (
        <Alert type="error" message={error} style={{ marginBottom: 12 }} />
      )}

      <Row gutter={[16, 16]}>
        <Col xs={24} xl={6}>
          <Card className={styles.card}>
            <h5 style={{ marginBottom: 0 }}>
              {editingName ? "Редактирование значения" : "Создание"}
            </h5>
            <form onSubmit={handleSubmit} style={{ marginTop: 16 }}>
              <div style={{ marginBottom: 12 }}>
                <label
                  htmlFor="rootstate-name"
                  style={{ display: "block", marginBottom: 4 }}
                >
                  Имя
                </label>
                <Input
                  id="rootstate-name"
                  value={form.name}
                  onChange={e =>
                    setForm(state => ({ ...state, name: e.target.value }))
                  }
                  placeholder="Например: feature-toggle"
                  disabled={!!editingName}
                />
              </div>

              <div style={{ marginBottom: 12 }}>
                <label
                  htmlFor="rootstate-value"
                  style={{ display: "block", marginBottom: 4 }}
                >
                  Значение
                </label>
                <Input.TextArea
                  id="rootstate-value"
                  rows={3}
                  value={form.value}
                  onChange={e =>
                    setForm(state => ({ ...state, value: e.target.value }))
                  }
                  placeholder="Введите значение"
                />
              </div>

              <div style={{ marginBottom: 12 }}>
                <label
                  htmlFor="rootstate-description"
                  style={{ display: "block", marginBottom: 4 }}
                >
                  Описание
                </label>
                <Input
                  id="rootstate-description"
                  value={form.description}
                  onChange={e =>
                    setForm(state => ({
                      ...state,
                      description: e.target.value,
                    }))
                  }
                  placeholder="Описание параметра"
                  disabled={!!editingName}
                />
              </div>

              <div style={{ marginBottom: 12 }}>
                <label
                  htmlFor="rootstate-type"
                  style={{ display: "block", marginBottom: 4 }}
                >
                  Type Description
                </label>
                <Input
                  id="rootstate-type"
                  value={form.typeDescription}
                  onChange={e =>
                    setForm(state => ({
                      ...state,
                      typeDescription: e.target.value,
                    }))
                  }
                  placeholder="Например: string"
                  disabled={!!editingName}
                />
              </div>

              <div className={styles.actions}>
                <Button type="primary" htmlType="submit" disabled={saving}>
                  {saving ? (
                    <>
                      <Spin size="small" style={{ marginRight: 8 }} />
                      Сохранение...
                    </>
                  ) : editingName ? (
                    "Обновить значение"
                  ) : (
                    "Создать"
                  )}
                </Button>

                {editingName && (
                  <Button type="default" onClick={resetForm}>
                    Отмена
                  </Button>
                )}
              </div>
            </form>
          </Card>
        </Col>

        <Col xs={24} xl={18}>
          <Card className={styles.card}>
            <div className={styles.tableHeader}>
              <div className={styles.tableTitle}>
                <h5 className={styles.tableHeading}>Список RootState</h5>
                <span className={styles.count} aria-live="polite">
                  {normalizedSearch
                    ? `Найдено ${filteredItems.length} из ${items.length}`
                    : `Всего ${items.length}`}
                </span>
              </div>
              <Input
                allowClear
                size="small"
                className={styles.searchInput}
                prefix={<Search size={14} aria-hidden="true" />}
                placeholder="Поиск по имени, значению, описанию"
                aria-label="Поиск по RootState"
                value={search}
                onChange={event => setSearch(event.target.value)}
                disabled={items.length === 0}
              />
            </div>
            {canScrollHorizontally && (
              <p className={styles.hint}>
                Таблица прокручивается внутри блока: заголовок и колонка «Имя»
                остаются на месте.
              </p>
            )}
            <div ref={tableHostReference}>
              {loading ? (
                <StateBlock.Loading message="Загрузка RootState..." />
              ) : items.length === 0 ? (
                <StateBlock.Empty description="RootState не найдены" />
              ) : (
                <DataTable<RootStateDto>
                  columns={columns}
                  dataSource={filteredItems}
                  rowKey="name"
                  size="small"
                  pagination={false}
                  className={styles.table}
                  scroll={TABLE_SCROLL}
                  emptyText="Ничего не найдено — измените поисковый запрос"
                />
              )}
            </div>
          </Card>
        </Col>
      </Row>
    </div>
  );
};

export default RootStatePage;
