import { Alert, Card, Spin, Tag, Typography } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";

import { TwitchAuth } from "@/shared/api/http-clients/TwitchAuth";

import styles from "./TwitchAccountsStatus.module.scss";

const { Text } = Typography;

export interface TwitchAccountStatus {
  accountKind?: string | number | null;
  accountId?: string | null;
  login?: string | null;
  displayName?: string | null;
  hasToken: boolean;
  isTokenValid: boolean;
  needsReauth: boolean;
  createdAt?: string | null;
  expiresAt?: string | null;
}

export interface TwitchAuthStatus {
  isChatConnected: boolean;
  isEventSubConnected: boolean;
  joinedChannels: string;
  lastConnectedAt?: string | null;
  lastDisconnectedAt?: string | null;
  lastDisconnectReason?: string | null;
  reconnectAttempts: number;
  isReconnecting: boolean;
  hasToken: boolean;
  tokenWhenCreated?: string | null;
  tokenExpiresIn?: string | null;
  isTokenExpired: boolean;
  owner?: TwitchAccountStatus | null;
  bot?: TwitchAccountStatus | null;
  activeChatAccount?: string | null;
  isChatFallback: boolean;
}

export interface TwitchAccountsStatusProps {
  pollMs?: number;
}

const EXPECTED_NAMES: Record<"owner" | "bot", string> = {
  owner: "rxdcodx",
  bot: "catisaai",
};

const ROLE_LABEL: Record<"owner" | "bot", string> = {
  owner: "EventSub",
  bot: "Чат",
};

const formatTime = (iso?: string | null): string => {
  if (!iso) return "—";
  try {
    return new Date(iso).toLocaleString("ru-RU");
  } catch {
    return iso;
  }
};

const tokenLabel = (account: TwitchAccountStatus | null | undefined): string => {
  if (!account?.hasToken) return "Нет";
  if (account.isTokenValid) return "Действителен";
  if (account.needsReauth) return "Требует повторной авторизации";
  return "Истёк";
};

const tokenColor = (
  account: TwitchAccountStatus | null | undefined
): "green" | "red" | "orange" => {
  if (!account?.hasToken) return "red";
  if (account.isTokenValid) return "green";
  if (account.needsReauth) return "orange";
  return "red";
};

const TwitchAccountsStatus: React.FC<TwitchAccountsStatusProps> = ({
  pollMs = 30_000,
}) => {
  const api = useMemo(() => new TwitchAuth(), []);
  const [status, setStatus] = useState<TwitchAuthStatus | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const fetchStatus = useCallback(async () => {
    try {
      const res = await api.twitchAuthStatusList();
      setStatus((res.data?.result as TwitchAuthStatus) ?? null);
      setError("");
    } catch (error_: unknown) {
      setError(
        error_ instanceof Error ? error_.message : "Ошибка получения статуса"
      );
    } finally {
      setLoading(false);
    }
  }, [api]);

  useEffect(() => {
    void fetchStatus();
    const interval = setInterval(() => void fetchStatus(), pollMs);
    return () => clearInterval(interval);
  }, [fetchStatus, pollMs]);

  const accounts: Array<"owner" | "bot"> = ["owner", "bot"];

  return (
    <div
      className={styles.container}
      data-testid="twitch-accounts-status"
    >
      {loading && status === null ? (
        <Spin data-testid="twitch-accounts-status-loading" />
      ) : error && status === null ? (
        <Alert type="error" message={error} />
      ) : (
        <>
          {error && (
            <Alert
              type="warning"
              message={error}
              className={styles.warning}
              data-testid="twitch-accounts-status-error"
            />
          )}
          <div className={styles.accounts}>
            {accounts.map(kind => {
              const account = kind === "owner" ? status?.owner : status?.bot;
              const name =
                account?.displayName || account?.login || EXPECTED_NAMES[kind];
              return (
                <Card
                  key={kind}
                  size="small"
                  className={styles.accountCard}
                  data-testid={`twitch-account-${kind}`}
                >
                  <div className={styles.accountHeader}>
                    <Text strong>
                      {kind === "owner" ? "Владелец" : "Бот"} ({EXPECTED_NAMES[kind]})
                    </Text>
                    <Tag color="blue">{ROLE_LABEL[kind]}</Tag>
                  </div>
                  <div className={styles.accountName} data-testid={`twitch-account-${kind}-name`}>
                    {name}
                  </div>
                  <dl className={styles.rows}>
                    <div className={styles.row}>
                      <dt>Токен</dt>
                      <dd>
                        <Tag
                          color={tokenColor(account)}
                          data-testid={`twitch-account-${kind}-token-tag`}
                        >
                          {tokenLabel(account)}
                        </Tag>
                      </dd>
                    </div>
                    <div className={styles.row}>
                      <dt>Создан</dt>
                      <dd data-testid={`twitch-account-${kind}-created`}>
                        {formatTime(account?.createdAt)}
                      </dd>
                    </div>
                    <div className={styles.row}>
                      <dt>Истекает</dt>
                      <dd data-testid={`twitch-account-${kind}-expires`}>
                        {formatTime(account?.expiresAt)}
                      </dd>
                    </div>
                  </dl>
                </Card>
              );
            })}
          </div>

          {status?.isChatFallback && (
            <Alert
              type="warning"
              message="Бот не авторизован — чат временно работает под владельцем"
              data-testid="twitch-chat-fallback-warning"
              className={styles.warning}
            />
          )}

          <div className={styles.footer}>
            <Text type="secondary">
              Активный чат: {status?.activeChatAccount ?? "—"}
            </Text>
            <Link to="/twitch-auth">
              <Text type="secondary">Подробнее</Text>
            </Link>
          </div>
        </>
      )}
    </div>
  );
};

export default TwitchAccountsStatus;
