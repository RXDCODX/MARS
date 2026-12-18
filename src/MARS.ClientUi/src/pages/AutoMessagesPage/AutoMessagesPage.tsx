import { Alert, Button, Input, Popconfirm } from "antd";
import { Info, Pencil, RefreshCw, Search, Trash2 } from "lucide-react";
import { useMemo, useState } from "react";

import EmoteText from "@/components/EmoteText";
import { StateBlock } from "@/components/ui";
import {
  type AutoMessageDto,
  AutoMessages,
  type CreateAutoMessageRequest,
  type UpdateAutoMessageRequest,
} from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./AutoMessagesPage.module.scss";

const emptyMessage = "";
const maxMessageLength = 500;

const AutoMessagesPage: React.FC = () => {
  const { showToast } = useToastModal();
  const api = useMemo(() => new AutoMessages(defaultApiConfig), []);

  const [saving, setSaving] = useState(false);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [fieldError, setFieldError] = useState("");
  const [editingId, setEditingId] = useState<string | null>(null);
  const [message, setMessage] = useState(emptyMessage);
  const [query, setQuery] = useState("");

  const {
    data,
    loading,
    error: loadError,
    retry,
  } = useAsyncResource<AutoMessageDto[]>(async () => {
    try {
      const result = await api.autoMessagesList();
      if (result.data.success === false) {
        throw new Error(
          result.data.errorMessage ??
            result.data.message ??
            "Не удалось загрузить автосообщения"
        );
      }

      if (Array.isArray(result.data.result)) {
        return result.data.result;
      }

      return Array.isArray(result.data.data) ? result.data.data : [];
    } catch (error_) {
      const text =
        error_ instanceof Error
          ? error_.message
          : "Не удалось загрузить автосообщения";
      showToast({ success: false, message: text });
      throw error_;
    }
  }, [api, showToast]);

  const items = useMemo(() => data ?? [], [data]);
  const loadItems = retry;
  const trimmedMessage = message.trim();
  const isTooLong = message.length > maxMessageLength;
  const visibleItems = useMemo(() => {
    const needle = query.trim().toLowerCase();
    if (!needle) {
      return items;
    }

    return items.filter(item =>
      (item.message ?? "").toLowerCase().includes(needle)
    );
  }, [items, query]);

  const validationError =
    fieldError ||
    (isTooLong
      ? `Сообщение длиннее ${maxMessageLength} символов — сократите текст перед сохранением`
      : "");

  const resetForm = () => {
    setMessage(emptyMessage);
    setEditingId(null);
    setFieldError("");
  };

  const handleMessageChange = (value: string) => {
    setMessage(value);
    if (fieldError) {
      setFieldError("");
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!trimmedMessage) {
      const text = "Текст сообщения не может быть пустым";
      setFieldError(text);
      showToast({ success: false, message: text });
      return;
    }

    if (isTooLong) {
      const text = `Сообщение длиннее ${maxMessageLength} символов`;
      setFieldError(text);
      showToast({ success: false, message: text });
      return;
    }

    setSaving(true);
    setError("");
    setFieldError("");

    try {
      if (editingId) {
        const payload: UpdateAutoMessageRequest = { message: trimmedMessage };
        const result = await api.autoMessagesUpdate(editingId, payload);
        showToast(result.data);
      } else {
        const payload: CreateAutoMessageRequest = { message: trimmedMessage };
        const result = await api.autoMessagesCreate(payload);
        showToast(result.data);
      }

      resetForm();
      await loadItems();
    } catch (error_) {
      const text =
        error_ instanceof Error
          ? error_.message
          : editingId
            ? "Не удалось обновить автосообщение"
            : "Не удалось создать автосообщение";
      setError(text);
      showToast({ success: false, message: text });
    } finally {
      setSaving(false);
    }
  };

  const handleEdit = (item: AutoMessageDto) => {
    setEditingId(item.id);
    setMessage(item.message || emptyMessage);
    setError("");
    setFieldError("");
  };

  const handleDelete = async (id: string) => {
    setDeletingId(id);
    setError("");

    try {
      const result = await api.autoMessagesDelete(id);
      showToast(result.data);

      if (editingId === id) {
        resetForm();
      }

      await loadItems();
    } catch (error_) {
      const text =
        error_ instanceof Error
          ? error_.message
          : "Не удалось удалить автосообщение";
      setError(text);
      showToast({ success: false, message: text });
    } finally {
      setDeletingId(null);
    }
  };

  const isLoadingList = loading && items.length === 0;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div className={styles.titleBlock}>
          <h1>Управление автосообщениями</h1>
          <p className={styles.subtitle}>
            Фразы, которые бот отправляет в чат. Эмодзи 7TV, BTTV, FFZ и Twitch
            подставляются автоматически.
          </p>
        </div>
        <div className={styles.headerActions}>
          <Button
            icon={<RefreshCw size={16} aria-hidden="true" />}
            loading={loading}
            onClick={() => void loadItems()}
          >
            Обновить
          </Button>
        </div>
      </header>

      {!!error && (
        <Alert
          type="error"
          message={error}
          showIcon
          className={styles.pageAlert}
        />
      )}

      <div className={styles.layout}>
        <section className={styles.editorCard} aria-labelledby="editor-title">
          <div className={styles.cardHeader}>
            <h2 id="editor-title" className={styles.cardTitle}>
              {editingId ? "Редактирование" : "Создание"}
            </h2>
            {editingId && (
              <span className={styles.editingHint}>режим правки</span>
            )}
          </div>

          <form onSubmit={handleSubmit} className={styles.form} noValidate>
            <div className={styles.field}>
              <div className={styles.fieldLabelRow}>
                <label htmlFor="auto-message-text" className={styles.label}>
                  Текст сообщения
                </label>
                <span
                  className={`${styles.counter} ${
                    isTooLong ? styles.counterError : ""
                  }`}
                >
                  {message.length}/{maxMessageLength}
                </span>
              </div>
              <Input.TextArea
                id="auto-message-text"
                rows={5}
                value={message}
                onChange={event => handleMessageChange(event.target.value)}
                placeholder="Введите текст автосообщения"
                status={validationError ? "error" : undefined}
                aria-invalid={Boolean(validationError)}
                aria-describedby="auto-message-hint auto-message-error"
              />
              <p id="auto-message-hint" className={styles.hint}>
                <Info size={14} aria-hidden="true" />
                <span>
                  Эмодзи можно писать кодом:{" "}
                  <code className={styles.code}>pepeLaugh</code> или{" "}
                  <code className={styles.code}>:pepeLaugh:</code>
                </span>
              </p>
              {!!validationError && (
                <p
                  id="auto-message-error"
                  className={styles.fieldError}
                  role="alert"
                >
                  {validationError}
                </p>
              )}
            </div>

            <div
              className={styles.previewBlock}
              role="region"
              aria-label="Предпросмотр сообщения"
            >
              <span className={styles.previewLabel}>Предпросмотр</span>
              {trimmedMessage ? (
                <div className={styles.preview} aria-live="polite">
                  <EmoteText text={trimmedMessage} />
                </div>
              ) : (
                <div className={styles.previewPlaceholder}>
                  Здесь появится сообщение с эмодзи
                </div>
              )}
            </div>

            <div className={styles.actions}>
              <Button
                type="primary"
                htmlType="submit"
                loading={saving}
                disabled={isTooLong}
              >
                {editingId ? "Сохранить" : "Создать"}
              </Button>

              {editingId && (
                <Button type="default" onClick={resetForm} disabled={saving}>
                  Отмена
                </Button>
              )}
            </div>
          </form>
        </section>

        <section className={styles.listCard} aria-labelledby="list-title">
          <div className={styles.listHeader}>
            <div className={styles.cardHeader}>
              <h2 id="list-title" className={styles.cardTitle}>
                Список автосообщений
              </h2>
              <span className={styles.count} aria-live="polite">
                {visibleItems.length === items.length
                  ? items.length
                  : `${visibleItems.length} из ${items.length}`}
              </span>
            </div>
            <Input
              allowClear
              value={query}
              onChange={event => setQuery(event.target.value)}
              placeholder="Поиск по сообщениям"
              aria-label="Поиск по автосообщениям"
              prefix={<Search size={16} aria-hidden="true" />}
            />
          </div>

          {isLoadingList ? (
            <StateBlock.Loading />
          ) : loadError && items.length === 0 ? (
            <StateBlock.Error
              title="Не удалось загрузить автосообщения"
              subTitle={loadError.message}
              extra={
                <Button onClick={() => void loadItems()}>Повторить</Button>
              }
            />
          ) : items.length === 0 ? (
            <StateBlock.Empty description="Автосообщения не найдены" />
          ) : visibleItems.length === 0 ? (
            <StateBlock.Empty
              description={
                <div className={styles.searchEmpty}>
                  <span>По запросу ничего не найдено</span>
                  <Button type="link" onClick={() => setQuery("")}>
                    Сбросить поиск
                  </Button>
                </div>
              }
            />
          ) : (
            <ul className={styles.list}>
              {visibleItems.map(item => (
                <li key={item.id} className={styles.item}>
                  <div className={styles.itemBody}>
                    <p className={styles.itemMessage}>
                      <EmoteText text={item.message} />
                    </p>
                    <span className={styles.itemId} title={item.id}>
                      ID: {item.id}
                    </span>
                  </div>
                  <div className={styles.itemActions}>
                    <Button
                      size="small"
                      icon={<Pencil size={14} aria-hidden="true" />}
                      onClick={() => handleEdit(item)}
                    >
                      Изменить
                    </Button>
                    <Popconfirm
                      title="Удалить автосообщение?"
                      description="Это действие нельзя отменить."
                      okText="Удалить"
                      cancelText="Отмена"
                      okButtonProps={{ danger: true }}
                      disabled={deletingId === item.id}
                      onConfirm={() => handleDelete(item.id)}
                    >
                      <Button
                        size="small"
                        danger
                        icon={<Trash2 size={14} aria-hidden="true" />}
                        loading={deletingId === item.id}
                        disabled={deletingId === item.id}
                      >
                        Удалить
                      </Button>
                    </Popconfirm>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </div>
  );
};

export default AutoMessagesPage;
