/* eslint-disable unicorn/no-null -- контракт API Discord и состояние формы используют null */
import { Alert, Button, Card, Input, Select, Skeleton } from "antd";
import { RefreshCw } from "lucide-react";
import {
  type ReactNode,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

import { StateBlock } from "@/components/ui";
import {
  DiscordApi,
  type DiscordStatusResponse,
} from "@/shared/api/manual/discord";
import { DiscordLinkRulesApi } from "@/shared/api/manual/linkRules";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import {
  describeDiscordGatewayState,
  describeDiscordHealthState,
  discordChannelIdError,
  type DiscordTone,
  formatDiscordDateTime,
  formatDiscordDisconnectReason,
  groupDiscordChannels,
} from "./discordUi";

interface ActionFeedback {
  kind: "success" | "error";
  message: string;
}

const TONE_VARIABLE: Record<DiscordTone, string> = {
  success: "var(--site-text-success)",
  warning: "var(--site-text-warning)",
  error: "var(--site-text-danger)",
  neutral: "var(--site-text-tertiary)",
};

function StatePill({
  label,
  tone,
  testId,
}: {
  label: string;
  tone: DiscordTone;
  testId?: string;
}) {
  return (
    <span
      className="inline-flex items-center gap-2 rounded-full border border-[var(--site-border-primary)] px-2.5 py-1 text-sm font-medium text-[var(--site-text-primary)]"
      data-testid={testId}
    >
      <span
        aria-hidden="true"
        className="h-2 w-2 shrink-0 rounded-full"
        style={{ backgroundColor: TONE_VARIABLE[tone] }}
      />
      {label}
    </span>
  );
}

function InfoRow({
  label,
  children,
  valueTestId,
}: {
  label: string;
  children: ReactNode;
  valueTestId?: string;
}) {
  return (
    <div className="min-w-0">
      <dt className="text-xs text-[var(--site-text-secondary)]">{label}</dt>
      <dd
        className="m-0 mt-0.5 break-words text-sm text-[var(--site-text-primary)]"
        data-testid={valueTestId}
      >
        {children}
      </dd>
    </div>
  );
}

function FeedbackAlert({
  feedback,
  testId,
  onClose,
}: {
  feedback: ActionFeedback | null;
  testId: string;
  onClose: () => void;
}) {
  if (!feedback) return null;

  return (
    <Alert
      className="mt-3"
      type={feedback.kind === "success" ? "success" : "error"}
      showIcon
      closable
      title={feedback.message}
      onClose={onClose}
      data-testid={testId}
    />
  );
}

const DiscordPage: React.FC = () => {
  const api = useMemo(() => new DiscordApi(), []);
  const linkRulesApi = useMemo(() => new DiscordLinkRulesApi(), []);

  const {
    data: status,
    loading: statusLoading,
    error: statusError,
    retry: refreshStatus,
  } = useAsyncResource<DiscordStatusResponse>(
    async signal => {
      const response = await api.discordStatus({ signal });
      const payload = response.data.data;
      if (!payload) {
        throw new Error("Сервис не вернул статус Discord");
      }
      return payload;
    },
    [api]
  );

  const {
    data: channelsData,
    loading: channelsLoading,
    error: channelsError,
    retry: retryChannels,
  } = useAsyncResource(
    async signal => {
      const response = await linkRulesApi.discordLinkRulesChannelsList({
        signal,
      });
      return response.data.data ?? [];
    },
    [linkRulesApi]
  );

  const channels = useMemo(() => channelsData ?? [], [channelsData]);
  const channelGroups = useMemo(
    () => groupDiscordChannels(channels),
    [channels]
  );
  const hasChannelOptions = channelGroups.length > 0;

  const savedChannelId = status?.healthCheckChannelId ?? null;

  const [channelDraft, setChannelDraft] = useState("");
  const channelDraftTouchedReference = useRef(false);
  const [channelAction, setChannelAction] = useState<"save" | "clear" | null>(
    null
  );
  const [channelFeedback, setChannelFeedback] = useState<ActionFeedback | null>(
    null
  );

  const [healthRunLoading, setHealthRunLoading] = useState(false);
  const [healthRunFeedback, setHealthRunFeedback] =
    useState<ActionFeedback | null>(null);

  const [reconnectLoading, setReconnectLoading] = useState(false);
  const [reconnectFeedback, setReconnectFeedback] =
    useState<ActionFeedback | null>(null);

  useEffect(() => {
    if (!channelDraftTouchedReference.current) {
      setChannelDraft(savedChannelId ?? "");
    }
  }, [savedChannelId]);

  const trimmedChannelDraft = channelDraft.trim();
  const channelValidationError = discordChannelIdError(channelDraft);
  const canSaveChannel =
    trimmedChannelDraft.length > 0 &&
    channelValidationError === null &&
    channelAction === null;

  const selectValue = useMemo(() => {
    if (!trimmedChannelDraft) return;
    const exists = channelGroups.some(group =>
      group.options.some(option => option.value === trimmedChannelDraft)
    );
    return exists ? trimmedChannelDraft : undefined;
  }, [channelGroups, trimmedChannelDraft]);

  const handleChannelDraftChange = useCallback((value: string) => {
    channelDraftTouchedReference.current = true;
    setChannelDraft(value);
  }, []);

  const handleSaveChannel = useCallback(async () => {
    const value = channelDraft.trim();
    if (!value || discordChannelIdError(value) || channelAction !== null) {
      return;
    }

    setChannelAction("save");
    setChannelFeedback(null);
    try {
      const response = await api.discordHealthCheckChannelSave({
        channelId: value,
      });
      channelDraftTouchedReference.current = false;
      setChannelDraft(value);
      setChannelFeedback({
        kind: "success",
        message:
          response.data.message?.trim() || "Настройка техканала сохранена",
      });
      refreshStatus();
    } catch (error) {
      setChannelFeedback({
        kind: "error",
        message: messageOf(error, "Не удалось сохранить техканал"),
      });
    } finally {
      setChannelAction(null);
    }
  }, [api, channelAction, channelDraft, refreshStatus]);

  const handleClearChannel = useCallback(async () => {
    if (channelAction !== null || !savedChannelId) {
      return;
    }

    setChannelAction("clear");
    setChannelFeedback(null);
    try {
      const response = await api.discordHealthCheckChannelSave({
        channelId: null,
      });
      channelDraftTouchedReference.current = false;
      setChannelDraft("");
      setChannelFeedback({
        kind: "success",
        message:
          response.data.message?.trim() ||
          "Техканал очищен — проверка выключена",
      });
      refreshStatus();
    } catch (error) {
      setChannelFeedback({
        kind: "error",
        message: messageOf(error, "Не удалось очистить техканал"),
      });
    } finally {
      setChannelAction(null);
    }
  }, [api, channelAction, refreshStatus, savedChannelId]);

  const handleRunHealthCheck = useCallback(async () => {
    if (healthRunLoading) {
      return;
    }

    setHealthRunLoading(true);
    setHealthRunFeedback(null);
    try {
      const response = await api.discordHealthCheckRun();
      const result = response.data.data;
      if (result?.success === false) {
        setHealthRunFeedback({
          kind: "error",
          message: result.error?.trim() || "Проверка техканала не пройдена",
        });
      } else {
        const latency = result?.latencyMs;
        setHealthRunFeedback({
          kind: "success",
          message: `Проверка пройдена${
            typeof latency === "number" ? `, RTT ${latency} мс` : ""
          }`,
        });
      }
    } catch (error) {
      setHealthRunFeedback({
        kind: "error",
        message: messageOf(error, "Не удалось выполнить проверку техканала"),
      });
    } finally {
      setHealthRunLoading(false);
      refreshStatus();
    }
  }, [api, healthRunLoading, refreshStatus]);

  const handleReconnect = useCallback(async () => {
    if (reconnectLoading) {
      return;
    }

    setReconnectLoading(true);
    setReconnectFeedback(null);
    try {
      const response = await api.discordReconnect();
      setReconnectFeedback({
        kind: "success",
        message:
          response.data.message?.trim() || "Discord gateway переподключён",
      });
    } catch (error) {
      setReconnectFeedback({
        kind: "error",
        message: messageOf(error, "Не удалось переподключить Discord gateway"),
      });
    } finally {
      setReconnectLoading(false);
      refreshStatus();
    }
  }, [api, reconnectLoading, refreshStatus]);

  const statusFetchError =
    statusError && status ? messageOf(statusError, "Ошибка сети") : null;

  const gatewayState = status
    ? describeDiscordGatewayState(status.state, status.isConnected)
    : null;
  const healthState = status
    ? describeDiscordHealthState(
        status.healthCheckState,
        status.healthCheckConfigured
      )
    : null;

  const renderGatewayCard = () => {
    if (statusLoading && !status) {
      return (
        <Card
          title="Discord Gateway"
          className="mb-4"
          data-testid="discord-gateway-card"
        >
          <Skeleton active paragraph={{ rows: 5 }} />
        </Card>
      );
    }

    if (!status || !gatewayState) return null;

    return (
      <Card
        title="Discord Gateway"
        className="mb-4"
        data-testid="discord-gateway-card"
      >
        <div className="mb-4 flex flex-wrap items-center gap-3">
          <StatePill
            label={gatewayState.label}
            tone={gatewayState.tone}
            testId="discord-gateway-state"
          />
          <span className="text-sm text-[var(--site-text-secondary)]">
            {status.isConnected
              ? "Соединение с Discord активно"
              : "Активного соединения с Discord нет"}
          </span>
        </div>

        <dl className="grid grid-cols-1 gap-x-6 gap-y-3 sm:grid-cols-2">
          <InfoRow label="Последнее подключение">
            {formatDiscordDateTime(status.lastConnectedAtUtc)}
          </InfoRow>
          <InfoRow label="Последнее отключение">
            {formatDiscordDateTime(status.lastDisconnectedAtUtc)}
          </InfoRow>
          <InfoRow label="Причина обрыва">
            {formatDiscordDisconnectReason(status.disconnectReason)}
          </InfoRow>
          <InfoRow label="Последняя ошибка">
            {status.lastError?.trim() || "—"}
          </InfoRow>
          <InfoRow label="Последний heartbeat">
            {formatDiscordDateTime(status.lastHeartbeatAtUtc)}
          </InfoRow>
          <InfoRow label="Задержка heartbeat">
            {typeof status.lastHeartbeatLatencyMs === "number"
              ? `${status.lastHeartbeatLatencyMs} мс`
              : "—"}
          </InfoRow>
          <InfoRow label="Попытки переподключения">
            {status.reconnectAttempts ?? 0}
          </InfoRow>
          <InfoRow label="Следующий реконнект">
            {formatDiscordDateTime(status.nextReconnectAtUtc)}
          </InfoRow>
        </dl>

        <div className="mt-4 flex flex-wrap items-center gap-3 border-t border-[var(--site-border-primary)] pt-4">
          <Button
            onClick={() => void handleReconnect()}
            loading={reconnectLoading}
            disabled={reconnectLoading}
            aria-label="Переподключить"
            data-testid="discord-reconnect-button"
          >
            Переподключить
          </Button>
          {reconnectLoading && (
            <span
              role="status"
              className="text-sm text-[var(--site-text-secondary)]"
            >
              Переподключение… Это может занять до 30 секунд.
            </span>
          )}
        </div>
        <FeedbackAlert
          feedback={reconnectFeedback}
          testId="discord-reconnect-feedback"
          onClose={() => setReconnectFeedback(null)}
        />
      </Card>
    );
  };

  const renderHealthCard = () => {
    if (statusLoading && !status) {
      return (
        <Card
          title="Проверка техканала"
          className="mb-4"
          data-testid="discord-health-card"
        >
          <Skeleton active paragraph={{ rows: 4 }} />
        </Card>
      );
    }

    if (!status || !healthState) return null;

    return (
      <Card
        title="Проверка техканала"
        className="mb-4"
        data-testid="discord-health-card"
      >
        <div className="mb-4 flex flex-wrap items-center gap-3">
          <StatePill
            label={healthState.label}
            tone={healthState.tone}
            testId="discord-health-state"
          />
          <span className="text-sm text-[var(--site-text-secondary)]">
            {status.healthCheckConfigured
              ? "Техканал настроен, проверка активна"
              : "Техканал не настроен, проверка выключена"}
          </span>
        </div>

        {status.healthCheckConfigured ? (
          <dl className="grid grid-cols-1 gap-x-6 gap-y-3 sm:grid-cols-2">
            <InfoRow label="Канал">
              {status.healthCheckChannelId?.trim() || "—"}
            </InfoRow>
            <InfoRow label="Последний запуск">
              {formatDiscordDateTime(status.healthCheckLastRunAtUtc)}
            </InfoRow>
            <InfoRow label="Последний успех">
              {formatDiscordDateTime(status.healthCheckLastSuccessAtUtc)}
            </InfoRow>
            <InfoRow label="RTT">
              {typeof status.healthCheckLastLatencyMs === "number"
                ? `${status.healthCheckLastLatencyMs} мс`
                : "—"}
            </InfoRow>
            <InfoRow label="Следующий запуск">
              {formatDiscordDateTime(status.healthCheckNextRunAtUtc)}
            </InfoRow>
            <InfoRow label="Последовательных промахов">
              {status.healthCheckConsecutiveFailures ?? 0}
            </InfoRow>
            <InfoRow label="Последняя ошибка">
              {status.healthCheckLastError?.trim() || "—"}
            </InfoRow>
          </dl>
        ) : (
          <div className="space-y-3">
            <StateBlock.Empty description="Техканал не настроен — проверка выключена. Выберите канал в разделе «Технический канал» ниже." />
            {status.healthCheckLastError?.trim() && (
              <Alert
                type="error"
                showIcon
                title="Последняя ошибка проверки"
                description={status.healthCheckLastError}
              />
            )}
          </div>
        )}

        <div className="mt-4 flex flex-wrap items-center gap-3 border-t border-[var(--site-border-primary)] pt-4">
          <Button
            onClick={() => void handleRunHealthCheck()}
            loading={healthRunLoading}
            disabled={healthRunLoading}
            aria-label="Проверить"
            data-testid="discord-health-run-button"
          >
            Проверить
          </Button>
          {healthRunLoading && (
            <span
              role="status"
              className="text-sm text-[var(--site-text-secondary)]"
            >
              Проверка выполняется… Это может занять до 35 секунд.
            </span>
          )}
        </div>
        <FeedbackAlert
          feedback={healthRunFeedback}
          testId="discord-health-run-feedback"
          onClose={() => setHealthRunFeedback(null)}
        />
      </Card>
    );
  };

  const renderChannelCard = () => {
    const currentSavedLabel = status
      ? (savedChannelId ?? "не задан")
      : "неизвестен (статус не загружен)";

    return (
      <Card
        title="Технический канал"
        className="mb-4"
        data-testid="discord-channel-card"
      >
        <p className="mt-0 mb-4 text-sm text-[var(--site-text-secondary)]">
          Текущий сохранённый канал:{" "}
          <strong
            className="break-all text-[var(--site-text-primary)]"
            data-testid="discord-current-channel"
          >
            {currentSavedLabel}
          </strong>
        </p>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          <div className="min-w-0">
            <label
              htmlFor="discord-channel-select"
              className="mb-1 block text-sm font-medium"
            >
              Канал из списка
            </label>
            <Select<string>
              id="discord-channel-select"
              className="w-full"
              showSearch
              allowClear
              optionFilterProp="label"
              options={channelGroups}
              value={selectValue}
              loading={channelsLoading}
              disabled={!hasChannelOptions}
              placeholder={
                channelsLoading
                  ? "Загрузка…"
                  : channelsError
                    ? "Список каналов недоступен"
                    : hasChannelOptions
                      ? "Выберите канал"
                      : "Нет доступных каналов"
              }
              onChange={value => handleChannelDraftChange(value ?? "")}
              aria-label="Канал из списка"
            />
            {channelsLoading && (
              <p
                role="status"
                className="mt-2 mb-0 text-xs text-[var(--site-text-secondary)]"
              >
                Загрузка каналов…
              </p>
            )}
            {channelsError && (
              <Alert
                className="mt-2"
                type="warning"
                showIcon
                title="Не удалось загрузить каналы бота"
                description={`${messageOf(channelsError, "Ошибка сети")}. Список недоступен — введите ID вручную.`}
                action={
                  <Button size="small" onClick={retryChannels}>
                    Повторить
                  </Button>
                }
                data-testid="discord-channels-error"
              />
            )}
            {!channelsLoading && !channelsError && channels.length === 0 && (
              <p
                className="mt-2 mb-0 text-xs text-[var(--site-text-secondary)]"
                data-testid="discord-channels-empty"
              >
                Бот не видит текстовых каналов — введите ID вручную.
              </p>
            )}
          </div>

          <div className="min-w-0">
            <label
              htmlFor="discord-channel-manual-id"
              className="mb-1 block text-sm font-medium"
            >
              ID канала вручную
            </label>
            <Input
              id="discord-channel-manual-id"
              value={channelDraft}
              onChange={event => handleChannelDraftChange(event.target.value)}
              placeholder="Например, 1234567890123456789"
              inputMode="numeric"
              autoComplete="off"
              allowClear
              status={channelValidationError ? "error" : undefined}
              aria-invalid={channelValidationError ? true : undefined}
              aria-describedby="discord-channel-help"
            />
            <p
              id="discord-channel-help"
              className={`mt-2 mb-0 text-xs ${
                channelValidationError
                  ? "text-[var(--site-text-danger)]"
                  : "text-[var(--site-text-secondary)]"
              }`}
            >
              {channelValidationError ??
                (trimmedChannelDraft
                  ? "Положительный числовой ID текстового канала Discord."
                  : "Выберите канал из списка или введите его ID вручную.")}
            </p>
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center gap-3 border-t border-[var(--site-border-primary)] pt-4">
          <Button
            type="primary"
            onClick={() => void handleSaveChannel()}
            loading={channelAction === "save"}
            disabled={!canSaveChannel}
            aria-label="Сохранить"
            data-testid="discord-save-channel"
          >
            Сохранить
          </Button>
          <Button
            danger
            onClick={() => void handleClearChannel()}
            loading={channelAction === "clear"}
            disabled={channelAction !== null || !savedChannelId}
            aria-label="Очистить"
            data-testid="discord-clear-channel"
          >
            Очистить
          </Button>
        </div>
        <FeedbackAlert
          feedback={channelFeedback}
          testId="discord-channel-feedback"
          onClose={() => setChannelFeedback(null)}
        />
      </Card>
    );
  };

  return (
    <div
      className="mx-auto min-h-screen w-full max-w-[1200px] px-5 py-8 sm:px-6"
      data-testid="page-discord"
    >
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Discord
        </h1>
        <Button
          type="default"
          size="small"
          onClick={refreshStatus}
          loading={statusLoading}
          disabled={statusLoading}
          aria-label="Обновить статус"
          icon={
            statusLoading ? undefined : (
              <RefreshCw size={14} aria-hidden="true" />
            )
          }
        >
          Обновить статус
        </Button>
      </div>
      <p className="mt-0 mb-6 text-sm text-[var(--site-text-secondary)]">
        Состояние Discord gateway, технический канал для проверки связи и ручное
        переподключение. Изменяющие действия требуют ключ доступа X-Api-Key.
      </p>

      {statusFetchError && (
        <Alert
          className="mb-4"
          type="error"
          showIcon
          title="Не удалось обновить статус Discord"
          description={statusFetchError}
          action={
            <Button size="small" onClick={refreshStatus}>
              Повторить
            </Button>
          }
          data-testid="discord-status-refresh-error"
        />
      )}

      {statusError && !status ? (
        <>
          <Card className="mb-4" data-testid="discord-status-error-card">
            <StateBlock.Error
              title="Не удалось загрузить статус Discord"
              subTitle={messageOf(statusError, "Ошибка сети")}
              extra={<Button onClick={refreshStatus}>Повторить</Button>}
            />
          </Card>
          {renderChannelCard()}
        </>
      ) : (
        <>
          {renderGatewayCard()}
          {renderHealthCard()}
          {renderChannelCard()}
        </>
      )}
    </div>
  );
};

export default DiscordPage;
