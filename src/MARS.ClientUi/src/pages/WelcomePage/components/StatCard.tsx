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
    icon,
    progress,
    dataTestId,
    onClick,
    actionHint = "Показать по сервисам",
  }: StatCardProperties) => {
    const interactive = Boolean(onClick);

    return (
      <Card
        className="min-w-[200px] flex-1 basis-[200px]"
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
        <div className="mb-2 flex items-center gap-2">
          <span aria-hidden="true" className="text-lg">
            {icon}
          </span>
          <h3 className="m-0 text-xs font-medium tracking-[0.08em] text-[var(--site-text-secondary)] uppercase">
            {title}
          </h3>
        </div>
        <p className="m-0 text-2xl leading-tight font-semibold text-[var(--site-text-primary)]">
          {value}
        </p>
        <p className="m-0 mt-1 text-xs text-[var(--site-text-secondary)]">
          {subtitle}
        </p>
        {progress !== undefined && (
          <Progress
            className="mt-2"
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
