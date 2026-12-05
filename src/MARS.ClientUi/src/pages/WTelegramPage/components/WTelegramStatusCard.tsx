import { Alert, Button, Card, Tag, Typography } from "antd";
import { memo } from "react";

import { StateBlock } from "@/components/ui";

import type { WTelegramClientStatus } from "../WTelegramPage.types";

const { Text } = Typography;

interface WTelegramStatusCardProps {
  status: WTelegramClientStatus | undefined;
  loading: boolean;
  error: Error | null;
  onRetry: () => void;
}

const WTelegramStatusCard = memo(
  ({ status, loading, error, onRetry }: WTelegramStatusCardProps) => (
    <Card title="Статус" className="mb-6" data-testid="wtelegram-status-card">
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
        <div className="flex flex-col gap-3" role="status" aria-live="polite">
          <div>
            <Text strong>Авторизован: </Text>
            <Tag
              color={status.isAuthenticated ? "green" : "red"}
              data-testid="wtelegram-auth-tag"
            >
              {status.isAuthenticated ? "Да" : "Нет"}
            </Tag>
          </div>
          {status.userId != undefined && (
            <div data-testid="wtelegram-user-id">
              <Text strong>User ID: </Text>
              <Text>{status.userId}</Text>
            </div>
          )}
          {status.username && (
            <div data-testid="wtelegram-username">
              <Text strong>Username: </Text>
              <Text>@{status.username}</Text>
            </div>
          )}
          {status.phone && (
            <div data-testid="wtelegram-phone">
              <Text strong>Телефон: </Text>
              <Text>{status.phone}</Text>
            </div>
          )}
          {status.errorMessage && (
            <Alert
              type="error"
              message={status.errorMessage}
              data-testid="wtelegram-status-error"
            />
          )}
          {status.isAwaitingCode && (
            <div>
              <Tag color="orange" data-testid="wtelegram-awaiting-code-tag">
                Ожидает код верификации
              </Tag>
            </div>
          )}
        </div>
      ) : (
        <StateBlock.Empty description="Статус клиента недоступен" />
      )}
    </Card>
  )
);

WTelegramStatusCard.displayName = "WTelegramStatusCard";

export default WTelegramStatusCard;
