import type { ReactNode } from "react";

import { getPeelBackMaskStyle, type PeelBackMask } from "./peelBackMask";
import peelStyles from "./StickerPeel.module.scss";

interface Properties {
  backMask?: PeelBackMask;
  children: ReactNode;
  frontClassName?: string;
  isExiting: boolean;
}

export function StickerPeelSurface({
  backMask,
  children,
  frontClassName,
  isExiting,
}: Properties) {
  return (
    <div
      className={`${peelStyles.root}${isExiting ? ` ${peelStyles.exiting}` : ""}`}
      data-exiting={isExiting ? "true" : undefined}
      data-peel-root
    >
      <div
        className={`${peelStyles.front}${frontClassName ? ` ${frontClassName}` : ""}`}
      >
        {children}
      </div>
      <div
        className={peelStyles.back}
        style={getPeelBackMaskStyle(backMask)}
        data-peel-back
        aria-hidden="true"
      />
    </div>
  );
}
