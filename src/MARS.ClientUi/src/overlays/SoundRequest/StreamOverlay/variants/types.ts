import type { ComponentType } from "react";

/** Варианты оформления оверлея для OBS. */
export type StreamOverlayVariantId =
  | "classic"
  | "lower-third"
  | "corner-card"
  | "ticker"
  | "header-bar"
  | "split-panel"
  | "blur-stage"
  | "minimal-chip";

export interface StreamOverlayVariantDefinition {
  id: StreamOverlayVariantId;
  label: string;
  hint: string;
  /** Цвет метки в переключателе. */
  accent: string;
  component: ComponentType;
}

export const DEFAULT_OVERLAY_VARIANT_ID: StreamOverlayVariantId = "classic";
