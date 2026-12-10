import { Card, theme } from "antd";
import { memo } from "react";

export type StatusTone = "ok" | "warning" | "error" | "neutral";

export interface StatusCardProperties {
  title: string;
  state: string;
  icon: string;
  tone: StatusTone;
  description?: string;
  dataTestId: string;
}

/**
 * Плитка состояния: цвет и текст дублируют друг друга. «Нейтральный» тон —
 * штатное выключенное состояние бизнес-логики, а не ошибка.
 */
const StatusCard = memo(
  ({ title, state, tone, description, dataTestId }: StatusCardProperties) => {
    const { token } = theme.useToken();

    // Статус кодируется маленькой цветной точкой и текстом; заливка карточки
    // остаётся нейтральной, поэтому семантика не превращает экран в светофор.
    const toneColor =
      tone === "ok"
        ? token.colorSuccess
        : tone === "warning"
          ? token.colorWarning
          : tone === "error"
            ? token.colorError
            : token.colorTextTertiary;

    return (
      <Card
        className="min-w-[180px] flex-1 basis-[180px]"
        data-testid={dataTestId}
        aria-label={`${title}: ${state}${description ? `. ${description}` : ""}`}
      >
        <div className="flex items-center justify-between gap-2">
          <span className="text-[12px] font-medium text-[var(--site-text-secondary)]">
            {title}
          </span>
          <span
            aria-hidden="true"
            className="h-2 w-2 shrink-0 rounded-full"
            style={{ backgroundColor: toneColor }}
          />
        </div>
        <strong className="mt-2 block text-[16px] font-semibold text-[var(--site-text-primary)]">
          {state}
        </strong>
        {description && (
          <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
            {description}
          </p>
        )}
      </Card>
    );
  }
);
StatusCard.displayName = "StatusCard";

export default StatusCard;
