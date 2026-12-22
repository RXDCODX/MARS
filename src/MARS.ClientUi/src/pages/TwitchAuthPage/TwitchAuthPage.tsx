import { Alert, Button, Spin, Tag, Typography } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";

import { TwitchAuth } from "@/shared/api/http-clients/TwitchAuth";
import TwitchAccountsStatus from "@/components/TwitchAccountsStatus/TwitchAccountsStatus";
import type { TwitchAuthStatus as SharedTwitchAuthStatus } from "@/components/TwitchAccountsStatus/TwitchAccountsStatus";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./TwitchAuthPage.module.scss";

const { Text } = Typography;

const POLL_INTERVAL_MS = 3000;

type TwitchAuthStatus = SharedTwitchAuthStatus;

interface TwitchAuthOperationResult {
  success: boolean;
  message: string;
  errorDetails?: string | null;
}

const TwitchAuthPage: React.FC = () => {
  const { showToast } = useToastModal();
  const api = useMemo(() => new TwitchAuth(), []);

  const [status, setStatus] = useState<TwitchAuthStatus | null>(null);
  const [reconnecting, setReconnecting] = useState(false);
  const [error, setError] = useState("");

  const fetchStatus = useCallback(async () => {
    try {
      const res = await api.twitchAuthStatusList();
      setStatus(res.data?.result as TwitchAuthStatus);
    } catch {
      // silent on poll
    }
  }, [api]);

  useEffect(() => {
    void fetchStatus();
    const interval = setInterval(() => void fetchStatus(), POLL_INTERVAL_MS);
    return () => clearInterval(interval);
  }, [fetchStatus]);

  const handleReconnect = useCallback(async () => {
    setReconnecting(true);
    setError("");
    try {
      const res = await api.twitchAuthReconnectCreate();
      const result = res.data as TwitchAuthOperationResult;
      showToast(result.message || "Переподключение запущено", "success");
      await fetchStatus();
    } catch (error_: unknown) {
      const message =
        error_ instanceof Error ? error_.message : "Ошибка переподключения";
      setError(message);
      showToast(message, "error");
    } finally {
      setReconnecting(false);
    }
  }, [api, fetchStatus, showToast]);

  const [authorizingAccount, setAuthorizingAccount] = useState<string | null>(null);

  const handleAuthorize = useCallback(
    async (account: "owner" | "bot") => {
      setAuthorizingAccount(account);
      setError("");
      try {
        const res = await api.twitchAuthAuthorizeUrlList({ account });
        const url = res.data?.result as string;
      if (url) {
        window.open(url, "_blank", "noopener,noreferrer");
      } else {
        throw new Error("Не удалось получить URL авторизации");
      }
    } catch (error_: unknown) {
      const message =
        error_ instanceof Error
          ? error_.message
          : "Ошибка получения URL авторизации";
      setError(message);
      showToast(message, "error");
    } finally {
      setAuthorizingAccount(null);
    }
  }, [api, showToast]);

  const formatTime = (iso?: string | null): string => {
    if (!iso) return "—";
    try {
      return new Date(iso).toLocaleString("ru-RU");
    } catch {
      return iso;
    }
  };

  return (
    <div data-testid="page-twitch-auth" className={styles.page}>
      <header className={styles.header}>
        <h1>Twitch</h1>
        <p>Состояние подключения бота, токен и повторная авторизация.</p>
      </header>

      {error && (
        <Alert
          type="error"
          message={error}
          closable
          onClose={() => setError("")}
          className={styles.alert}
          data-testid="twitch-auth-error-alert"
        />
      )}

      <TwitchAccountsStatus pollMs={POLL_INTERVAL_MS} />

      <div className={styles.panel}>
        <section
          className={styles.section}
          data-testid="twitch-auth-status-card"
        >
          <h2 className={styles.sectionTitle}>Подключение</h2>
          {status === null ? (
            <Spin data-testid="twitch-auth-loading" />
          ) : (
            <dl className={styles.rows}>
              <div className={styles.row}>
                <dt>Чат</dt>
                <dd>
                  <Tag
                    color={status.isChatConnected ? "green" : "red"}
                    data-testid="twitch-chat-connected-tag"
                  >
                    {status.isChatConnected ? "Подключён" : "Отключён"}
                  </Tag>
                </dd>
              </div>
              <div className={styles.row}>
                <dt>EventSub</dt>
                <dd>
                  <Tag
                    color={status.isEventSubConnected ? "green" : "red"}
                    data-testid="twitch-eventsub-connected-tag"
                  >
                    {status.isEventSubConnected ? "Подключён" : "Отключён"}
                  </Tag>
                </dd>
              </div>
              {status.joinedChannels && (
                <div
                  className={styles.row}
                  data-testid="twitch-joined-channels"
                >
                  <dt>Каналы</dt>
                  <dd>{status.joinedChannels}</dd>
                </div>
              )}
              <div className={styles.row} data-testid="twitch-last-connected">
                <dt>Последнее подключение</dt>
                <dd>{formatTime(status.lastConnectedAt)}</dd>
              </div>
              <div
                className={styles.row}
                data-testid="twitch-last-disconnected"
              >
                <dt>Последнее отключение</dt>
                <dd>{formatTime(status.lastDisconnectedAt)}</dd>
              </div>
              {status.lastDisconnectReason && (
                <div
                  className={styles.row}
                  data-testid="twitch-disconnect-reason"
                >
                  <dt>Причина отключения</dt>
                  <dd>
                    <Text type="danger">{status.lastDisconnectReason}</Text>
                  </dd>
                </div>
              )}
              <div
                className={styles.row}
                data-testid="twitch-reconnect-attempts"
              >
                <dt>Попытки переподключения</dt>
                <dd>{status.reconnectAttempts}</dd>
              </div>
              {status.isReconnecting && (
                <div className={styles.row}>
                  <dt>Состояние</dt>
                  <dd>
                    <Tag color="orange" data-testid="twitch-reconnecting-tag">
                      Переподключение
                    </Tag>
                  </dd>
                </div>
              )}
              <div
                className={styles.row}
                data-testid="twitch-active-chat-account"
              >
                <dt>Активный чат</dt>
                <dd>{status.activeChatAccount ?? "—"}</dd>
              </div>
              {status.isChatFallback && (
                <Alert
                  type="warning"
                  message="Бот не авторизован — чат временно работает под владельцем"
                  data-testid="twitch-chat-fallback-warning"
                  className={styles.alert}
                />
              )}
            </dl>
          )}
        </section>

        {(["owner", "bot"] as const).map(kind => {
          const account = kind === "owner" ? status?.owner : status?.bot;
          const name =
            account?.displayName || account?.login || (kind === "owner" ? "rxdcodx" : "catisaai");
          return (
            <section
              key={kind}
              className={styles.section}
              data-testid={`twitch-auth-${kind}-account-card`}
            >
              <h2 className={styles.sectionTitle}>
                {kind === "owner" ? "Владелец" : "Бот"} (
                {kind === "owner" ? "rxdcodx" : "catisaai"})
              </h2>
              {status === null ? (
                <Spin data-testid={`twitch-auth-${kind}-loading`} />
              ) : (
                <dl className={styles.rows}>
                  <div className={styles.row}>
                    <dt>Аккаунт</dt>
                    <dd data-testid={`twitch-${kind}-account-name`}>{name}</dd>
                  </div>
                  <div className={styles.row}>
                    <dt>Роль подключения</dt>
                    <dd>{kind === "owner" ? "EventSub" : "Чат"}</dd>
                  </div>
                  <div className={styles.row}>
                    <dt>Токен</dt>
                    <dd>
                      <Tag
                        color={account?.hasToken ? (account.isTokenValid ? "green" : account.needsReauth ? "orange" : "red") : "red"}
                        data-testid={`twitch-${kind}-token-has-tag`}
                      >
                        {account?.hasToken
                          ? account.isTokenValid
                            ? "Получен"
                            : account.needsReauth
                              ? "Требует повторной авторизации"
                              : "Истёк"
                          : "Отсутствует"}
                      </Tag>
                    </dd>
                  </div>
                  <div className={styles.row} data-testid={`twitch-${kind}-token-created`}>
                    <dt>Создан</dt>
                    <dd>{formatTime(account?.createdAt)}</dd>
                  </div>
                  <div className={styles.row} data-testid={`twitch-${kind}-token-expires`}>
                    <dt>Истекает</dt>
                    <dd>{formatTime(account?.expiresAt)}</dd>
                  </div>
                  <div className={styles.row}>
                    <dt>Статус токена</dt>
                    <dd>
                      <Tag
                        color={account?.isTokenValid ? "green" : "red"}
                        data-testid={`twitch-${kind}-token-expired-tag`}
                      >
                        {account?.isTokenValid ? "Действителен" : "Истёк"}
                      </Tag>
                    </dd>
                  </div>
                </dl>
              )}
              <Button
                type="primary"
                onClick={() => void handleAuthorize(kind)}
                loading={authorizingAccount === kind}
                data-testid={`button-authorize-${kind}`}
                style={{ marginTop: 8 }}
              >
                {kind === "owner"
                  ? "Авторизовать владельца (rxdcodx)"
                  : "Авторизовать бота (catisaai)"}
              </Button>
            </section>
          );
        })}

        <section
          className={styles.section}
          data-testid="twitch-auth-authorize-card"
        >
          <h2 className={styles.sectionTitle}>Авторизация</h2>
          <p className={styles.sectionText}>
            Отдельная авторизация для владельца и бота. После успеха статус
            обновится автоматически.
          </p>
        </section>

        <section
          className={styles.section}
          data-testid="twitch-auth-controls-card"
        >
          <h2 className={styles.sectionTitle}>Управление</h2>
          <p className={styles.sectionText}>
            Переподключение перезапускает чат и EventSub с текущим токеном.
          </p>
          <Button
            onClick={() => void handleReconnect()}
            loading={reconnecting}
            data-testid="button-reconnect"
          >
            Переподключить
          </Button>
        </section>
      </div>
    </div>
  );
};

export default TwitchAuthPage;
