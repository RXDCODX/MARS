import { RefreshCw, Trash2, Upload } from "lucide-react";
import { useId, useRef, useState } from "react";

import { Alert, Badge, Button, Card } from "@/components/ui";
import {
  MAX_COOKIE_FILE_BYTES,
  type MediaCookieProvider,
  type MediaCookieProviderHealthDto,
  type MediaCookieProviderStatusDto,
} from "@/shared/api/manual/youtubeCookies";

import {
  effectiveHealthVerdict,
  formatDateTime,
  formatFileSize,
  healthVerdictColor,
  healthVerdictLabel,
  type OperationFeedback,
  type ProviderAction,
  SOURCE_COLORS,
  sourceLabel,
  verificationLabel,
} from "../mediaCookiesUi";

interface MediaCookieProviderCardProperties {
  provider: MediaCookieProvider;
  title: string;
  status?: MediaCookieProviderStatusDto;
  health?: MediaCookieProviderHealthDto;
  healthLoading?: boolean;
  databaseAvailable: boolean;
  pending?: ProviderAction;
  feedback?: OperationFeedback;
  onUpload: (file: File) => Promise<boolean>;
  onRequestDelete: () => void;
  onVerify: () => Promise<void>;
}

const MediaCookieProviderCard = ({
  provider,
  title,
  status,
  health,
  healthLoading = false,
  databaseAvailable,
  pending,
  feedback,
  onUpload,
  onRequestDelete,
  onVerify,
}: MediaCookieProviderCardProperties) => {
  const headingId = useId();
  const inputId = `media-cookie-file-${provider}`;
  const hintId = `${inputId}-hint`;
  const errorId = `${inputId}-error`;
  const inputReference = useRef<HTMLInputElement>(null);
  const [selectedFile, setSelectedFile] = useState<File>();

  if (!status) {
    return (
      <Card data-testid={`media-cookie-provider-${provider}`}>
        <h2 id={headingId} className="m-0 text-[17px] font-semibold">
          {title}
        </h2>
        <p className="mt-2 mb-0 text-sm text-[var(--site-text-secondary)]">
          Сервис не вернул состояние cookies для этого провайдера.
        </p>
      </Card>
    );
  }

  const isBusy = pending !== undefined;
  const isTooLarge =
    selectedFile !== undefined && selectedFile.size > MAX_COOKIE_FILE_BYTES;
  const configured = status.configured;
  const source = sourceLabel(status.source);
  const verdict = health
    ? effectiveHealthVerdict(health.verdict, databaseAvailable)
    : undefined;
  const verdictLabel = health
    ? healthVerdictLabel(verdict)
    : healthLoading
      ? "Состояние загружается"
      : "Состояние неизвестно";
  const uploadLabel = configured ? "Заменить cookies" : "Загрузить cookies";
  const canUpload =
    databaseAvailable && !isBusy && selectedFile !== undefined && !isTooLarge;
  const canDelete = databaseAvailable && !isBusy && configured;
  const canVerify =
    databaseAvailable && !isBusy && (status.active || configured);

  const describedBy = [hintId, isTooLarge ? errorId : undefined]
    .filter(Boolean)
    .join(" ");

  const handleFileChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.currentTarget.files?.[0];

    setSelectedFile(file);
  };

  const handleUpload = async () => {
    if (!selectedFile || isTooLarge || !canUpload) {
      return;
    }

    const didSucceed = await onUpload(selectedFile);

    if (didSucceed) {
      setSelectedFile(undefined);
      if (inputReference.current) {
        inputReference.current.value = "";
      }
    }
  };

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
      className="h-full"
      data-testid={`media-cookie-provider-${provider}`}
      role="region"
      aria-labelledby={headingId}
      aria-busy={isBusy}
    >
      <div className="flex h-full flex-col gap-4">
        <header className="flex flex-col gap-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 id={headingId} className="m-0 text-[17px] font-semibold">
              {title}
            </h2>
            <div className="flex flex-wrap items-center gap-1.5">
              <Badge color={SOURCE_COLORS[status.source]}>{source}</Badge>
              <Badge
                color={health ? healthVerdictColor(verdict) : undefined}
                text={verdictLabel}
              />
            </div>
          </div>
          <p className="m-0 text-xs text-[var(--site-text-secondary)]">
            {status.active
              ? "Эти cookies сейчас используются сервисом."
              : "Cookies сейчас не используются сервисом."}
          </p>
        </header>

        <dl className="m-0 grid grid-cols-1 gap-x-4 gap-y-2 text-sm sm:grid-cols-2">
          <div>
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Cookies в файле
            </dt>
            <dd className="mt-0.5 mb-0 font-medium">{status.cookieCount}</dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Пробных треков
            </dt>
            <dd className="mt-0.5 mb-0 font-medium">
              {status.probeTargetCount}
            </dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Последняя проверка сохранённых cookies
            </dt>
            <dd className="mt-0.5 mb-0 font-medium">
              <span>{verificationLabel(status.verificationStatus)}</span>
              <span className="text-[var(--site-text-secondary)]"> · </span>
              {status.verifiedAt ? (
                <time dateTime={status.verifiedAt}>
                  {formatDateTime(status.verifiedAt)}
                </time>
              ) : (
                <span>—</span>
              )}
            </dd>
          </div>
          <div className="sm:col-span-2">
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Домены
            </dt>
            <dd className="mt-0.5 mb-0 break-words">
              {status.domains.length > 0 ? status.domains.join(", ") : "—"}
            </dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Обновлено
            </dt>
            <dd className="mt-0.5 mb-0">
              {status.updatedAt ? (
                <time dateTime={status.updatedAt}>
                  {formatDateTime(status.updatedAt)}
                </time>
              ) : (
                "—"
              )}
            </dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--site-text-secondary)]">
              Резервный файл окружения
            </dt>
            <dd className="mt-0.5 mb-0">
              {status.environmentFallbackConfigured
                ? "настроен"
                : "не настроен"}
            </dd>
          </div>
        </dl>

        {status.verificationMessage && (
          <p className="m-0 rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] px-3 py-2 text-xs leading-relaxed text-[var(--site-text-secondary)]">
            Сообщение проверки: {status.verificationMessage}
          </p>
        )}

        <div className="rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-3">
          <p className="m-0 text-sm leading-relaxed">
            Принимается только файл Netscape <code>cookies.txt</code> размером
            до 256 КБ. Содержимое файла не читается и не отображается в
            браузере: сервер сначала выполняет строгую живую проверку и
            сохраняет cookies только при её успехе.
          </p>
        </div>

        {!databaseAvailable && (
          <p className="m-0 text-xs text-[var(--site-text-secondary)]">
            Действия недоступны, пока хранилище управляемых cookies недоступно.
          </p>
        )}

        <div className="flex flex-col gap-1.5">
          <label
            htmlFor={inputId}
            className="text-sm font-medium text-[var(--site-text-primary)]"
          >
            Файл Netscape cookies.txt
          </label>
          <input
            ref={inputReference}
            id={inputId}
            type="file"
            accept=".txt,text/plain"
            onChange={handleFileChange}
            disabled={!databaseAvailable || isBusy}
            aria-describedby={describedBy}
            aria-invalid={isTooLarge || undefined}
            data-testid={`media-cookie-file-${provider}`}
            className="block w-full cursor-pointer text-sm text-[var(--site-text-secondary)] file:mr-3 file:cursor-pointer file:rounded-md file:border file:border-[var(--site-border-secondary)] file:bg-[var(--site-bg-card)] file:px-3 file:py-1.5 file:text-sm file:font-medium file:text-[var(--site-text-primary)] hover:file:bg-[var(--site-hover-bg)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] disabled:cursor-not-allowed disabled:opacity-60"
          />
          <p
            id={hintId}
            className="m-0 text-xs text-[var(--site-text-secondary)]"
          >
            Выберите файл cookies.txt, экспортированный из браузера в формате
            Netscape.
          </p>
          {selectedFile && (
            <p className="m-0 text-xs text-[var(--site-text-primary)]">
              Выбран файл:{" "}
              <span className="font-medium">{selectedFile.name}</span> ·{" "}
              {formatFileSize(selectedFile.size)}
            </p>
          )}
          {isTooLarge && selectedFile && (
            <p
              id={errorId}
              role="alert"
              className="m-0 text-xs text-[var(--site-text-danger)]"
            >
              Файл «{selectedFile.name}» больше 256 КБ (
              {formatFileSize(selectedFile.size)}). Выберите файл меньшего
              размера.
            </p>
          )}
        </div>

        <div className="flex flex-wrap gap-2">
          <Button
            type="primary"
            loading={pending === "upload"}
            disabled={!canUpload}
            onClick={() => void handleUpload()}
            aria-label={`${uploadLabel} ${title}`}
            icon={
              pending === "upload" ? undefined : (
                <Upload size={14} aria-hidden="true" />
              )
            }
          >
            {uploadLabel}
          </Button>
          <Button
            loading={pending === "verify"}
            disabled={!canVerify}
            onClick={() => void onVerify()}
            aria-label={`Проверить cookies ${title}`}
            icon={
              pending === "verify" ? undefined : (
                <RefreshCw size={14} aria-hidden="true" />
              )
            }
          >
            Проверить cookies
          </Button>
          <Button
            danger
            loading={pending === "delete"}
            disabled={!canDelete}
            onClick={onRequestDelete}
            aria-label={`Удалить cookies ${title}`}
            icon={
              pending === "delete" ? undefined : (
                <Trash2 size={14} aria-hidden="true" />
              )
            }
          >
            Удалить cookies
          </Button>
        </div>

        <p className="m-0 text-xs text-[var(--site-text-secondary)]">
          Перепроверка обновляет только статус проверки и не отключает активные
          cookies автоматически.
        </p>

        {feedback && (
          <div
            aria-live={feedback.kind === "error" ? "assertive" : "polite"}
            aria-atomic="true"
            data-testid={`media-cookie-feedback-${provider}`}
          >
            <Alert
              variant={alertVariant}
              showIcon
              title={feedback.title}
              description={feedback.message}
            />
          </div>
        )}
      </div>
    </Card>
  );
};

export default MediaCookieProviderCard;
