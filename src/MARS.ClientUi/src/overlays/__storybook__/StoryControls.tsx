import type { ReactNode } from "react";

/**
 * Панель управления стори оверлея.
 *
 * Оверлеи занимают весь экран, поэтому панель висит поверх сцены в правом
 * верхнем углу: до кнопки можно добраться, не сворачивая оверлей.
 */
export function StoryControls({
  label,
  onActivate,
  onNext,
  onClear,
  activateLabel = "Активировать",
}: {
  label?: string;
  onActivate: () => void;
  onNext?: () => void;
  onClear?: () => void;
  activateLabel?: string;
}): ReactNode {
  return (
    <div
      data-testid="story-controls"
      style={{
        position: "fixed",
        top: 12,
        right: 12,
        zIndex: 2_147_483_647,
        display: "flex",
        flexDirection: "column",
        alignItems: "stretch",
        gap: 6,
        padding: 10,
        borderRadius: 8,
        background: "rgba(15, 15, 20, 0.88)",
        border: "1px solid rgba(255, 255, 255, 0.25)",
        color: "#fff",
        fontFamily: "system-ui, sans-serif",
        fontSize: 13,
        minWidth: 150,
      }}
    >
      {label !== undefined && (
        <span style={{ opacity: 0.75, paddingBottom: 2 }}>{label}</span>
      )}
      <button
        type="button"
        data-testid="story-activate"
        onClick={onActivate}
        style={buttonStyle("#2f9e44")}
      >
        {activateLabel}
      </button>
      {onNext !== undefined && (
        <button
          type="button"
          data-testid="story-next"
          onClick={onNext}
          style={buttonStyle("#1971c2")}
        >
          Следующий вариант
        </button>
      )}
      {onClear !== undefined && (
        <button
          type="button"
          data-testid="story-clear"
          onClick={onClear}
          style={buttonStyle("#495057")}
        >
          Очистить
        </button>
      )}
    </div>
  );
}

function buttonStyle(background: string): React.CSSProperties {
  return {
    padding: "6px 10px",
    borderRadius: 6,
    border: "none",
    background,
    color: "#fff",
    cursor: "pointer",
    fontSize: 13,
    fontWeight: 600,
  };
}
