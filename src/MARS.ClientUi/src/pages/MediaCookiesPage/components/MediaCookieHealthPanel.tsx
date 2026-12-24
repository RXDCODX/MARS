import { useId, useRef, useState } from "react";

import { Alert, Badge, Button, Card, StateBlock } from "@/components/ui";
import type {
  MediaCookieHealthBackendDto,
  MediaCookieHealthLastSyncDto,
  MediaCookieHealthProbeDto,
  MediaCookieHealthTrackDto,
  MediaCookieHealthTracksDto,
  MediaCookieHealthUserscriptDto,
  MediaCookieProvider,
  MediaCookieProviderHealthDto,
  MediaCookiesHealthDto,
} from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import {
  effectiveHealthVerdict,
  formatDateTime,
  healthVerdictColor,
  healthVerdictLabel,
  PROVIDER_DEFINITIONS,
  sourceLabel,
  verificationLabel,
} from "../mediaCookiesUi";
import { logLevelLabel } from "../userscriptUi";

export interface MediaCookieHealthPanelProperties {
  health?: MediaCookiesHealthDto;
  loading: boolean;
  error?: Error;
  onRetry: () => void;
  databaseAvailable?: boolean;
}

const secondaryText = "text-[var(--site-text-secondary)]";
const stageClass =
  "min-w-0 rounded-lg border border-[var(--site-border-primary)] p-3";
const messageClass = "m-0 whitespace-pre-wrap break-words text-sm";

const SafeLink = ({ label, url }: { label: string; url: string }) => (
  <a
    href={url}
    target="_blank"
    rel="noopener noreferrer"
    className="break-words font-medium text-[var(--site-text-primary)] underline underline-offset-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
  >
    {label}
    <span className="sr-only"> (откроется в новой вкладке)</span>
  </a>
);

const StageHeading = ({ index, title }: { index: number; title: string }) => (
  <h3 className="m-0 mb-2 text-sm font-semibold text-[var(--site-text-primary)]">
    <span className={`mr-1 ${secondaryText}`}>{index}.</span>
    {title}
  </h3>
);

const describeUserscriptStatus = (
  userscript: MediaCookieHealthUserscriptDto
): string => {
  if (userscript.isOnline) {
    return "На связи";
  }

  return userscript.lastSeenAtUtc ? "Нет свежих сигналов" : "Не виден";
};

const UserscriptStage = ({
  userscript,
}: {
  userscript: MediaCookieHealthUserscriptDto;
}) => {
  const loaderVersion = userscript.loaderVersion?.trim();
  const latestLoaderVersion = userscript.latestLoaderVersion?.trim();

  let loaderText: string;

  if (!loaderVersion) {
    loaderText = "Версия загрузчика не сообщается.";
  } else if (userscript.loaderOutdated) {
    loaderText = `Установлена ${loaderVersion}, актуальная ${latestLoaderVersion || "не сообщается"}`;
  } else {
    loaderText = `Версия загрузчика: ${loaderVersion}.`;
  }

  return (
    <li className={stageClass}>
      <StageHeading index={1} title="Userscript в браузере" />
      <div className="flex flex-col gap-1.5 text-sm">
        <p className="m-0 font-medium">
          Статус: <span>{describeUserscriptStatus(userscript)}</span>
        </p>
        {userscript.lastSeenAtUtc ? (
          <p className="m-0">
            Последняя активность:{" "}
            <time dateTime={userscript.lastSeenAtUtc}>
              {formatDateTime(userscript.lastSeenAtUtc)}
            </time>
            {userscript.lastSeenKind
              ? ` · вид: ${userscript.lastSeenKind}`
              : ""}
          </p>
        ) : (
          <p className={`m-0 ${secondaryText}`}>
            Сигналов от userscript ещё не было.
          </p>
        )}
        <p className="m-0 break-words">{loaderText}</p>
        <p className="m-0">
          Ревизия скрипта:{" "}
          {userscript.scriptRevision === null ||
          userscript.scriptRevision === undefined
            ? "не сообщается"
            : `#${userscript.scriptRevision}`}
          {" · "}
          Активная ревизия:{" "}
          {userscript.activeScriptRevision === null ||
          userscript.activeScriptRevision === undefined
            ? "не сообщается"
            : `#${userscript.activeScriptRevision}`}
        </p>
        {userscript.lastClientLog && (
          <div className="rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-xs">
            <p className={`m-0 ${secondaryText}`}>
              Последний client-log:{" "}
              <time dateTime={userscript.lastClientLog.occurredAtUtc}>
                {formatDateTime(userscript.lastClientLog.occurredAtUtc)}
              </time>{" "}
              · {logLevelLabel(userscript.lastClientLog.level)} ·{" "}
              {userscript.lastClientLog.action}
            </p>
            <p className="mt-1 mb-0 whitespace-pre-wrap break-words">
              {userscript.lastClientLog.message}
            </p>
          </div>
        )}
      </div>
    </li>
  );
};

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

const LastSyncDetails = ({
  lastSync,
}: {
  lastSync?: MediaCookieHealthLastSyncDto | null;
}) => {
  if (!lastSync) {
    return (
      <p className={`m-0 text-sm ${secondaryText}`}>
        Синхронизаций из userscript ещё не было.
      </p>
    );
  }

  return (
    <div className="mt-2 rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-sm">
      <p className="m-0 text-xs font-medium text-[var(--site-text-primary)]">
        Последняя синхронизация
      </p>
      <p className="mt-1 mb-0">
        Время:{" "}
        <time dateTime={lastSync.occurredAtUtc}>
          {formatDateTime(lastSync.occurredAtUtc)}
        </time>
      </p>
      <p className="mt-1 mb-0">
        Исход: <span>{lastSync.outcome || "—"}</span>
      </p>
      <p className={`mt-1 mb-0 ${messageClass}`}>{lastSync.message || "—"}</p>
      <p className="mt-1 mb-0">
        Cookies: <span>{lastSync.cookieCount ?? "—"}</span>
      </p>
      <p className="mt-1 mb-0 break-words">
        Домены:{" "}
        <span>
          {lastSync.domains.length > 0 ? lastSync.domains.join(", ") : "—"}
        </span>
      </p>
      <p className="mt-1 mb-0">
        Ревизия:{" "}
        <span>
          {lastSync.revision === null || lastSync.revision === undefined
            ? "—"
            : `#${lastSync.revision}`}
        </span>
      </p>
      <p className="mt-1 mb-0 font-medium">
        {syncComparisonLabel(lastSync.matchesStoredJar)}
      </p>
    </div>
  );
};

const BackendStage = ({
  backend,
  lastSync,
}: {
  backend: MediaCookieHealthBackendDto;
  lastSync?: MediaCookieHealthLastSyncDto | null;
}) => (
  <li className={stageClass}>
    <StageHeading index={2} title="Бекенд и синхронизация" />
    <div className="flex flex-col gap-1.5 text-sm">
      <p className="m-0">
        Источник: <span>{sourceLabel(backend.source)}</span> ·{" "}
        <span>{backend.configured ? "настроен" : "не настроен"}</span>
      </p>
      <p className="m-0">
        Используется сервисом: <span>{backend.active ? "да" : "нет"}</span>
      </p>
      <p className="m-0">
        Cookies в файле: <span>{backend.cookieCount}</span>
      </p>
      <p className="m-0 break-words">
        Домены:{" "}
        <span>
          {backend.domains.length > 0 ? backend.domains.join(", ") : "—"}
        </span>
      </p>
      <p className="m-0">
        Ревизия: <span>#{backend.revision}</span>
      </p>
      <p className="m-0">
        Обновлено:{" "}
        {backend.updatedAtUtc ? (
          <time dateTime={backend.updatedAtUtc}>
            {formatDateTime(backend.updatedAtUtc)}
          </time>
        ) : (
          "—"
        )}
      </p>
      <LastSyncDetails lastSync={lastSync} />
    </div>
  </li>
);

const ProbeStage = ({
  probe,
  backend,
}: {
  probe: MediaCookieHealthProbeDto;
  backend: MediaCookieHealthBackendDto;
}) => {
  const hasProbe = Boolean(
    probe.probedAtUtc ||
    probe.source ||
    probe.scope ||
    probe.outcome ||
    probe.stage ||
    probe.failedTarget ||
    probe.message
  );

  return (
    <li className={stageClass}>
      <StageHeading index={3} title="Проверка" />
      <div className="flex flex-col gap-1.5 text-sm">
        {hasProbe ? (
          <>
            <p className="m-0">
              Время пробы:{" "}
              {probe.probedAtUtc ? (
                <time dateTime={probe.probedAtUtc}>
                  {formatDateTime(probe.probedAtUtc)}
                </time>
              ) : (
                "—"
              )}
            </p>
            <p className="m-0">
              Источник пробы: <span>{probe.source?.trim() || "—"}</span>
            </p>
            <p className="m-0">
              Scope: <span>{probe.scope?.trim() || "—"}</span>
            </p>
            <p className="m-0">
              Исход пробы: <span>{probe.outcome?.trim() || "—"}</span>
            </p>
            <p className="m-0">
              Этап: <span>{probe.stage?.trim() || "—"}</span>
            </p>
            {probe.failedTarget && (
              <p className="m-0 break-words">
                Проблемная цель:{" "}
                {probe.failedTarget.safeUrl ? (
                  <SafeLink
                    label={probe.failedTarget.label}
                    url={probe.failedTarget.safeUrl}
                  />
                ) : (
                  probe.failedTarget.label
                )}
              </p>
            )}
            {probe.message?.trim() && (
              <p className={messageClass}>{probe.message}</p>
            )}
          </>
        ) : (
          <p className={`m-0 ${secondaryText}`}>Проб ещё не было.</p>
        )}

        <div className="mt-1 rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-xs">
          <p className="m-0 font-medium text-[var(--site-text-primary)]">
            Сохранённый jar
          </p>
          <p className="mt-1 mb-0">
            Статус: <span>{verificationLabel(backend.verificationStatus)}</span>
          </p>
          <p className="mt-1 mb-0">
            Дата:{" "}
            {backend.verifiedAtUtc ? (
              <time dateTime={backend.verifiedAtUtc}>
                {formatDateTime(backend.verifiedAtUtc)}
              </time>
            ) : (
              "—"
            )}
          </p>
          <p className="mt-1 mb-0 whitespace-pre-wrap break-words">
            Сообщение: <span>{backend.verificationMessage?.trim() || "—"}</span>
          </p>
        </div>
      </div>
    </li>
  );
};

const TrackItem = ({ track }: { track: MediaCookieHealthTrackDto }) => (
  <li className="min-w-0 rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-2 text-sm">
    <div className="flex flex-wrap items-baseline justify-between gap-2">
      <span className="min-w-0 break-words font-medium">
        {track.safeUrl ? (
          <SafeLink label={track.label} url={track.safeUrl} />
        ) : (
          track.label
        )}
      </span>
      <span className={`text-xs ${secondaryText}`}>
        Ошибок: <span>{track.failureCount}</span>
      </span>
    </div>
    <p className="mt-1 mb-0">
      Последняя ошибка:{" "}
      <time dateTime={track.lastFailedAtUtc}>
        {formatDateTime(track.lastFailedAtUtc)}
      </time>
    </p>
    <p className="mt-1 mb-0">
      Последняя проверка:{" "}
      {track.lastCheckedAtUtc ? (
        <time dateTime={track.lastCheckedAtUtc}>
          {formatDateTime(track.lastCheckedAtUtc)}
        </time>
      ) : (
        "—"
      )}
    </p>
    <p className="mt-1 mb-0">
      Исход: <span>{track.lastOutcome?.trim() || "—"}</span>
    </p>
    <p className={`mt-1 mb-0 ${messageClass}`}>
      Ошибка: <span>{track.lastError?.trim() || "—"}</span>
    </p>
  </li>
);

const TracksStage = ({ tracks }: { tracks: MediaCookieHealthTracksDto }) => {
  const visibleItems = tracks.items.slice(0, 5);

  return (
    <li className={stageClass}>
      <StageHeading index={4} title="Треки" />
      <div className="flex flex-col gap-2 text-sm">
        <p className="m-0 font-medium">
          Запомнено проблемных треков: {tracks.totalCount}
        </p>
        {visibleItems.length === 0 ? (
          <p className={`m-0 ${secondaryText}`}>
            Canary-треков пока нет: они появятся после реальных ошибок yt-dlp
            при активных cookies
          </p>
        ) : (
          <ul className="m-0 flex list-none flex-col gap-2 p-0">
            {visibleItems.map((track, index) => (
              <TrackItem key={`${track.label}-${index}`} track={track} />
            ))}
          </ul>
        )}
      </div>
    </li>
  );
};

const HealthContent = ({
  providerHealth,
  databaseAvailable,
}: {
  providerHealth: MediaCookieProviderHealthDto;
  databaseAvailable: boolean;
}) => {
  const verdict = effectiveHealthVerdict(
    providerHealth.verdict,
    databaseAvailable
  );

  return (
    <div className="flex flex-col gap-4">
      <div
        className="flex flex-col gap-2 rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-3"
        data-testid="media-cookie-health-verdict"
      >
        <div className="flex flex-wrap items-center gap-2">
          <Badge
            color={healthVerdictColor(verdict)}
            text={healthVerdictLabel(verdict)}
          />
        </div>
        <p className="m-0 whitespace-pre-wrap break-words text-sm font-medium text-[var(--site-text-primary)]">
          {providerHealth.summary}
        </p>
        {providerHealth.actionHint?.trim() && (
          <p className="m-0 whitespace-pre-wrap break-words text-sm text-[var(--site-text-secondary)]">
            {providerHealth.actionHint}
          </p>
        )}
      </div>

      <ol
        className="m-0 grid list-none grid-cols-1 gap-3 p-0 lg:grid-cols-2"
        data-testid="media-cookie-health-stages"
      >
        <UserscriptStage userscript={providerHealth.userscript} />
        <BackendStage
          backend={providerHealth.backend}
          lastSync={providerHealth.lastSync}
        />
        <ProbeStage
          probe={providerHealth.probe}
          backend={providerHealth.backend}
        />
        <TracksStage tracks={providerHealth.tracks} />
      </ol>
    </div>
  );
};

const MediaCookieHealthPanel = ({
  health,
  loading,
  error,
  onRetry,
  databaseAvailable: databaseAvailableProperty,
}: MediaCookieHealthPanelProperties) => {
  const headingId = useId();
  const baseId = useId();
  const [provider, setProvider] = useState<MediaCookieProvider>("youtube");
  const tabReferences = useRef<Record<string, HTMLButtonElement | null>>({});
  const databaseAvailable =
    (databaseAvailableProperty ?? true) && (health?.databaseAvailable ?? true);
  const providerHealth = health?.providers.find(
    item => item.provider === provider
  );

  const handleTabKeyDown = (
    event: React.KeyboardEvent<HTMLButtonElement>,
    index: number
  ) => {
    let nextIndex: number | undefined;

    switch (event.key) {
      case "ArrowRight":
      case "ArrowDown": {
        nextIndex = (index + 1) % PROVIDER_DEFINITIONS.length;
        break;
      }
      case "ArrowLeft":
      case "ArrowUp": {
        nextIndex =
          (index - 1 + PROVIDER_DEFINITIONS.length) %
          PROVIDER_DEFINITIONS.length;
        break;
      }
      case "Home": {
        nextIndex = 0;
        break;
      }
      case "End": {
        nextIndex = PROVIDER_DEFINITIONS.length - 1;
        break;
      }
      default: {
        nextIndex = undefined;
      }
    }

    if (nextIndex === undefined) {
      return;
    }

    event.preventDefault();
    const nextProvider = PROVIDER_DEFINITIONS[nextIndex].provider;
    setProvider(nextProvider);
    tabReferences.current[nextProvider]?.focus();
  };

  return (
    <Card
      role="region"
      aria-labelledby={headingId}
      aria-busy={loading}
      data-testid="media-cookie-health-panel"
    >
      <section className="flex flex-col gap-4">
        <header>
          <h2 id={headingId} className="m-0 text-[17px] font-semibold">
            Состояние связки
          </h2>
          <p
            className={`mt-1 mb-0 max-w-[820px] text-xs leading-relaxed ${secondaryText}`}
          >
            Цепочка от userscript в браузере до бэкенда, проверки и запомненных
            проблемных треков. Автообновление раз в 15 секунд, пока вкладка
            активна.
          </p>
        </header>

        {health && error && (
          <Alert
            variant="warning"
            showIcon
            role="alert"
            title="Не удалось обновить состояние связки"
            description={messageOf(error, "Неизвестная ошибка")}
            action={
              <Button size="sm" onClick={onRetry}>
                Повторить
              </Button>
            }
          />
        )}

        {health ? (
          <>
            <div
              role="tablist"
              aria-label="Провайдер состояния связки"
              className="flex flex-wrap gap-1 border-b border-[var(--site-border-primary)]"
            >
              {PROVIDER_DEFINITIONS.map((definition, index) => {
                const isSelected = definition.provider === provider;

                return (
                  <button
                    key={definition.provider}
                    ref={element => {
                      tabReferences.current[definition.provider] = element;
                    }}
                    id={`${baseId}-tab-${definition.provider}`}
                    type="button"
                    role="tab"
                    aria-selected={isSelected}
                    aria-controls={`${baseId}-panel`}
                    tabIndex={isSelected ? 0 : -1}
                    onClick={() => setProvider(definition.provider)}
                    onKeyDown={event => handleTabKeyDown(event, index)}
                    className={`min-h-8 cursor-pointer border-b-2 bg-transparent px-3 py-2 text-sm font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none ${
                      isSelected
                        ? "border-[var(--site-border-accent)] text-[var(--site-text-primary)]"
                        : "border-transparent text-[var(--site-text-secondary)] hover:text-[var(--site-text-primary)]"
                    }`}
                  >
                    {definition.title}
                  </button>
                );
              })}
            </div>

            <div
              id={`${baseId}-panel`}
              role="tabpanel"
              aria-labelledby={`${baseId}-tab-${provider}`}
              tabIndex={0}
              className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
            >
              {providerHealth ? (
                <HealthContent
                  providerHealth={providerHealth}
                  databaseAvailable={databaseAvailable}
                />
              ) : (
                <StateBlock.Empty description="Сервис не вернул состояние связки для этого провайдера." />
              )}
            </div>
          </>
        ) : loading ? (
          <StateBlock.Loading description="Загрузка состояния связки..." />
        ) : error ? (
          <Alert
            variant="danger"
            showIcon
            role="alert"
            title="Не удалось загрузить состояние связки"
            description={messageOf(error, "Неизвестная ошибка")}
            action={
              <Button size="sm" onClick={onRetry}>
                Повторить
              </Button>
            }
          />
        ) : (
          <StateBlock.Empty description="Состояние связки недоступно." />
        )}
      </section>
    </Card>
  );
};

export default MediaCookieHealthPanel;
