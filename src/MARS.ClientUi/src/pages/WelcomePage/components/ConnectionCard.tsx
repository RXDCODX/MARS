import { Card, Switch } from "antd";
import { memo } from "react";

export interface ConnectionCardProperties {
  title: string;
  connected: boolean;
  icon: string;
  dataTestId: string;
  onToggle?: () => void;
  connectedText?: string;
  disconnectedText?: string;
}

/** Состояние подключения сервиса; цвет и текст дублируют друг друга. */
const ConnectionCard = memo(
  ({
    title,
    connected,
    icon,
    dataTestId,
    onToggle,
    connectedText = "Подключено",
    disconnectedText = "Отключено",
  }: ConnectionCardProperties) => {
    const stateText = connected ? connectedText : disconnectedText;

    return (
      <Card
        className={`min-w-[180px] flex-1 basis-[180px] ${
          connected
            ? "border-[var(--ant-color-success-border)] bg-[var(--ant-color-success)]"
            : "border-[var(--ant-color-error-border)] bg-[var(--ant-color-error)]"
        }`}
        data-testid={dataTestId}
        aria-label={`${title}: ${stateText}`}
      >
        <div className="mb-2 flex items-center gap-2">
          <span aria-hidden="true" className="text-lg text-white">
            {icon}
          </span>
          <h3 className="m-0 text-xs font-medium tracking-[0.08em] text-white uppercase">
            {title}
          </h3>
        </div>
        <div className="flex items-center justify-between gap-2">
          <strong className="text-white">{stateText}</strong>
          {onToggle && (
            <Switch
              checked={connected}
              onChange={onToggle}
              size="small"
              aria-label={`Переключить ${title}`}
              data-testid={`switch-${dataTestId}`}
            />
          )}
        </div>
      </Card>
    );
  }
);
ConnectionCard.displayName = "ConnectionCard";

export default ConnectionCard;
