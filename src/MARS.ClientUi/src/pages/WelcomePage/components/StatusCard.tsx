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
  ({
    title,
    state,
    icon,
    tone,
    description,
    dataTestId,
  }: StatusCardProperties) => {
    const { token } = theme.useToken();

    const background =
      tone === "ok"
        ? token.colorSuccess
        : tone === "warning"
          ? token.colorWarning
          : tone === "error"
            ? token.colorError
            : token.colorFillQuaternary;

    const border =
      tone === "ok"
        ? token.colorSuccessBorder
        : tone === "warning"
          ? token.colorWarningBorder
          : tone === "error"
            ? token.colorErrorBorder
            : token.colorBorder;

    const foreground = tone === "neutral" ? token.colorText : "#fff";

    return (
      <Card
        className="min-w-[180px] flex-1 basis-[180px]"
        style={{ backgroundColor: background, borderColor: border }}
        data-testid={dataTestId}
        aria-label={`${title}: ${state}${description ? `. ${description}` : ""}`}
        title={
          <span
            className="flex items-center gap-2 text-xs font-medium tracking-[0.08em] uppercase"
            style={{ color: foreground }}
          >
            <span aria-hidden="true" className="text-base">
              {icon}
            </span>
            {title}
          </span>
        }
      >
        <strong style={{ color: foreground }}>{state}</strong>
        {description && (
          <p
            className="m-0 mt-1 text-xs"
            style={{ color: foreground, opacity: 0.85 }}
          >
            {description}
          </p>
        )}
      </Card>
    );
  }
);
StatusCard.displayName = "StatusCard";

export default StatusCard;
