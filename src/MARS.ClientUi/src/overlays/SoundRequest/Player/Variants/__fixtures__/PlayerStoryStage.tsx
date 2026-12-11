import type { ReactNode } from "react";

interface PlayerStoryStageProperties {
  children: ReactNode;
  width?: number;
  height?: number;
}

/**
 * Сцена истории: фиксированный кадр пульта.
 *
 * Скриншоты в PR снимаются с этой сцены. Без фиксированной ширины раскладка
 * подстраивается под окно Storybook, и сравнивать варианты между собой нельзя.
 */
export function PlayerStoryStage({
  children,
  width = 1600,
  height = 900,
}: PlayerStoryStageProperties) {
  return (
    <div
      style={{
        width,
        height,
        overflow: "hidden",
        background: "#06080b",
        display: "flex",
      }}
    >
      {children}
    </div>
  );
}

export const MOBILE_STORY_STAGE = { width: 420, height: 860 } as const;
