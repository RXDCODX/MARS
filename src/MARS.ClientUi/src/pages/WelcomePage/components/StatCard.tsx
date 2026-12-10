import { Card, Progress } from "antd";
import { memo } from "react";

import { progressStrokeColor } from "../welcomeFormatters";

export interface StatCardProperties {
  title: string;
  value: string;
  subtitle: string;
  icon: string;
  progress?: number;
  dataTestId: string;
  onClick?: () => void;
  actionHint?: string;
}

/** Показатель сервера: значение, подпись, опциональная шкала и переход к деталям. */
const StatCard = memo(
  ({
    title,
    value,
    subtitle,
    progress,
    dataTestId,
    onClick,
    actionHint = "Показать по сервисам",
  }: StatCardProperties) => {
    const interactive = Boolean(onClick);

    return (
      <Card
        className="min-w-[190px] flex-1 basis-[190px] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
        data-testid={dataTestId}
        hoverable={interactive}
        onClick={onClick}
        role={interactive ? "button" : undefined}
        tabIndex={interactive ? 0 : undefined}
        aria-label={
          interactive ? `${title}: ${value}. ${actionHint}` : `${title}: ${value}`
        }
        onKeyDown={
          interactive
            ? event => {
                if (event.key === "Enter" || event.key === " ") {
                  event.preventDefault();
                  onClick?.();
                }
              }
            : undefined
        }
      >
        <h3 className="m-0 text-[12px] font-medium text-[var(--site-text-secondary)]">
          {title}
        </h3>
        <p className="m-0 mt-2 text-[28px] leading-none font-semibold tracking-tight text-[var(--site-text-primary)]">
          {value}
        </p>
        <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
          {subtitle}
        </p>
        {progress !== undefined && (
          <Progress
            className="mt-3"
            percent={Math.min(progress, 100)}
            showInfo={false}
            strokeColor={progressStrokeColor(progress)}
            size="small"
            aria-label={`${title}: ${Math.round(progress)}%`}
          />
        )}
      </Card>
    );
  }
);
StatCard.displayName = "StatCard";

export default StatCard;
