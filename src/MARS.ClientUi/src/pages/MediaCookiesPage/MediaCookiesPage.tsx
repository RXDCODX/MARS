import { RefreshCw } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { useServiceApiKeyModal } from "@/components/ServiceApiKey";
import { Alert, Button, Card, StateBlock } from "@/components/ui";
import {
  isMediaCookiesAuthError,
  type MediaCookieEnvelope,
  type MediaCookieOperationResultDto,
  type MediaCookieProvider,
  type MediaCookiesStatusDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { useServiceApiKey } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import MediaCookieDeleteModal from "./components/MediaCookieDeleteModal";
import MediaCookieHealthPanel from "./components/MediaCookieHealthPanel";
import MediaCookieLogsCard from "./components/MediaCookieLogsCard";
import MediaCookieProviderCard from "./components/MediaCookieProviderCard";
import MediaCookieUserscriptPanel from "./components/MediaCookieUserscriptPanel";
import MediaCookieUserscriptSection from "./components/MediaCookieUserscriptSection";
import {
  describeOperation,
  type OperationFeedback,
  PROVIDER_DEFINITIONS,
  type ProviderAction,
} from "./mediaCookiesUi";
import { useMediaCookiesHealth } from "./useMediaCookiesHealth";

type PendingActions = Partial<Record<MediaCookieProvider, ProviderAction>>;
type FeedbackMap = Partial<Record<MediaCookieProvider, OperationFeedback>>;

type MediaCookiesTabId =
  | "userscript"
  | "cookies"
  | "diagnostics"
  | "script"
  | "logs";

const TABS: readonly { id: MediaCookiesTabId; label: string }[] = [
  { id: "userscript", label: "Userscript" },
  { id: "cookies", label: "Cookies" },
  { id: "diagnostics", label: "Диагностика" },
  { id: "script", label: "Скрипт" },
  { id: "logs", label: "Логи" },
];

const MediaCookiesPage: React.FC = () => {
  const api = useMemo(() => new YouTubeCookiesApi(), []);
  const serviceApiKey = useServiceApiKey();
  const openServiceApiKeyModal = useServiceApiKeyModal(state => state.open);
  const [status, setStatus] = useState<MediaCookiesStatusDto>();
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<Error>();
  const [reloadKey, setReloadKey] = useState(0);
  const [pending, setPending] = useState<PendingActions>({});
  const [feedback, setFeedback] = useState<FeedbackMap>({});
  const [deleteTarget, setDeleteTarget] = useState<MediaCookieProvider>();
  const [healthReloadKey, setHealthReloadKey] = useState(0);
  const [activeTab, setActiveTab] = useState<MediaCookiesTabId>("userscript");
  const tabReferences = useRef<
    Partial<Record<MediaCookiesTabId, HTMLButtonElement | null>>
  >({});
  const {
    health,
    loading: healthLoading,
    error: healthError,
  } = useMediaCookiesHealth({
    api,
    reloadKey: `${healthReloadKey}:${serviceApiKey ?? ""}`,
  });

  const refreshHealth = useCallback(() => {
    setHealthReloadKey(value => value + 1);
  }, []);

  const refresh = useCallback(() => {
    setReloadKey(value => value + 1);
    refreshHealth();
  }, [refreshHealth]);

  const handleTabKeyDown = (
    event: React.KeyboardEvent<HTMLButtonElement>,
    index: number
  ) => {
    let nextIndex: number | undefined;

    switch (event.key) {
      case "ArrowRight":
      case "ArrowDown": {
        nextIndex = (index + 1) % TABS.length;
        break;
      }
      case "ArrowLeft":
      case "ArrowUp": {
        nextIndex = (index - 1 + TABS.length) % TABS.length;
        break;
      }
      case "Home": {
        nextIndex = 0;
        break;
      }
      case "End": {
        nextIndex = TABS.length - 1;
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
    const nextTab = TABS[nextIndex];
    setActiveTab(nextTab.id);
    tabReferences.current[nextTab.id]?.focus();
  };

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;

    setLoading(true);
    setLoadError(undefined);

    const load = async () => {
      try {
        const envelope = await api.getStatus({ signal: controller.signal });
        const result = envelope.result;

        if (!envelope.success || !result || !Array.isArray(result.providers)) {
          throw new Error(
            envelope.errorMessage ??
              "Сервис не вернул состояние управляемых cookies."
          );
        }

        if (!isActive) {
          return;
        }

        setStatus(result);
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
  }, [api, reloadKey, serviceApiKey]);

  const setProviderFeedback = useCallback(
    (provider: MediaCookieProvider, value: OperationFeedback | undefined) => {
      setFeedback(current => ({
        ...current,
        [provider]: value,
      }));
    },
    []
  );

  const runOperation = useCallback(
    async (
      provider: MediaCookieProvider,
      action: ProviderAction,
      request: () => Promise<MediaCookieEnvelope<MediaCookieOperationResultDto>>
    ): Promise<boolean> => {
      setPending(current => ({ ...current, [provider]: action }));
      setProviderFeedback(provider, undefined);

      try {
        const envelope = await request();
        const result = envelope.result;

        if (!result) {
          setProviderFeedback(provider, {
            kind: "error",
            title: "Операция не выполнена",
            message:
              envelope.errorMessage?.trim() ||
              "Сервис не вернул результат операции.",
          });

          return false;
        }

        if (result.status && Array.isArray(result.status.providers)) {
          setStatus(result.status);
        }

        setProviderFeedback(provider, describeOperation(result, action));

        return result.succeeded;
      } catch (error) {
        setProviderFeedback(provider, {
          kind: "error",
          title: "Операция не выполнена",
          message: messageOf(
            error,
            "Не удалось выполнить запрос к сервису cookies."
          ),
        });

        return false;
      } finally {
        setPending(current => ({ ...current, [provider]: undefined }));
        refreshHealth();
      }
    },
    [refreshHealth, setProviderFeedback]
  );

  const handleUpload = useCallback(
    (provider: MediaCookieProvider, file: File) =>
      runOperation(provider, "upload", () => api.upload(provider, file)),
    [api, runOperation]
  );

  const handleVerify = useCallback(
    async (provider: MediaCookieProvider) => {
      await runOperation(provider, "verify", () => api.verify(provider));
    },
    [api, runOperation]
  );

  const handleConfirmDelete = useCallback(async () => {
    if (!deleteTarget) {
      return;
    }

    await runOperation(deleteTarget, "delete", () => api.remove(deleteTarget));
    setDeleteTarget(undefined);
  }, [api, deleteTarget, runOperation]);

  const deleteTargetTitle =
    PROVIDER_DEFINITIONS.find(item => item.provider === deleteTarget)?.title ??
    "";

  return (
    <div className="mx-auto min-h-screen w-full max-w-[1200px] px-4 py-6 sm:px-6 sm:py-8">
      <div className="mb-6 flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
            Cookies медиа
          </h1>
          <p className="mt-2 mb-0 max-w-[780px] text-sm leading-relaxed text-[var(--site-text-secondary)]">
            Управление cookies для YouTube и Яндекс.Музыки. Управляемые cookies
            хранятся в MARS и имеют приоритет над общим резервным файлом
            окружения. Загрузка сохраняет файл только после успешной строгой
            живой проверки; содержимое cookies никогда не показывается.
          </p>
        </div>
        <Button
          type="default"
          size="sm"
          onClick={refresh}
          loading={loading || healthLoading}
          aria-label="Обновить состояние cookies"
          icon={
            loading ? undefined : <RefreshCw size={14} aria-hidden="true" />
          }
        >
          Обновить
        </Button>
      </div>

      {loading && !status ? (
        <Card>
          <StateBlock.Loading description="Загрузка состояния cookies..." />
        </Card>
      ) : loadError && !status ? (
        isMediaCookiesAuthError(loadError) ? (
          <Card>
            <StateBlock.Error
              title="Нужен ключ доступа"
              subTitle={messageOf(loadError, "Неизвестная ошибка")}
              extra={
                <div className="flex flex-wrap justify-center gap-2">
                  <Button type="primary" onClick={openServiceApiKeyModal}>
                    Указать ключ
                  </Button>
                  <Button onClick={refresh}>Повторить</Button>
                </div>
              }
            />
          </Card>
        ) : (
          <Card>
            <StateBlock.Error
              title="Не удалось загрузить состояние cookies"
              subTitle={messageOf(loadError, "Неизвестная ошибка")}
              extra={<Button onClick={refresh}>Повторить</Button>}
            />
          </Card>
        )
      ) : !status ? (
        <Card>
          <StateBlock.Empty description="Состояние cookies недоступно" />
        </Card>
      ) : (
        <div className="flex flex-col gap-4">
          {loadError && (
            <Alert
              variant="warning"
              showIcon
              role="alert"
              title="Не удалось обновить состояние cookies"
              description={messageOf(loadError, "Неизвестная ошибка")}
              action={
                <div className="flex flex-wrap gap-2">
                  {isMediaCookiesAuthError(loadError) && (
                    <Button
                      size="sm"
                      type="primary"
                      onClick={openServiceApiKeyModal}
                    >
                      Указать ключ
                    </Button>
                  )}
                  <Button size="sm" onClick={refresh}>
                    Повторить
                  </Button>
                </div>
              }
            />
          )}

          {!status.databaseAvailable && (
            <Alert
              variant="warning"
              showIcon
              role="alert"
              data-testid="media-cookies-database-unavailable"
              title="Хранилище управляемых cookies недоступно"
              description={
                status.databaseMessage?.trim() ||
                "Управление cookies временно недоступно. Сервис продолжает работать на резервном файле окружения, если он настроен; состояние обновится после восстановления хранилища."
              }
            />
          )}

          <div
            role="tablist"
            aria-label="Разделы управления cookies медиа"
            className="flex flex-wrap gap-1 border-b border-[var(--site-border-primary)]"
          >
            {TABS.map((tab, index) => {
              const isSelected = tab.id === activeTab;

              return (
                <button
                  key={tab.id}
                  ref={element => {
                    tabReferences.current[tab.id] = element;
                  }}
                  id={`media-cookies-tab-${tab.id}`}
                  type="button"
                  role="tab"
                  data-testid={`media-cookies-tab-${tab.id}`}
                  aria-selected={isSelected}
                  aria-controls={`media-cookies-panel-${tab.id}`}
                  tabIndex={isSelected ? 0 : -1}
                  onClick={() => setActiveTab(tab.id)}
                  onKeyDown={event => handleTabKeyDown(event, index)}
                  className={`min-h-8 cursor-pointer border-b-2 bg-transparent px-3 py-2 text-sm font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none ${
                    isSelected
                      ? "border-[var(--site-border-accent)] text-[var(--site-text-primary)]"
                      : "border-transparent text-[var(--site-text-secondary)] hover:text-[var(--site-text-primary)]"
                  }`}
                >
                  {tab.label}
                </button>
              );
            })}
          </div>

          <div
            id="media-cookies-panel-userscript"
            role="tabpanel"
            aria-labelledby="media-cookies-tab-userscript"
            data-testid="media-cookies-panel-userscript"
            hidden={activeTab !== "userscript"}
            tabIndex={0}
            className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            <MediaCookieUserscriptPanel
              key={`userscript-panel-${serviceApiKey ?? ""}`}
              api={api}
              health={health}
              loading={healthLoading}
              error={healthError}
              onRetry={refreshHealth}
              onRefresh={refresh}
            />
          </div>

          <div
            id="media-cookies-panel-cookies"
            role="tabpanel"
            aria-labelledby="media-cookies-tab-cookies"
            data-testid="media-cookies-panel-cookies"
            hidden={activeTab !== "cookies"}
            tabIndex={0}
            className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            {status.providers.length === 0 ? (
              <Card>
                <StateBlock.Empty description="Сервис не вернул данные о провайдерах cookies." />
              </Card>
            ) : (
              <div className="grid grid-cols-1 items-stretch gap-4 lg:grid-cols-2">
                {PROVIDER_DEFINITIONS.map(definition => (
                  <MediaCookieProviderCard
                    key={definition.provider}
                    provider={definition.provider}
                    title={definition.title}
                    status={status.providers.find(
                      item => item.provider === definition.provider
                    )}
                    health={health?.providers.find(
                      item => item.provider === definition.provider
                    )}
                    healthLoading={healthLoading}
                    databaseAvailable={status.databaseAvailable}
                    pending={pending[definition.provider]}
                    feedback={feedback[definition.provider]}
                    onUpload={file => handleUpload(definition.provider, file)}
                    onRequestDelete={() => setDeleteTarget(definition.provider)}
                    onVerify={() => handleVerify(definition.provider)}
                  />
                ))}
              </div>
            )}
          </div>

          <div
            id="media-cookies-panel-diagnostics"
            role="tabpanel"
            aria-labelledby="media-cookies-tab-diagnostics"
            data-testid="media-cookies-panel-diagnostics"
            hidden={activeTab !== "diagnostics"}
            tabIndex={0}
            className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            <MediaCookieHealthPanel
              health={health}
              loading={healthLoading}
              error={healthError}
              onRetry={refreshHealth}
              databaseAvailable={status.databaseAvailable}
            />
          </div>

          <div
            id="media-cookies-panel-script"
            role="tabpanel"
            aria-labelledby="media-cookies-tab-script"
            data-testid="media-cookies-panel-script"
            hidden={activeTab !== "script"}
            tabIndex={0}
            className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            <MediaCookieUserscriptSection
              key={`userscript-${serviceApiKey ?? ""}`}
              api={api}
            />
          </div>

          <div
            id="media-cookies-panel-logs"
            role="tabpanel"
            aria-labelledby="media-cookies-tab-logs"
            data-testid="media-cookies-panel-logs"
            hidden={activeTab !== "logs"}
            tabIndex={0}
            className="min-w-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            <MediaCookieLogsCard
              key={`logs-${serviceApiKey ?? ""}`}
              api={api}
            />
          </div>
        </div>
      )}

      <MediaCookieDeleteModal
        open={deleteTarget !== undefined}
        providerTitle={deleteTargetTitle}
        deleting={
          deleteTarget !== undefined && pending[deleteTarget] === "delete"
        }
        onCancel={() => setDeleteTarget(undefined)}
        onConfirm={() => void handleConfirmDelete()}
      />
    </div>
  );
};

export default MediaCookiesPage;
