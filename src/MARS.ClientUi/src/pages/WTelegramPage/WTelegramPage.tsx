import { Alert, Button, Card, Typography } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";

import type { VerificationCodeRequest } from "@/shared/api";
import { WTelegram } from "@/shared/api/http-clients/WTelegram";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import { VerificationCodeCard, WTelegramStatusCard } from "./components";
import type {
  WTelegramClientStatus,
  WTelegramOperationResult,
} from "./WTelegramPage.types";

const { Title } = Typography;

const POLL_INTERVAL_MS = 3000;

const WTelegramPage: React.FC = () => {
  const { showToast } = useToastModal();
  const api = useMemo(() => new WTelegram(), []);

  const [code, setCode] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [reloginLoading, setReloginLoading] = useState(false);
  const [error, setError] = useState("");
  const [pollTick, setPollTick] = useState(0);

  useEffect(() => {
    const interval = setInterval(
      () => setPollTick(tick => tick + 1),
      POLL_INTERVAL_MS
    );
    return () => clearInterval(interval);
  }, []);

  const {
    data: status,
    loading,
    error: statusError,
    retry: refreshStatus,
  } = useAsyncResource<WTelegramClientStatus>(
    async signal => {
      const response = await api.wTelegramStatusList({ signal });
      return response.data as WTelegramClientStatus;
    },
    [api, pollTick]
  );

  const handleRelogin = useCallback(async () => {
    setReloginLoading(true);
    setError("");
    try {
      const response = await api.wTelegramReloginCreate();
      const result = response.data as WTelegramOperationResult;
      showToast(result.message || "Переавторизация запущена", "success");
      refreshStatus();
    } catch (error_: unknown) {
      const message =
        error_ instanceof Error ? error_.message : "Ошибка переавторизации";
      setError(message);
      showToast(message, "error");
    } finally {
      setReloginLoading(false);
    }
  }, [api, refreshStatus, showToast]);

  const handleSubmitCode = useCallback(async () => {
    const trimmed = code.trim();
    if (!trimmed) {
      return;
    }

    setSubmitting(true);
    setError("");
    try {
      const payload: VerificationCodeRequest = { code: trimmed };
      const response = await api.wTelegramVerificationCodeCreate(payload);
      const result = response.data as WTelegramOperationResult;
      showToast(result.message || "Код отправлен", "success");
      setCode("");
      refreshStatus();
    } catch (error_: unknown) {
      const message =
        error_ instanceof Error ? error_.message : "Ошибка отправки кода";
      setError(message);
      showToast(message, "error");
    } finally {
      setSubmitting(false);
    }
  }, [api, code, refreshStatus, showToast]);

  return (
    <div
      data-testid="page-wtelegram"
      className="mx-auto min-h-screen w-full max-w-3xl px-6 py-8"
    >
      <Title level={2}>WTelegram Клиент</Title>

      {error && (
        <Alert
          type="error"
          message={error}
          closable
          onClose={() => setError("")}
          className="mb-4"
          data-testid="wtelegram-error-alert"
        />
      )}

      <WTelegramStatusCard
        status={status}
        loading={loading}
        error={statusError}
        onRetry={refreshStatus}
      />

      {status?.isAwaitingCode && (
        <VerificationCodeCard
          code={code}
          submitting={submitting}
          onCodeChange={setCode}
          onSubmit={() => void handleSubmitCode()}
        />
      )}

      <Card
        title="Управление"
        className="mb-6"
        data-testid="wtelegram-controls-card"
      >
        <Button
          onClick={() => void handleRelogin()}
          loading={reloginLoading}
          data-testid="button-relogin"
        >
          Переавторизация
        </Button>
      </Card>
    </div>
  );
};

export default WTelegramPage;
