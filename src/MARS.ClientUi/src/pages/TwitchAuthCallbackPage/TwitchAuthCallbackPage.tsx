import { Alert, Button, Spin, Tag, Typography } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";

import { TwitchAuth } from "@/shared/api/http-clients/TwitchAuth";
import TwitchAccountsStatus from "@/components/TwitchAccountsStatus/TwitchAccountsStatus";

import styles from "./TwitchAuthCallbackPage.module.scss";

const { Text } = Typography;

const POLL_INTERVAL_MS = 3000;
const AUTO_CLOSE_DELAY_MS = 4000;

interface TwitchAuthStatus {
  hasToken: boolean;
  isTokenExpired: boolean;
}

const successMessage = (account: string | null): string => {
  if (account === "owner") return "Авторизация владельца Twitch прошла успешно";
  if (account === "bot") return "Авторизация бота Twitch прошла успешно";
  return "Авторизация Twitch прошла успешно";
};

const errorMessage = (account: string | null): string => {
  if (account === "owner") return "Ошибка авторизации владельца Twitch";
  if (account === "bot") return "Ошибка авторизации бота Twitch";
  return "Ошибка авторизации Twitch";
};

const TwitchAuthCallbackPage: React.FC = () => {
  const [searchParams] = useSearchParams();
  const api = useMemo(() => new TwitchAuth(), []);

  const status = searchParams.get("status");
  const message = searchParams.get("message");
  const account = searchParams.get("account");

  const [authStatus, setAuthStatus] = useState<TwitchAuthStatus | null>(null);
  const [loading, setLoading] = useState(true);

  const fetchStatus = useCallback(async () => {
    try {
      const res = await api.twitchAuthStatusList();
      const result = res.data?.result as TwitchAuthStatus | undefined;
      if (result) {
        setAuthStatus(result);
      }
    } catch {
      // silent on poll
    } finally {
      setLoading(false);
    }
  }, [api]);

  useEffect(() => {
    void fetchStatus();
    const interval = setInterval(() => void fetchStatus(), POLL_INTERVAL_MS);
    return () => clearInterval(interval);
  }, [fetchStatus]);

  useEffect(() => {
    if (status !== "success") {
      return;
    }
    // После успешного OAuth поднимаем чат сразу, не дожидаясь 30-секундного
    // health-check: токен уже в БД, достаточно попросить сервис переподключиться.
    void api.twitchAuthReconnectCreate().catch(() => {
      // молчим: health-check поднимет чат сам
    });
    // Вкладка открыта скриптом (window.open) — закрываем её сами после того,
    // как результат показан. Для захода по ссылке из Telegram close() не сработает,
    // поэтому дополнительно показываем кнопку «Закрыть вкладку».
    if (window.opener) {
      const timer = window.setTimeout(() => {
        try {
          window.close();
        } catch {
          // ignore
        }
      }, AUTO_CLOSE_DELAY_MS);
      return () => window.clearTimeout(timer);
    }
    return undefined;
  }, [status, api]);

  const handleManualClose = useCallback(() => {
    try {
      window.close();
    } catch {
      // ignore
    }
  }, []);

  const isSuccess = status === "success";

  return (
    <div data-testid="page-twitch-auth-callback" className={styles.page}>
      <header className={styles.header}>
        <h1>Авторизация Twitch</h1>
        <p>Результат входа и состояние токена.</p>
      </header>

      {status === null && (
        <Alert
          type="info"
          message="Результат авторизации неизвестен"
          description="Откройте страницу Twitch Auth и повторите вход."
          showIcon
          className={styles.alert}
          data-testid="twitch-auth-callback-unknown"
        />
      )}

      {isSuccess && (
        <Alert
          type="success"
          message={successMessage(account)}
          description={
            message
              ? message
              : "Токен получен. Эту вкладку можно закрыть, статус обновится автоматически."
          }
          showIcon
          closable
          className={styles.alert}
          data-testid="twitch-auth-callback-success"
        />
      )}

      {status === "error" && (
        <Alert
          type="error"
          message={errorMessage(account)}
          description={message || "Не удалось завершить авторизацию."}
          showIcon
          closable
          className={styles.alert}
          data-testid="twitch-auth-callback-error"
        />
      )}

      <TwitchAccountsStatus />

      <div className={styles.panel}>
        <section
          className={styles.section}
          data-testid="twitch-auth-callback-status-card"
        >
          <h2 className={styles.sectionTitle}>Статус токена</h2>
          {loading && authStatus === null ? (
            <Spin data-testid="twitch-auth-callback-loading" />
          ) : (
            <div className={styles.statusRow}>
              <Text type="secondary">Токен</Text>
              <span className={styles.statusValue}>
                <Tag
                  color={authStatus?.hasToken ? "green" : "red"}
                  data-testid="twitch-auth-callback-has-token-tag"
                >
                  {authStatus?.hasToken ? "Получен" : "Отсутствует"}
                </Tag>
                {authStatus?.isTokenExpired && (
                  <Tag
                    color="red"
                    data-testid="twitch-auth-callback-expired-tag"
                  >
                    Истёк
                  </Tag>
                )}
              </span>
            </div>
          )}
        </section>

        <section
          className={styles.section}
          data-testid="twitch-auth-callback-actions-card"
        >
          <h2 className={styles.sectionTitle}>Действия</h2>
          <div className={styles.actions}>
            <Link to="/twitch-auth">
              <Button type="primary" data-testid="button-go-to-twitch-auth">
                К странице Twitch Auth
              </Button>
            </Link>
            {window.opener && (
              <Button
                onClick={handleManualClose}
                data-testid="button-close-tab"
              >
                Закрыть вкладку
              </Button>
            )}
          </div>
        </section>
      </div>
    </div>
  );
};

export default TwitchAuthCallbackPage;
