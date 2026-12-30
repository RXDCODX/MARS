/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { Alert, Button } from "antd";

import type { UseVoiceActivationPauseResult } from "../useVoiceActivationPause";

type Properties = {
  status: UseVoiceActivationPauseResult;
};

export const VoiceActivationControls: React.FC<Properties> = ({ status }) => {
  const isLoading = status.loading && !status.settings;
  const statusText = isLoading
    ? "Проверка статуса распознавания…"
    : status.settings
      ? status.isPaused
        ? "Распознавание приостановлено"
        : "Распознавание активно"
      : "Статус распознавания недоступен";
  const disabled = status.pending || status.loading || !status.settings;

  return (
    <div
      className="voice-activation-controls"
      data-testid="voice-activation-controls"
    >
      <p
        className="voice-activation-status"
        data-testid="voice-activation-status"
        data-paused={status.isPaused ? "true" : "false"}
        role="status"
        aria-live="polite"
      >
        {statusText}
      </p>

      {status.isPaused ? (
        <Button
          type="primary"
          loading={status.pending}
          disabled={disabled}
          onClick={() => void status.setPaused(false)}
          data-testid="button-resume-recognition"
        >
          Возобновить распознавание
        </Button>
      ) : (
        <Button
          loading={status.pending}
          disabled={disabled}
          onClick={() => void status.setPaused(true)}
          data-testid="button-pause-recognition"
        >
          Приостановить распознавание
        </Button>
      )}

      {status.error ? (
        <Alert
          type="error"
          message={status.error}
          style={{ width: "100%", margin: 0 }}
          data-testid="voice-activation-error"
        />
      ) : undefined}
    </div>
  );
};
