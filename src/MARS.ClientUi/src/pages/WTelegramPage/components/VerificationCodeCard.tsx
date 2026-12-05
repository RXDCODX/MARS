import { Button, Card, Input } from "antd";
import { memo } from "react";

interface VerificationCodeCardProps {
  code: string;
  submitting: boolean;
  onCodeChange: (value: string) => void;
  onSubmit: () => void;
}

const VerificationCodeCard = memo(
  ({ code, submitting, onCodeChange, onSubmit }: VerificationCodeCardProps) => (
    <Card
      title="Код верификации"
      className="mb-6"
      data-testid="wtelegram-code-card"
    >
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={event => {
          event.preventDefault();
          onSubmit();
        }}
      >
        <div>
          <label
            htmlFor="wtelegram-verification-code"
            className="mb-1 block text-sm font-medium"
          >
            Код из Telegram
          </label>
          <Input
            id="wtelegram-verification-code"
            placeholder="Введите код из Telegram"
            value={code}
            onChange={event => onCodeChange(event.target.value)}
            disabled={submitting}
            className="max-w-[300px]"
            autoComplete="one-time-code"
            data-testid="input-verification-code"
          />
        </div>
        <Button
          type="primary"
          htmlType="submit"
          loading={submitting}
          disabled={!code.trim()}
          data-testid="button-submit-code"
        >
          Отправить
        </Button>
      </form>
    </Card>
  )
);

VerificationCodeCard.displayName = "VerificationCodeCard";

export default VerificationCodeCard;
