import { Button, Input } from "antd";
import { memo } from "react";

import styles from "../WTelegramPage.module.scss";

interface VerificationCodeCardProps {
  code: string;
  submitting: boolean;
  onCodeChange: (value: string) => void;
  onSubmit: () => void;
}

const VerificationCodeCard = memo(
  ({ code, submitting, onCodeChange, onSubmit }: VerificationCodeCardProps) => (
    <section className={styles.section} data-testid="wtelegram-code-card">
      <h2 className={styles.sectionTitle}>Код верификации</h2>
      <form
        className={styles.codeForm}
        onSubmit={event => {
          event.preventDefault();
          onSubmit();
        }}
      >
        <div className={styles.codeField}>
          <label htmlFor="wtelegram-verification-code">Код из Telegram</label>
          <Input
            id="wtelegram-verification-code"
            placeholder="Введите код из Telegram"
            value={code}
            onChange={event => onCodeChange(event.target.value)}
            disabled={submitting}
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
    </section>
  )
);

VerificationCodeCard.displayName = "VerificationCodeCard";

export default VerificationCodeCard;
