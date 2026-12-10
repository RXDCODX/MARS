import { lazy, type ComponentType } from "react";

import { SoundRequestPlayerClassic } from "../Classic/SoundRequestPlayerClassic";

/**
 * Раскладки пульта SoundRequest.
 *
 * `classic` — рабочий десктопный пульт. Остальные раскладки живут в `Variants` и
 * грузятся отдельными чанками: в кадре OBS нужна одна, и тянуть в стартовый
 * бандл все шесть незачем.
 */
export type SoundRequestLayoutId =
  | "classic"
  | "rail"
  | "tabbed"
  | "deck"
  | "bento"
  | "fanzine"
  | "hud";

export interface SoundRequestLayoutDefinition {
  id: SoundRequestLayoutId;
  label: string;
  hint: string;
  /** Цвет метки раскладки в переключателе и на экране выбора. */
  accent: string;
  component: ComponentType;
}

export const DEFAULT_LAYOUT_ID: SoundRequestLayoutId = "classic";

const RailLayout = lazy(() =>
  import("../Variants/Rail").then(module => ({
    default: module.SoundRequestPlayerRail,
  }))
);

const TabbedLayout = lazy(() =>
  import("../Variants/Tabbed").then(module => ({
    default: module.SoundRequestPlayerTabbed,
  }))
);

const DeckLayout = lazy(() =>
  import("../Variants/Deck").then(module => ({
    default: module.SoundRequestPlayerDeck,
  }))
);

const BentoLayout = lazy(() =>
  import("../Variants/Bento").then(module => ({
    default: module.SoundRequestPlayerBento,
  }))
);

const FanzineLayout = lazy(() =>
  import("../Variants/Fanzine").then(module => ({
    default: module.SoundRequestPlayerFanzine,
  }))
);

const HudLayout = lazy(() =>
  import("../Variants/Hud").then(module => ({
    default: module.SoundRequestPlayerHud,
  }))
);

export const LAYOUT_REGISTRY: Record<
  SoundRequestLayoutId,
  SoundRequestLayoutDefinition
> = {
  classic: {
    id: "classic",
    label: "Классический",
    hint: "Текущий пульт: две колонки и тулбар с заливкой прогресса",
    accent: "#0d6efd",
    component: SoundRequestPlayerClassic,
  },
  rail: {
    id: "rail",
    label: "Rail",
    hint: "Рейл с разделами и крупная карточка трека",
    accent: "#22c55e",
    component: RailLayout,
  },
  tabbed: {
    id: "tabbed",
    label: "Tabbed Dashboard",
    hint: "Вкладки и постоянный нижний мини-плеер",
    accent: "#818cf8",
    component: TabbedLayout,
  },
  deck: {
    id: "deck",
    label: "DJ Console",
    hint: "Два дека, круговой прогресс и микшер",
    accent: "#f5a524",
    component: DeckLayout,
  },
  bento: {
    id: "bento",
    label: "Bento Grid",
    hint: "Шесть плиток на экране без прокрутки страницы",
    accent: "#38bdf8",
    component: BentoLayout,
  },
  fanzine: {
    id: "fanzine",
    label: "Brutalist Fanzine",
    hint: "Светлый номер самиздата: рамки, штамп, крупный заголовок",
    accent: "#ff2d55",
    component: FanzineLayout,
  },
  hud: {
    id: "hud",
    label: "Cyberpunk HUD",
    hint: "Терминал: скан-линии, неон, поток запросов",
    accent: "#00e5ff",
    component: HudLayout,
  },
};

/** Порядок раскладок в переключателе и на экране выбора. */
export const LAYOUT_ORDER: SoundRequestLayoutId[] = [
  "classic",
  "rail",
  "tabbed",
  "deck",
  "bento",
  "fanzine",
  "hud",
];

export const isSoundRequestLayoutId = (
  value: unknown
): value is SoundRequestLayoutId =>
  typeof value === "string" &&
  Object.hasOwn(LAYOUT_REGISTRY, value as SoundRequestLayoutId);
