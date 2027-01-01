import { lazy, type ComponentType } from "react";

import { ClassicOverlay } from "./Classic/ClassicOverlay";
import {
  DEFAULT_OVERLAY_VARIANT_ID,
  type StreamOverlayVariantDefinition,
  type StreamOverlayVariantId,
} from "./types";

const VinylOverlay = lazy(() =>
  import("./Vinyl/VinylOverlay").then(module => ({
    default: module.VinylOverlay,
  }))
);

const CassetteOverlay = lazy(() =>
  import("./Cassette/CassetteOverlay").then(module => ({
    default: module.CassetteOverlay,
  }))
);

const PolaroidOverlay = lazy(() =>
  import("./Polaroid/PolaroidOverlay").then(module => ({
    default: module.PolaroidOverlay,
  }))
);

const NeonOverlay = lazy(() =>
  import("./Neon/NeonOverlay").then(module => ({
    default: module.NeonOverlay,
  }))
);

const PixelOverlay = lazy(() =>
  import("./Pixel/PixelOverlay").then(module => ({
    default: module.PixelOverlay,
  }))
);

const TerminalOverlay = lazy(() =>
  import("./Terminal/TerminalOverlay").then(module => ({
    default: module.TerminalOverlay,
  }))
);

const PosterOverlay = lazy(() =>
  import("./Poster/PosterOverlay").then(module => ({
    default: module.PosterOverlay,
  }))
);

export const OVERLAY_REGISTRY: Record<
  StreamOverlayVariantId,
  StreamOverlayVariantDefinition
> = {
  classic: {
    id: "classic",
    label: "Classic",
    hint: "Как сейчас: видео и плашка InfoBar снизу",
    accent: "#0d6efd",
    media: "video",
    component: ClassicOverlay,
  },
  vinyl: {
    id: "vinyl",
    label: "Vinyl",
    hint: "Вращающаяся пластинка с обложкой-лейблом и тонармом",
    accent: "#e11d48",
    media: "artwork",
    component: VinylOverlay,
  },
  cassette: {
    id: "cassette",
    label: "Cassette",
    hint: "Ретро-кассета с крутящимися катушками и бумажной этикеткой",
    accent: "#fb923c",
    media: "artwork",
    component: CassetteOverlay,
  },
  polaroid: {
    id: "polaroid",
    label: "Polaroid",
    hint: "Фото в белой рамке с рукописной подписью",
    accent: "#f472b6",
    media: "artwork",
    component: PolaroidOverlay,
  },
  neon: {
    id: "neon",
    label: "Neon",
    hint: "Неоновая рамка и светящаяся вывеска поверх видео",
    accent: "#22d3ee",
    media: "video",
    component: NeonOverlay,
  },
  pixel: {
    id: "pixel",
    label: "Pixel",
    hint: "8-бит экран: сканлайны, пиксельный шрифт и сегментный прогресс",
    accent: "#4ade80",
    media: "video",
    component: PixelOverlay,
  },
  terminal: {
    id: "terminal",
    label: "Terminal",
    hint: "Консоль с моноширинным текстом и ASCII-прогрессом",
    accent: "#facc15",
    media: "video",
    component: TerminalOverlay,
  },
  poster: {
    id: "poster",
    label: "Poster",
    hint: "Крупная типографика на цветных блоках поверх видео",
    accent: "#a78bfa",
    media: "video",
    component: PosterOverlay,
  },
};

export const OVERLAY_ORDER: StreamOverlayVariantId[] = [
  "classic",
  "vinyl",
  "cassette",
  "polaroid",
  "neon",
  "pixel",
  "terminal",
  "poster",
];

export const isStreamOverlayVariantId = (
  value: unknown
): value is StreamOverlayVariantId =>
  typeof value === "string" &&
  Object.hasOwn(OVERLAY_REGISTRY, value as StreamOverlayVariantId);

export { DEFAULT_OVERLAY_VARIANT_ID };
export type { StreamOverlayVariantDefinition, StreamOverlayVariantId };
export type OverlayComponent = ComponentType;
