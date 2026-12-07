import { Card, Switch, theme } from "antd";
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

    // Цвет состояния берётся из токенов темы и ставится inline. Раньше здесь
    // были Tailwind-классы вида `bg-[var(--ant-color-error)]`, и они не
    // работали: antd v6 не включает cssVar по умолчанию, переменных
    // `--ant-color-*` в документе нет. Даже если их включить, css-in-js Card
    // вставляет свой фон позже Tailwind при той же специфичности и перекрывает
    // класс. Inline-стиль выигрывает у обоих и следует за активной темой
    // (illustration/nord/…), а не за фиксированным цветом.
    const { token } = theme.useToken();
    const statusBackground = connected ? token.colorSuccess : token.colorError;
    const statusBorder = connected
      ? token.colorSuccessBorder
      : token.colorErrorBorder;

    return (
      <Card
        className="min-w-[180px] flex-1 basis-[180px]"
        style={{
          backgroundColor: statusBackground,
          borderColor: statusBorder,
        }}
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
