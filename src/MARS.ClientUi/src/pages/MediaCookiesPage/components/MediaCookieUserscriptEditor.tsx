import { RotateCcw, Save, Undo2 } from "lucide-react";
import { Fragment, useId } from "react";

import { Alert, Badge, Button, Card, StateBlock } from "@/components/ui";
import type { CookieUserscriptDocumentDto } from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import {
  formatDateTime,
  formatFileSize,
  type OperationFeedback,
} from "../mediaCookiesUi";
import {
  MAX_USERSCRIPT_BYTES,
  USERSCRIPT_CONTEXT_PARAMETERS,
  type UserscriptDraftValidation,
} from "../userscriptUi";
import MediaCookieCodeEditor from "./MediaCookieCodeEditor";

interface MediaCookieUserscriptEditorProperties {
  activeDocument?: CookieUserscriptDocumentDto;
  loading: boolean;
  error?: Error;
  onRetry: () => void;
  draft: string;
  onDraftChange: (value: string) => void;
  validation: UserscriptDraftValidation;
  isDirty: boolean;
  saving: boolean;
  resetting: boolean;
  feedback?: OperationFeedback;
  onSave: () => void;
  onCancel: () => void;
  onReset: () => void;
}

const MediaCookieUserscriptEditor = ({
  activeDocument,
  loading,
  error,
  onRetry,
  draft,
  onDraftChange,
  validation,
  isDirty,
  saving,
  resetting,
  feedback,
  onSave,
  onCancel,
  onReset,
}: MediaCookieUserscriptEditorProperties) => {
  const headingId = useId();
  const helperId = useId();
  const countId = useId();
  const validationId = useId();
  const describedBy = [
    helperId,
    countId,
    validation.error ? validationId : undefined,
  ]
    .filter(Boolean)
    .join(" ");
  const canSave =
    activeDocument !== undefined &&
    isDirty &&
    validation.valid &&
    !saving &&
    !resetting;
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
      aria-busy={saving || resetting}
      data-testid="media-cookie-userscript-editor"
    >
      <section className="flex flex-col gap-4">
        <header className="flex flex-col gap-2">
          <div className="flex flex-wrap items-center gap-2">
            <h2 id={headingId} className="m-0 text-[17px] font-semibold">
              Редактируемое тело userscript
            </h2>
            {activeDocument && (
              <>
                <Badge color="blue">Ревизия {activeDocument.revision}</Badge>
                <Badge color={activeDocument.isBuiltin ? "gold" : undefined}>
                  {activeDocument.isBuiltin ? "Встроенная" : "Сохранённая"}
                </Badge>
                {activeDocument.isPinned && (
                  <Badge color="green">Стабильная</Badge>
                )}
              </>
            )}
          </div>
          {activeDocument && (
            <p className="m-0 text-xs text-[var(--site-text-secondary)]">
              {activeDocument.isBuiltin
                ? "Встроенная версия"
                : "Сохранённая версия"}{" "}
              · Ревизия {activeDocument.revision} · Обновлено:{" "}
              {activeDocument.updatedAtUtc ? (
                <time dateTime={activeDocument.updatedAtUtc}>
                  {formatDateTime(activeDocument.updatedAtUtc)}
                </time>
              ) : (
                "—"
              )}{" "}
              · Размер: {formatFileSize(activeDocument.sizeBytes)}
            </p>
          )}
        </header>

        {activeDocument ? (
          <>
            <p
              id={helperId}
              className="m-0 text-xs leading-relaxed text-[var(--site-text-secondary)]"
            >
              Код выполняется в браузере как userscript с правами
              Tampermonkey/GM (включая GM_cookie и GM_xmlhttpRequest) — не
              вставляйте чужой код. Доступные параметры контекста:{" "}
              {USERSCRIPT_CONTEXT_PARAMETERS.map((parameter, index) => (
                <Fragment key={parameter}>
                  {index > 0 ? ", " : ""}
                  <code className="rounded bg-[var(--site-bg-tertiary)] px-1 py-0.5 font-mono text-[11px] text-[var(--site-text-primary)]">
                    {parameter}
                  </code>
                </Fragment>
              ))}
              .
            </p>

            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-sm font-medium text-[var(--site-text-primary)]">
                Код userscript
              </span>
              <span
                role="status"
                aria-live="polite"
                data-testid="media-cookie-userscript-dirty"
                className={
                  isDirty
                    ? "text-xs font-medium text-[var(--site-text-warning)]"
                    : "text-xs text-[var(--site-text-secondary)]"
                }
              >
                {isDirty ? "Есть несохранённые изменения" : "Изменений нет"}
              </span>
            </div>

            <MediaCookieCodeEditor
              value={draft}
              onChange={onDraftChange}
              ariaLabel="Код userscript"
              ariaDescribedBy={describedBy}
              minHeight={340}
            />

            <div className="flex flex-col gap-1">
              <p
                id={countId}
                data-testid="media-cookie-userscript-size"
                className="m-0 text-xs text-[var(--site-text-secondary)]"
              >
                Символов: {validation.characters} · Байт: {validation.bytes} из{" "}
                {MAX_USERSCRIPT_BYTES}
              </p>
              {validation.error && (
                <p
                  id={validationId}
                  role="alert"
                  aria-live="assertive"
                  data-testid="media-cookie-userscript-validation"
                  className="m-0 text-xs font-medium text-[var(--site-text-danger)]"
                >
                  {validation.error}
                </p>
              )}
            </div>

            <div className="flex flex-wrap gap-2">
              <Button
                type="primary"
                loading={saving}
                disabled={!canSave}
                onClick={onSave}
                icon={
                  saving ? undefined : <Save size={14} aria-hidden="true" />
                }
              >
                Сохранить
              </Button>
              <Button
                disabled={!isDirty || saving || resetting}
                onClick={onCancel}
                icon={<Undo2 size={14} aria-hidden="true" />}
              >
                Отменить изменения
              </Button>
              <Button
                type="default"
                loading={resetting}
                disabled={saving || resetting}
                onClick={onReset}
                icon={
                  resetting ? undefined : (
                    <RotateCcw size={14} aria-hidden="true" />
                  )
                }
              >
                Сбросить к встроенному
              </Button>
            </div>

            {feedback && (
              <div
                aria-live={feedback.kind === "error" ? "assertive" : "polite"}
                aria-atomic="true"
                data-testid="media-cookie-userscript-feedback"
              >
                <Alert
                  variant={alertVariant}
                  showIcon
                  title={feedback.title}
                  description={feedback.message}
                />
              </div>
            )}
          </>
        ) : loading ? (
          <StateBlock.Loading description="Загрузка тела userscript..." />
        ) : error ? (
          <StateBlock.Error
            title="Не удалось загрузить userscript"
            subTitle={messageOf(error, "Неизвестная ошибка")}
            extra={<Button onClick={onRetry}>Повторить</Button>}
          />
        ) : (
          <StateBlock.Empty description="Тело userscript недоступно." />
        )}
      </section>
    </Card>
  );
};

export default MediaCookieUserscriptEditor;
