import { Alert, Button, Input } from "antd";
import { memo } from "react";

import type { DemoFeedback } from "../useBillboardDemo";

interface DemoControlsProps {
  testMessage: string;
  onTestMessageChange: (value: string) => void;
  onSendTestMessage: () => void;
  onSendRandomMessages: () => void;
  onSendEmoteMessages: () => void;
  feedback: DemoFeedback | null;
}

const feedbackType = {
  success: "success",
  error: "error",
  info: "info",
} as const;

const DemoControls = memo(
  ({
    testMessage,
    onTestMessageChange,
    onSendTestMessage,
    onSendRandomMessages,
    onSendEmoteMessages,
    feedback,
  }: DemoControlsProps) => (
    <>
      <form
        className="mb-5 flex flex-col gap-2.5 sm:flex-row"
        onSubmit={event => {
          event.preventDefault();
          onSendTestMessage();
        }}
      >
        <label htmlFor="billboard-test-message" className="sr-only">
          Тестовое сообщение
        </label>
        <Input
          id="billboard-test-message"
          size="large"
          value={testMessage}
          onChange={event => onTestMessageChange(event.target.value)}
          placeholder="Введите тестовое сообщение..."
          autoComplete="off"
        />
        <Button type="primary" size="large" htmlType="submit">
          Отправить
        </Button>
      </form>

      <div className="mb-5 flex flex-wrap gap-2.5">
        <Button size="large" onClick={onSendRandomMessages}>
          Отправить серию сообщений
        </Button>
        <Button size="large" onClick={onSendEmoteMessages}>
          Отправить сообщения с эмодзи
        </Button>
      </div>

      <div role="status" aria-live="polite" data-testid="billboard-feedback">
        {feedback && (
          <Alert
            type={feedbackType[feedback.kind]}
            message={feedback.message}
            showIcon
          />
        )}
      </div>
    </>
  )
);

DemoControls.displayName = "DemoControls";

export default DemoControls;
