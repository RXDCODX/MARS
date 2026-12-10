import { lazy, type ComponentType } from "react";

import { ClassicOverlay } from "./Classic/ClassicOverlay";
import {
  DEFAULT_OVERLAY_VARIANT_ID,
  type StreamOverlayVariantDefinition,
  type StreamOverlayVariantId,
} from "./types";

const LowerThirdOverlay = lazy(() =>
  import("./LowerThird/LowerThirdOverlay").then(module => ({
    default: module.LowerThirdOverlay,
  }))
);

const CornerCardOverlay = lazy(() =>
  import("./CornerCard/CornerCardOverlay").then(module => ({
    default: module.CornerCardOverlay,
  }))
);

const TickerOverlay = lazy(() =>
  import("./Ticker/TickerOverlay").then(module => ({
    default: module.TickerOverlay,
  }))
);

const HeaderBarOverlay = lazy(() =>
  import("./HeaderBar/HeaderBarOverlay").then(module => ({
    default: module.HeaderBarOverlay,
  }))
);

const SplitPanelOverlay = lazy(() =>
  import("./SplitPanel/SplitPanelOverlay").then(module => ({
    default: module.SplitPanelOverlay,
  }))
);

const BlurStageOverlay = lazy(() =>
  import("./BlurStage/BlurStageOverlay").then(module => ({
    default: module.BlurStageOverlay,
  }))
);

const MinimalChipOverlay = lazy(() =>
  import("./MinimalChip/MinimalChipOverlay").then(module => ({
    default: module.MinimalChipOverlay,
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
    component: ClassicOverlay,
  },
  "lower-third": {
    id: "lower-third",
    label: "Lower Third",
    hint: "Титр во всю ширину снизу, видео на весь кадр",
    accent: "#22c55e",
    component: LowerThirdOverlay,
  },
  "corner-card": {
    id: "corner-card",
    label: "Corner Card",
    hint: "Крупная обложка с кольцом прогресса в правом нижнем углу",
    accent: "#38bdf8",
    component: CornerCardOverlay,
  },
  ticker: {
    id: "ticker",
    label: "Ticker",
    hint: "Бегущая строка сверху и толстая линия прогресса снизу",
    accent: "#ff2d95",
    component: TickerOverlay,
  },
  "header-bar": {
    id: "header-bar",
    label: "Header Bar",
    hint: "Крупная полоса с треком сверху, видео под ней",
    accent: "#f59e0b",
    component: HeaderBarOverlay,
  },
  "split-panel": {
    id: "split-panel",
    label: "Split Panel",
    hint: "Видео сверху, панель с треком и обложкой снизу",
    accent: "#a78bfa",
    component: SplitPanelOverlay,
  },
  "blur-stage": {
    id: "blur-stage",
    label: "Blur Stage",
    hint: "Видео на весь кадр, подпись на размытой обложке снизу",
    accent: "#818cf8",
    component: BlurStageOverlay,
  },
  "minimal-chip": {
    id: "minimal-chip",
    label: "Minimal Chip",
    hint: "Чип с треком в углу и толстая линия прогресса",
    accent: "#4ade80",
    component: MinimalChipOverlay,
  },
};

export const OVERLAY_ORDER: StreamOverlayVariantId[] = [
  "classic",
  "lower-third",
  "corner-card",
  "ticker",
  "header-bar",
  "split-panel",
  "blur-stage",
  "minimal-chip",
];

export const isStreamOverlayVariantId = (
  value: unknown
): value is StreamOverlayVariantId =>
  typeof value === "string" &&
  Object.hasOwn(OVERLAY_REGISTRY, value as StreamOverlayVariantId);

export { DEFAULT_OVERLAY_VARIANT_ID };
export type { StreamOverlayVariantDefinition, StreamOverlayVariantId };
export type OverlayComponent = ComponentType;
