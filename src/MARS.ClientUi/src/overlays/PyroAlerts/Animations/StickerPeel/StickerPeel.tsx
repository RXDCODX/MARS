import type { ReactNode } from "react";

import peelStyles from "./StickerPeel.module.scss";

interface Properties {
  children: ReactNode;
  frontClassName?: string;
  isExiting: boolean;
}

export function StickerPeelSurface({
  children,
  frontClassName,
  isExiting,
}: Properties) {
  return (
    <div
      className={`${peelStyles.root}${isExiting ? ` ${peelStyles.exiting}` : ""}`}
      data-exiting={isExiting ? "true" : undefined}
    >
      <div
        className={`${peelStyles.front}${frontClassName ? ` ${frontClassName}` : ""}`}
      >
        {children}
      </div>
      <div className={peelStyles.back} aria-hidden="true" />
    </div>
  );
}
