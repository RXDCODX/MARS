import { Alert, Button, Tag } from "antd";
import { memo } from "react";

import { StateBlock } from "@/components/ui";

import styles from "../WTelegramPage.module.scss";
import type { WTelegramClientStatus } from "../WTelegramPage.types";

interface WTelegramStatusCardProperties {
  status: WTelegramClientStatus | undefined;
  loading: boolean;
  error: Error | null;
  onRetry: () => void;
}

const WTelegramStatusCard = memo(
  ({ status, loading, error, onRetry }: WTelegramStatusCardProperties) => (
    <section className={styles.section} data-testid="wtelegram-status-card">
      <h2 className={styles.sectionTitle}>Статус</h2>
      {!status && loading ? (
        <div data-testid="wtelegram-loading">
          <StateBlock.Loading description="Загрузка статуса клиента..." />
        </div>
      ) : !status && error ? (
        <StateBlock.Error
          title="Не удалось получить статус"
          subTitle={error.message}
          extra={<Button onClick={onRetry}>Повторить</Button>}
        />
      ) : status ? (
        <dl
          className={styles.rows}
          role="status"
          aria-live="polite"
          aria-label="Статус WTelegram"
        >
          <div className={styles.row}>
            <dt>Авторизован</dt>
            <dd>
              <Tag
                color={status.isAuthenticated ? "green" : "red"}
                data-testid="wtelegram-auth-tag"
              >
                {status.isAuthenticated ? "Да" : "Нет"}
              </Tag>
            </dd>
          </div>
          {status.userId != undefined && (
            <div className={styles.row} data-testid="wtelegram-user-id">
              <dt>User ID</dt>
              <dd>{status.userId}</dd>
            </div>
          )}
          {status.username && (
            <div className={styles.row} data-testid="wtelegram-username">
              <dt>Username</dt>
              <dd>@{status.username}</dd>
            </div>
          )}
          {status.phone && (
            <div className={styles.row} data-testid="wtelegram-phone">
              <dt>Телефон</dt>
              <dd>{status.phone}</dd>
            </div>
          )}
          {status.isAwaitingCode && (
            <div className={styles.row}>
              <dt>Состояние</dt>
              <dd>
                <Tag color="orange" data-testid="wtelegram-awaiting-code-tag">
                  Ожидает код
                </Tag>
              </dd>
            </div>
          )}
          {status.errorMessage && (
            <div className={styles.row}>
              <dt>Ошибка</dt>
              <dd>
                <Alert
                  type="error"
                  message={status.errorMessage}
                  data-testid="wtelegram-status-error"
                />
              </dd>
            </div>
          )}
        </dl>
      ) : (
        <StateBlock.Empty description="Статус клиента недоступен" />
      )}
    </section>
  )
);

WTelegramStatusCard.displayName = "WTelegramStatusCard";

export default WTelegramStatusCard;
