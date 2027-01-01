import type { ComponentType } from "react";

/** Варианты оформления оверлея для OBS. */
export type StreamOverlayVariantId =
  | "classic"
  | "vinyl"
  | "cassette"
  | "polaroid"
  | "neon"
  | "pixel"
  | "terminal"
  | "poster";

/** Что показывает вариант в режиме видео: живой кадр или обложку вместо него. */
export type StreamOverlayMedia = "video" | "artwork";

export interface StreamOverlayVariantDefinition {
  id: StreamOverlayVariantId;
  label: string;
  hint: string;
  /** Цвет метки в переключателе. */
  accent: string;
  media: StreamOverlayMedia;
  component: ComponentType;
}

export const DEFAULT_OVERLAY_VARIANT_ID: StreamOverlayVariantId = "classic";
