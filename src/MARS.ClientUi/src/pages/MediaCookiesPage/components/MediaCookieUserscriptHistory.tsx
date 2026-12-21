import { Modal } from "antd";
import { Eye, FolderOpen, Pin, PinOff, RotateCcw } from "lucide-react";
import { useCallback, useEffect, useId, useRef, useState } from "react";

import { Alert, Badge, Button, Card, StateBlock } from "@/components/ui";
import type {
  CookieUserscriptDocumentDto,
  CookieUserscriptRevisionDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import {
  formatDateTime,
  formatFileSize,
  type OperationFeedback,
} from "../mediaCookiesUi";
import MediaCookieCodeEditor from "./MediaCookieCodeEditor";

interface MediaCookieUserscriptHistoryProperties {
  api: YouTubeCookiesApi;
  /** Меняется после сохранения или сброса, чтобы перечитать список ревизий. */
  refreshKey: number;
  onLoadRevision: (document: CookieUserscriptDocumentDto) => void;
  onRestored: (document: CookieUserscriptDocumentDto) => void;
  onRevisionUpdated: (revision: CookieUserscriptRevisionDto) => void;
}

type PendingAction = {
  revision: number;
  action: "view" | "load" | "pin";
};

type ViewState = {
  revision: number;
  loading: boolean;
  document?: CookieUserscriptDocumentDto;
  error?: Error;
};

const MediaCookieUserscriptHistory = ({
  api,
  refreshKey,
  onLoadRevision,
  onRestored,
  onRevisionUpdated,
}: MediaCookieUserscriptHistoryProperties) => {
  const headingId = useId();
  const [revisions, setRevisions] = useState<CookieUserscriptRevisionDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<Error>();
  const [reloadKey, setReloadKey] = useState(0);
  const [pendingAction, setPendingAction] = useState<PendingAction>();
  const [feedback, setFeedback] = useState<OperationFeedback>();
  const [viewState, setViewState] = useState<ViewState>();
  const [restoreTarget, setRestoreTarget] =
    useState<CookieUserscriptRevisionDto>();
  const [restorePending, setRestorePending] = useState(false);
  const [restoreError, setRestoreError] = useState<string>();
  const viewRequestIdReference = useRef(0);

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;

    setLoading(true);
    setLoadError(undefined);

    const load = async () => {
      try {
        const envelope = await api.getUserscriptRevisions({
          signal: controller.signal,
        });

        if (!isActive) {
          return;
        }

        if (!envelope.success || !Array.isArray(envelope.result)) {
          throw new Error(
            envelope.errorMessage?.trim() ||
              "Сервис не вернул историю ревизий userscript."
          );
        }

        setRevisions(envelope.result);
      } catch (error) {
        if (!isActive || controller.signal.aborted) {
          return;
        }

        setLoadError(error instanceof Error ? error : new Error(String(error)));
      } finally {
        if (isActive && !controller.signal.aborted) {
          setLoading(false);
        }
      }
    };

    void load();

    return () => {
      isActive = false;
      controller.abort();
    };
  }, [api, refreshKey, reloadKey]);

  const closeView = useCallback(() => {
    viewRequestIdReference.current += 1;
    setViewState(undefined);
    setPendingAction(current =>
      current?.action === "view" ? undefined : current
    );
  }, []);

  const openRevisionView = useCallback(
    async (revision: number) => {
      const requestId = ++viewRequestIdReference.current;

      setPendingAction({ revision, action: "view" });
      setViewState({ revision, loading: true });

      try {
        const envelope = await api.getUserscriptRevision(revision);

        if (requestId !== viewRequestIdReference.current) {
          return;
        }

        if (!envelope.success || !envelope.result) {
          setViewState({
            revision,
            loading: false,
            error: new Error(
              envelope.errorMessage?.trim() ||
                "Сервис не вернул содержимое ревизии."
            ),
          });
          return;
        }

        setViewState({ revision, loading: false, document: envelope.result });
      } catch (error) {
        if (requestId !== viewRequestIdReference.current) {
          return;
        }

        setViewState({
          revision,
          loading: false,
          error: error instanceof Error ? error : new Error(String(error)),
        });
      } finally {
        if (requestId === viewRequestIdReference.current) {
          setPendingAction(current =>
            current?.revision === revision && current.action === "view"
              ? undefined
              : current
          );
        }
      }
    },
    [api]
  );

  const handleLoadIntoEditor = useCallback(
    async (revision: CookieUserscriptRevisionDto) => {
      if (pendingAction || restorePending) {
        return;
      }

      setPendingAction({ revision: revision.revision, action: "load" });
      setFeedback(undefined);

      try {
        const envelope = await api.getUserscriptRevision(revision.revision);

        if (!envelope.success || !envelope.result) {
          setFeedback({
            kind: "error",
            title: "Не удалось загрузить ревизию",
            message:
              envelope.errorMessage?.trim() ||
              "Сервис не вернул содержимое ревизии.",
          });
          return;
        }

        onLoadRevision(envelope.result);
      } catch (error) {
        setFeedback({
          kind: "error",
          title: "Не удалось загрузить ревизию",
          message: messageOf(
            error,
            "Не удалось выполнить запрос к сервису cookies."
          ),
        });
      } finally {
        setPendingAction(undefined);
      }
    },
    [api, onLoadRevision, pendingAction, restorePending]
  );

  const handleTogglePin = useCallback(
    async (revision: CookieUserscriptRevisionDto) => {
      if (pendingAction || restorePending) {
        return;
      }

      const isNextPinned = !revision.isPinned;

      setPendingAction({ revision: revision.revision, action: "pin" });
      setFeedback(undefined);

      try {
        const envelope = await api.setUserscriptRevisionPinned(
          revision.revision,
          isNextPinned
        );

        if (!envelope.success || !envelope.result) {
          setFeedback({
            kind: "error",
            title: isNextPinned
              ? "Не удалось закрепить ревизию"
              : "Не удалось открепить ревизию",
            message:
              envelope.errorMessage?.trim() ||
              "Сервис не подтвердил изменение закрепления.",
          });
          return;
        }

        setReloadKey(value => value + 1);
        onRevisionUpdated(envelope.result);
        setFeedback({
          kind: "success",
          title: isNextPinned ? "Ревизия закреплена" : "Ревизия откреплена",
          message: isNextPinned
            ? `Ревизия ${revision.revision} не будет удалена автоматически.`
            : `Ревизия ${revision.revision} больше не закреплена: она может исчезнуть при следующем сохранении, если выйдет за пределы последних 10.`,
        });
      } catch (error) {
        setFeedback({
          kind: "error",
          title: isNextPinned
            ? "Не удалось закрепить ревизию"
            : "Не удалось открепить ревизию",
          message: messageOf(
            error,
            "Не удалось выполнить запрос к сервису cookies."
          ),
        });
      } finally {
        setPendingAction(undefined);
      }
    },
    [api, onRevisionUpdated, pendingAction, restorePending]
  );

  const handleConfirmRestore = async () => {
    if (!restoreTarget || restorePending) {
      return;
    }

    setRestorePending(true);
    setRestoreError(undefined);

    try {
      const envelope = await api.restoreUserscriptRevision(
        restoreTarget.revision
      );

      if (!envelope.success || !envelope.result) {
        setRestoreError(
          envelope.errorMessage?.trim() ||
            "Сервис не вернул восстановленную ревизию."
        );
        return;
      }

      const restored = envelope.result;

      setRestoreTarget(undefined);
      setReloadKey(value => value + 1);
      setFeedback({
        kind: "success",
        title: "Ревизия восстановлена",
        message: `Активное тело userscript заменено, создана ревизия ${restored.revision}.`,
      });
      onRestored(restored);
    } catch (error) {
      setRestoreError(
        messageOf(error, "Не удалось выполнить запрос к сервису cookies.")
      );
    } finally {
      setRestorePending(false);
    }
  };

  const busy = pendingAction !== undefined || restorePending;
  const alertVariant =
    feedback?.kind === "error"
      ? "danger"
      : feedback?.kind === "warning"
        ? "warning"
        : feedback?.kind === "success"
          ? "success"
          : "info";

  return (
    <Card
      role="region"
      aria-labelledby={headingId}
      data-testid="media-cookie-userscript-history"
    >
      <section className="flex flex-col gap-4">
        <header>
          <h2 id={headingId} className="m-0 text-[17px] font-semibold">
            История ревизий
          </h2>
          <p className="mt-1 mb-0 text-xs leading-relaxed text-[var(--site-text-secondary)]">
            Хранятся все закреплённые ревизии и 10 последних незакреплённых.
            Закреплённая ревизия не удаляется автоматически. Снятие закрепления
            не удаляет ревизию сразу — она может исчезнуть при следующем
            сохранении, если выйдет за пределы последних 10.
          </p>
        </header>

        {loading && revisions.length === 0 ? (
          <StateBlock.Loading description="Загрузка истории ревизий..." />
        ) : loadError && revisions.length === 0 ? (
          <StateBlock.Error
            title="Не удалось загрузить историю ревизий"
            subTitle={messageOf(loadError, "Неизвестная ошибка")}
            extra={
              <Button onClick={() => setReloadKey(value => value + 1)}>
                Повторить
              </Button>
            }
          />
        ) : revisions.length === 0 ? (
          <StateBlock.Empty description="Сохранённых ревизий пока нет." />
        ) : (
          <>
            {loadError && (
              <Alert
                variant="warning"
                showIcon
                role="alert"
                title="Не удалось обновить историю ревизий"
                description={messageOf(loadError, "Неизвестная ошибка")}
                action={
                  <Button
                    size="sm"
                    onClick={() => setReloadKey(value => value + 1)}
                  >
                    Повторить
                  </Button>
                }
              />
            )}
            <ul
              className="m-0 flex list-none flex-col gap-2 p-0"
              aria-busy={loading}
              data-testid="media-cookie-userscript-revisions"
            >
              {revisions.map(revision => (
                <li
                  key={revision.revision}
                  data-testid={`media-cookie-revision-${revision.revision}`}
                  className="rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-card)] p-3"
                >
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div className="flex min-w-0 flex-col gap-1">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <strong className="text-sm font-semibold text-[var(--site-text-primary)]">
                          Ревизия {revision.revision}
                        </strong>
                        {revision.isActive && (
                          <Badge color="blue">Текущая</Badge>
                        )}
                        {revision.isPinned && (
                          <Badge color="green">Стабильная</Badge>
                        )}
                      </div>
                      <p className="m-0 text-xs text-[var(--site-text-secondary)]">
                        Создана:{" "}
                        <time dateTime={revision.createdAtUtc}>
                          {formatDateTime(revision.createdAtUtc)}
                        </time>{" "}
                        · Размер: {formatFileSize(revision.sizeBytes)}
                      </p>
                    </div>
                    <div className="flex flex-wrap gap-1.5">
                      <Button
                        size="sm"
                        type="default"
                        disabled={
                          busy &&
                          !(
                            pendingAction?.revision === revision.revision &&
                            pendingAction.action === "view"
                          )
                        }
                        loading={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action === "view"
                        }
                        onClick={() => void openRevisionView(revision.revision)}
                        aria-label={`Просмотреть ревизию ${revision.revision}`}
                        icon={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action === "view" ? undefined : (
                            <Eye size={14} aria-hidden="true" />
                          )
                        }
                      >
                        Просмотреть
                      </Button>
                      <Button
                        size="sm"
                        type="default"
                        disabled={busy}
                        loading={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action === "load"
                        }
                        onClick={() => void handleLoadIntoEditor(revision)}
                        aria-label={`Загрузить ревизию ${revision.revision} в редактор`}
                        icon={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action === "load" ? undefined : (
                            <FolderOpen size={14} aria-hidden="true" />
                          )
                        }
                      >
                        Загрузить в редактор
                      </Button>
                      <Button
                        size="sm"
                        type="default"
                        disabled={busy}
                        loading={
                          restorePending &&
                          restoreTarget?.revision === revision.revision
                        }
                        onClick={() => {
                          setRestoreError(undefined);
                          setRestoreTarget(revision);
                        }}
                        aria-label={`Восстановить ревизию ${revision.revision}`}
                        icon={
                          restorePending &&
                          restoreTarget?.revision ===
                            revision.revision ? undefined : (
                            <RotateCcw size={14} aria-hidden="true" />
                          )
                        }
                      >
                        Восстановить
                      </Button>
                      <Button
                        size="sm"
                        type="default"
                        disabled={busy}
                        loading={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action === "pin"
                        }
                        onClick={() => void handleTogglePin(revision)}
                        aria-label={`${revision.isPinned ? "Открепить" : "Закрепить"} ревизию ${revision.revision}`}
                        icon={
                          pendingAction?.revision === revision.revision &&
                          pendingAction.action ===
                            "pin" ? undefined : revision.isPinned ? (
                            <PinOff size={14} aria-hidden="true" />
                          ) : (
                            <Pin size={14} aria-hidden="true" />
                          )
                        }
                      >
                        {revision.isPinned ? "Открепить" : "Закрепить"}
                      </Button>
                    </div>
                  </div>
                </li>
              ))}
            </ul>
          </>
        )}

        {feedback && (
          <div
            aria-live={feedback.kind === "error" ? "assertive" : "polite"}
            aria-atomic="true"
            data-testid="media-cookie-userscript-history-feedback"
          >
            <Alert
              variant={alertVariant}
              showIcon
              title={feedback.title}
              description={feedback.message}
            />
          </div>
        )}
      </section>

      <Modal
        open={viewState !== undefined}
        onCancel={closeView}
        title={`Ревизия ${viewState?.revision ?? ""}`}
        centered
        destroyOnHidden
        width={760}
        footer={
          <div className="flex justify-end">
            <Button onClick={closeView}>Закрыть</Button>
          </div>
        }
      >
        {viewState?.loading && (
          <StateBlock.Loading
            description={`Загрузка ревизии ${viewState.revision}...`}
          />
        )}
        {viewState?.error && (
          <StateBlock.Error
            title={`Не удалось загрузить ревизию ${viewState.revision}`}
            subTitle={messageOf(viewState.error, "Неизвестная ошибка")}
            extra={
              <Button onClick={() => void openRevisionView(viewState.revision)}>
                Повторить
              </Button>
            }
          />
        )}
        {viewState?.document && (
          <div className="flex flex-col gap-3">
            <p className="m-0 text-xs text-[var(--site-text-secondary)]">
              Ревизия {viewState.document.revision} ·{" "}
              {viewState.document.isBuiltin ? "Встроенная" : "Сохранённая"} ·
              Размер: {formatFileSize(viewState.document.sizeBytes)}
              {viewState.document.updatedAtUtc && (
                <>
                  {" "}
                  · Обновлено:{" "}
                  <time dateTime={viewState.document.updatedAtUtc}>
                    {formatDateTime(viewState.document.updatedAtUtc)}
                  </time>
                </>
              )}
            </p>
            <MediaCookieCodeEditor
              value={viewState.document.content}
              readOnly
              ariaLabel={`Содержимое ревизии ${viewState.revision}`}
              minHeight={260}
            />
          </div>
        )}
      </Modal>

      <Modal
        open={restoreTarget !== undefined}
        onCancel={
          restorePending
            ? undefined
            : () => {
                setRestoreTarget(undefined);
                setRestoreError(undefined);
              }
        }
        title={`Восстановить ревизию ${restoreTarget?.revision ?? ""}?`}
        centered
        destroyOnHidden
        closable={!restorePending}
        footer={
          <div className="flex justify-end gap-2">
            <Button
              disabled={restorePending}
              onClick={() => {
                setRestoreTarget(undefined);
                setRestoreError(undefined);
              }}
            >
              Отмена
            </Button>
            <Button
              type="primary"
              loading={restorePending}
              onClick={() => void handleConfirmRestore()}
            >
              Восстановить
            </Button>
          </div>
        }
      >
        <div className="flex flex-col gap-3 text-sm leading-relaxed">
          <p className="m-0">
            Активное тело userscript будет заменено содержимым ревизии{" "}
            {restoreTarget?.revision}. Сервис создаст новую ревизию; текущую
            версию можно будет восстановить из истории.
          </p>
          {restoreError && (
            <div aria-live="assertive" aria-atomic="true">
              <Alert
                variant="danger"
                showIcon
                role="alert"
                title="Не удалось восстановить ревизию"
                description={restoreError}
              />
            </div>
          )}
        </div>
      </Modal>
    </Card>
  );
};

export default MediaCookieUserscriptHistory;
