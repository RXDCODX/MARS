import { RefreshCw } from "lucide-react";
import { useCallback, useId, useState } from "react";

import { Alert, Badge, Button, Card, StateBlock } from "@/components/ui";
import type {
  MediaCookieHealthLastSyncDto,
  MediaCookieProvider,
  MediaCookieProviderHealthDto,
  MediaCookiesHealthDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import {
  formatDateTime,
  type OperationFeedback,
  PROVIDER_DEFINITIONS,
} from "../mediaCookiesUi";
import { logLevelLabel } from "../userscriptUi";
import MediaCookieUserscriptLoaderCard from "./MediaCookieUserscriptLoaderCard";

interface UserscriptCapabilityDefinition {
  key: string;
  label: string;
  required: boolean;
}

/** Права Tampermonkey, которые запрашивает userscript; ключи из health. */
const USERSCRIPT_CAPABILITY_DEFINITIONS: readonly UserscriptCapabilityDefinition[] =
  [
    {
      key: "gm-cookie",
      label: "GM_cookie (доступ к cookies)",
      required: true,
    },
    {
      key: "gm-xmlhttp-request",
      label: "GM_xmlhttpRequest (запросы к MARS)",
      required: true,
    },
    {
      key: "gm-get-value",
      label: "GM_getValue (чтение настроек)",
      required: true,
    },
    {
      key: "gm-set-value",
      label: "GM_setValue (запись настроек)",
      required: true,
    },
    {
      key: "gm-notification",
      label: "GM_notification",
      required: false,
    },
    {
      key: "gm-register-menu-command",
      label: "GM_registerMenuCommand",
      required: false,
    },
    {
      key: "unsafe-window",
      label: "unsafeWindow",
      required: false,
    },
  ];

export interface MediaCookieUserscriptPanelProperties {
  api: YouTubeCookiesApi;
  health?: MediaCookiesHealthDto;
  loading: boolean;
  error?: Error;
  onRetry: () => void;
  onRefresh: () => void;
}

type RequestAction = "sync" | "ping";
type RequestingMap = Partial<Record<MediaCookieProvider, RequestAction>>;
type FeedbackMap = Partial<Record<MediaCookieProvider, OperationFeedback>>;

const secondaryText = "text-[var(--site-text-secondary)]";

const syncComparisonLabel = (
  matchesStoredJar: boolean | null | undefined
): string => {
  if (matchesStoredJar === true) {
    return "Совпадает с сохранённым";
  }

  if (matchesStoredJar === false) {
    return "Отличается от сохранённого";
  }

  return "Сравнение недоступно";
};

const loaderVersionView = (
  loaderVersion: string | undefined,
  latestLoaderVersion: string | undefined,
  isLoaderOutdated: boolean
): { badgeColor?: string; badgeText: string; description: string } => {
  if (loaderVersion) {
    if (isLoaderOutdated) {
      return {
        badgeColor: "gold",
        badgeText: "устарела",
        description: `Установлена ${loaderVersion}, актуальная ${latestLoaderVersion || "не сообщается"} — обновите userscript.`,
      };
    }

    return {
      badgeColor: "green",
      badgeText: "актуальна",
      description: `Версия загрузчика: ${loaderVersion}.`,
    };
  }

  return {
    badgeText: "версия не сообщается",
    description: "Версия загрузчика не сообщается.",
  };
};

const feedbackVariant = (kind: OperationFeedback["kind"]) => {
  switch (kind) {
    case "error": {
      return "danger" as const;
    }
    case "warning": {
      return "warning" as const;
    }
    case "success": {
      return "success" as const;
    }
    default: {
      return "info" as const;
    }
  }
};

const LastSyncDetails = ({
  lastSync,
  provider,
}: {
  lastSync?: MediaCookieHealthLastSyncDto | null;
  provider: MediaCookieProvider;
}) => {
  if (!lastSync) {
    return (
      <p className={`m-0 text-sm ${secondaryText}`}>
        Синхронизаций из userscript ещё не было.
      </p>
    );
  }

  return (
    <div
      className="rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-xs"
      data-testid={`media-cookie-userscript-last-sync-${provider}`}
    >
      <p className="m-0 font-medium text-[var(--site-text-primary)]">
        Последняя синхронизация
      </p>
      <p className="mt-1 mb-0">
        Время:{" "}
        <time dateTime={lastSync.occurredAtUtc}>
          {formatDateTime(lastSync.occurredAtUtc)}
        </time>
      </p>
      <p className="mt-1 mb-0">
        Исход: <span>{lastSync.outcome || "—"}</span> · Cookies:{" "}
        <span>{lastSync.cookieCount ?? "—"}</span> · Ревизия:{" "}
        <span>
          {lastSync.revision === null || lastSync.revision === undefined
            ? "—"
            : `#${lastSync.revision}`}
        </span>
      </p>
      <p className="mt-1 mb-0 whitespace-pre-wrap break-words">
        {lastSync.message || "—"}
      </p>
      <p className="mt-1 mb-0 font-medium">
        {syncComparisonLabel(lastSync.matchesStoredJar)}
      </p>
    </div>
  );
};

interface UserscriptProviderCardProperties {
  provider: MediaCookieProvider;
  title: string;
  providerHealth?: MediaCookieProviderHealthDto;
  requesting?: RequestAction;
  feedback?: OperationFeedback;
  onRequestSync: () => void;
  onRequestPing: () => void;
}

const UserscriptProviderCard = ({
  provider,
  title,
  providerHealth,
  requesting,
  feedback,
  onRequestSync,
  onRequestPing,
}: UserscriptProviderCardProperties) => {
  const headingId = useId();
  const userscript = providerHealth?.userscript;

  if (!userscript) {
    return (
      <Card data-testid={`media-cookie-userscript-card-${provider}`}>
        <section aria-labelledby={headingId} className="flex flex-col gap-2">
          <h3 id={headingId} className="m-0 text-[15px] font-semibold">
            {title}
          </h3>
          <p className={`m-0 text-sm ${secondaryText}`}>
            Сервис не вернул состояние userscript для этого провайдера.
          </p>
        </section>
      </Card>
    );
  }

  const loaderVersion = userscript.loaderVersion?.trim();
  const latestLoaderVersion = userscript.latestLoaderVersion?.trim();
  const scriptRevision = userscript.scriptRevision;
  const activeScriptRevision = userscript.activeScriptRevision;
  const hasRevisionData =
    scriptRevision !== null && scriptRevision !== undefined;
  const hasActiveRevision =
    activeScriptRevision !== null && activeScriptRevision !== undefined;
  const isRevisionMismatch =
    hasRevisionData &&
    hasActiveRevision &&
    scriptRevision !== activeScriptRevision;
  const capabilities = userscript.capabilities;
  const hasCapabilities = capabilities !== null && capabilities !== undefined;
  const capabilityAvailability = new Map(
    (capabilities ?? []).map(item => [item.key, item.available])
  );
  const missingRequired = hasCapabilities
    ? USERSCRIPT_CAPABILITY_DEFINITIONS.filter(
        definition =>
          definition.required &&
          capabilityAvailability.get(definition.key) !== true
      )
    : [];
  const isSyncPending = userscript.syncRequestPending === true;
  const isPingPending = userscript.pingPending === true;
  const isSyncBusy = requesting === "sync" || isSyncPending;
  const isPingBusy = requesting === "ping" || isPingPending;
  const loaderVersionDetails = loaderVersionView(
    loaderVersion,
    latestLoaderVersion,
    userscript.loaderOutdated
  );

  return (
    <Card data-testid={`media-cookie-userscript-card-${provider}`}>
      <section aria-labelledby={headingId} className="flex flex-col gap-3">
        <header className="flex flex-wrap items-center justify-between gap-2">
          <h3 id={headingId} className="m-0 text-[15px] font-semibold">
            {title}
          </h3>
          <Badge
            color={userscript.isOnline ? "green" : "red"}
            text={userscript.isOnline ? "На связи" : "Нет связи"}
            data-testid={`media-cookie-userscript-online-${provider}`}
          />
        </header>

        <div className="flex flex-col gap-1.5 text-sm">
          {userscript.lastSeenAtUtc ? (
            <p className="m-0">
              Последняя активность:{" "}
              <time dateTime={userscript.lastSeenAtUtc}>
                {formatDateTime(userscript.lastSeenAtUtc)}
              </time>
              {userscript.lastSeenKind ? ` · ${userscript.lastSeenKind}` : ""}
            </p>
          ) : (
            <p className={`m-0 ${secondaryText}`}>Сигналов ещё не было.</p>
          )}

          <div className="flex flex-wrap items-center gap-2">
            <Badge
              color={loaderVersionDetails.badgeColor}
              text={loaderVersionDetails.badgeText}
            />
            <span className={secondaryText}>
              {loaderVersionDetails.description}
            </span>
          </div>

          <p className="m-0">
            {isRevisionMismatch
              ? `Ревизия скрипта #${scriptRevision} отличается от активной #${activeScriptRevision}.`
              : hasRevisionData && hasActiveRevision
                ? `Ревизия скрипта #${scriptRevision} совпадает с активной.`
                : hasRevisionData
                  ? `Ревизия скрипта #${scriptRevision}; активная ревизия не сообщается.`
                  : hasActiveRevision
                    ? `Ревизия скрипта не сообщается (активная #${activeScriptRevision}).`
                    : "Ревизия скрипта не сообщается."}
          </p>

          {isRevisionMismatch && (
            <Alert
              variant="warning"
              showIcon
              role="alert"
              data-testid={`media-cookie-userscript-revision-warning-${provider}`}
              title="Ревизия скрипта устарела"
              description={`Установлена #${scriptRevision}, активная #${activeScriptRevision} — обновите userscript или перезагрузите страницу провайдера.`}
            />
          )}
        </div>

        <div className="flex flex-col gap-2 text-sm">
          <p className="m-0 font-medium">Права userscript</p>
          {hasCapabilities ? (
            <>
              <ul
                className="m-0 flex list-none flex-col gap-1 p-0"
                data-testid={`media-cookie-userscript-capabilities-${provider}`}
              >
                {USERSCRIPT_CAPABILITY_DEFINITIONS.map(definition => {
                  const isAvailable =
                    capabilityAvailability.get(definition.key) === true;

                  return (
                    <li
                      key={definition.key}
                      className="flex flex-wrap items-baseline gap-1.5"
                      data-testid={`media-cookie-userscript-capability-${provider}-${definition.key}`}
                    >
                      <span
                        aria-hidden="true"
                        className={
                          isAvailable
                            ? "font-semibold text-[var(--site-text-success)]"
                            : "font-semibold text-[var(--site-text-danger)]"
                        }
                      >
                        {isAvailable ? "✓" : "✗"}
                      </span>
                      <span className="min-w-0 break-words">
                        {definition.label}
                      </span>
                      {definition.required && (
                        <span className={`text-xs ${secondaryText}`}>
                          · обязательное
                        </span>
                      )}
                      <span className="sr-only">
                        {isAvailable ? "доступно" : "недоступно"}
                      </span>
                    </li>
                  );
                })}
              </ul>
              {missingRequired.length > 0 && (
                <Alert
                  variant="warning"
                  showIcon
                  role="alert"
                  data-testid={`media-cookie-userscript-missing-capabilities-${provider}`}
                  title="Не хватает обязательных прав"
                  description={`Не хватает прав: ${missingRequired
                    .map(item => item.label)
                    .join(", ")}.`}
                />
              )}
            </>
          ) : (
            <p className={`m-0 ${secondaryText}`}>
              Права ещё не переданы скриптом — обновите userscript или откройте
              страницу с ним.
            </p>
          )}
        </div>

        <div className="flex flex-col gap-2">
          <div className="flex flex-wrap gap-2">
            <Button
              size="sm"
              type="primary"
              loading={requesting === "sync"}
              disabled={requesting !== undefined || isSyncPending}
              onClick={onRequestSync}
            >
              Синхронизировать cookies
            </Button>
            <Button
              size="sm"
              type="default"
              loading={requesting === "ping"}
              disabled={requesting !== undefined || isPingPending}
              onClick={onRequestPing}
            >
              Проверить связь и права
            </Button>
          </div>
          {isSyncBusy && (
            <p
              role="status"
              aria-live="polite"
              data-testid={`media-cookie-userscript-sync-pending-${provider}`}
              className={`m-0 text-xs ${secondaryText}`}
            >
              {isSyncPending
                ? "Запрос отправлен, ждём скрипт…"
                : "Отправляем запрос синхронизации…"}
            </p>
          )}
          {isPingBusy && (
            <p
              role="status"
              aria-live="polite"
              data-testid={`media-cookie-userscript-ping-pending-${provider}`}
              className={`m-0 text-xs ${secondaryText}`}
            >
              {isPingPending
                ? "Проверяем связь и права…"
                : "Отправляем запрос проверки…"}
            </p>
          )}
        </div>

        {feedback && (
          <div aria-live="polite">
            <Alert
              variant={feedbackVariant(feedback.kind)}
              showIcon
              role="alert"
              data-testid={`media-cookie-userscript-feedback-${provider}`}
              title={feedback.title}
              description={feedback.message}
            />
          </div>
        )}

        <LastSyncDetails
          lastSync={providerHealth?.lastSync}
          provider={provider}
        />

        {userscript.lastClientLog && (
          <div
            className="rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-xs"
            data-testid={`media-cookie-userscript-client-log-${provider}`}
          >
            <p className={`m-0 ${secondaryText}`}>
              Последний client-log:{" "}
              <time dateTime={userscript.lastClientLog.occurredAtUtc}>
                {formatDateTime(userscript.lastClientLog.occurredAtUtc)}
              </time>{" "}
              · {logLevelLabel(userscript.lastClientLog.level)} ·{" "}
              {userscript.lastClientLog.action}
            </p>
            <p className="mt-1 mb-0 break-words">
              {userscript.lastClientLog.message}
            </p>
          </div>
        )}
      </section>
    </Card>
  );
};

const MediaCookieUserscriptPanel = ({
  api,
  health,
  loading,
  error,
  onRetry,
  onRefresh,
}: MediaCookieUserscriptPanelProperties) => {
  const headingId = useId();
  const [requesting, setRequesting] = useState<RequestingMap>({});
  const [feedback, setFeedback] = useState<FeedbackMap>({});

  const runRequest = useCallback(
    async (provider: MediaCookieProvider, action: RequestAction) => {
      setRequesting(current => ({ ...current, [provider]: action }));
      setFeedback(current => ({ ...current, [provider]: undefined }));

      try {
        const envelope =
          action === "sync"
            ? await api.requestUserscriptSync(provider)
            : await api.pingUserscript(provider);

        if (!envelope.success) {
          setFeedback(current => ({
            ...current,
            [provider]: {
              kind: "error",
              title:
                action === "sync"
                  ? "Запрос синхронизации не отправлен"
                  : "Запрос проверки не отправлен",
              message:
                envelope.errorMessage?.trim() ||
                (action === "sync"
                  ? "Сервис отклонил запрос синхронизации userscript."
                  : "Сервис отклонил запрос проверки userscript."),
            },
          }));
          return;
        }

        setFeedback(current => ({
          ...current,
          [provider]:
            action === "sync"
              ? {
                  kind: "success",
                  title: "Запрос синхронизации отправлен",
                  message:
                    "Userscript выполнит синхронизацию cookies при следующем опросе сервера.",
                }
              : {
                  kind: "success",
                  title: "Запрос проверки отправлен",
                  message:
                    "Userscript при следующем heartbeat сообщит связь, права и версию.",
                },
        }));
        onRefresh();
      } catch (error_) {
        setFeedback(current => ({
          ...current,
          [provider]: {
            kind: "error",
            title:
              action === "sync"
                ? "Запрос синхронизации не отправлен"
                : "Запрос проверки не отправлен",
            message: messageOf(
              error_,
              "Не удалось выполнить запрос к сервису cookies."
            ),
          },
        }));
      } finally {
        setRequesting(current => ({ ...current, [provider]: undefined }));
      }
    },
    [api, onRefresh]
  );

  return (
    <section
      aria-labelledby={headingId}
      data-testid="media-cookie-userscript-panel"
      className="flex flex-col gap-4"
    >
      <header>
        <h2 id={headingId} className="m-0 text-[17px] font-semibold">
          Userscript в браузере
        </h2>
        <p
          className={`mt-1 mb-0 max-w-[820px] text-xs leading-relaxed ${secondaryText}`}
        >
          Userscript в браузере синхронизирует cookies, проверяет связь и права.
          Здесь можно запросить немедленную синхронизацию и проверить
          актуальность версии загрузчика и необходимые разрешения.
        </p>
      </header>

      {health && error && (
        <Alert
          variant="warning"
          showIcon
          role="alert"
          title="Не удалось обновить состояние userscript"
          description="Показаны последние полученные данные. Проверьте подключение и обновите состояние."
          action={
            <Button size="sm" onClick={onRetry}>
              Повторить
            </Button>
          }
        />
      )}

      {health ? (
        <>
          <div className="grid grid-cols-1 items-stretch gap-4 lg:grid-cols-2">
            {PROVIDER_DEFINITIONS.map(definition => (
              <UserscriptProviderCard
                key={definition.provider}
                provider={definition.provider}
                title={definition.title}
                providerHealth={health.providers.find(
                  item => item.provider === definition.provider
                )}
                requesting={requesting[definition.provider]}
                feedback={feedback[definition.provider]}
                onRequestSync={() =>
                  void runRequest(definition.provider, "sync")
                }
                onRequestPing={() =>
                  void runRequest(definition.provider, "ping")
                }
              />
            ))}
          </div>

          <div
            className="flex flex-col gap-2"
            data-testid="media-cookie-userscript-installation"
          >
            <p className="m-0 text-sm font-medium">
              Установка и обновление userscript
            </p>
            <MediaCookieUserscriptLoaderCard api={api} />
          </div>
        </>
      ) : loading ? (
        <Card>
          <StateBlock.Loading description="Загрузка состояния userscript..." />
        </Card>
      ) : error ? (
        <Card>
          <Alert
            variant="danger"
            showIcon
            role="alert"
            title="Не удалось загрузить состояние userscript"
            description="Не удалось получить данные связки для панели userscript."
            action={
              <Button
                size="sm"
                onClick={onRetry}
                icon={<RefreshCw size={14} aria-hidden="true" />}
              >
                Повторить
              </Button>
            }
          />
        </Card>
      ) : (
        <Card>
          <StateBlock.Empty description="Состояние userscript недоступно." />
        </Card>
      )}
    </section>
  );
};

export default MediaCookieUserscriptPanel;
