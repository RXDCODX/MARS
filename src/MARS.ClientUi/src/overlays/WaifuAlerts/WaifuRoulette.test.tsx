import "@testing-library/jest-dom/vitest";

import { act, render } from "@testing-library/react";
import type { ReactNode } from "react";
import { createElement } from "react";
import type { PrizeType as LibraryPrizeType } from "react-roulette-pro";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { PrizeType } from "@/shared/api";

import WaifuRoulette from "./WaifuRoulette";

interface RouletteProProperties {
  start: boolean;
  prizes: LibraryPrizeType[];
  prizeIndex: number;
  onPrizeDefined: () => void;
}

const roulettePro = vi.hoisted(() => ({
  current: undefined as RouletteProProperties | undefined,
}));

vi.mock("@/shared/utils/reactRoulettePro", () => ({
  RoulettePro: (properties: RouletteProProperties) => {
    roulettePro.current = properties;

    return createElement("div", { "data-testid": "roulette-pro" });
  },
}));

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: unknown }) =>
    createElement("div", {}, children as ReactNode),
}));

const PRIZES: PrizeType[] = [
  { id: "1", image: "/frog-1.jpg", text: "Frog 1" },
  { id: "2", image: "/frog-2.jpg", text: "Frog 2" },
  { id: "3", image: "/frog-3.jpg", text: "Frog 3" },
];

const TWITCH_USER = { displayName: "Viewer", chatColor: "#fff" } as never;

function renderRoulette(
  prizeIndex: number,
  callback: () => void = vi.fn(),
  prizes: PrizeType[] = PRIZES
) {
  return render(
    createElement(WaifuRoulette, {
      prizes,
      rouletteIndex: prizeIndex,
      callback,
      shuffle: vi.fn(),
      twitchUser: TWITCH_USER,
      size: "l",
    })
  );
}

describe("WaifuRoulette", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    roulettePro.current = undefined;
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("feeds the library a long strip that ends on the winning prize", () => {
    renderRoulette(1);

    const properties = roulettePro.current!;
    const winner = properties.prizes[properties.prizeIndex]!;

    // Три карточки каталога не дают прокрутки: библиотека не наполняет ленту.
    expect(properties.prizes.length).toBeGreaterThan(PRIZES.length);
    expect(String(winner.id).endsWith(":2")).toBe(true);
    expect(
      properties.prizes.length - 1 - properties.prizeIndex
    ).toBeGreaterThan(0);
  });

  it("keeps the start flag off until the entrance animation ends", () => {
    renderRoulette(0);

    expect(roulettePro.current?.start).toBe(false);

    act(() => {
      vi.advanceTimersByTime(2200);
    });

    expect(roulettePro.current?.start).toBe(true);
  });

  it("reports the result after the spin and the exit fade", () => {
    const callback = vi.fn();
    renderRoulette(2, callback);

    act(() => {
      vi.advanceTimersByTime(2200);
    });
    act(() => {
      roulettePro.current?.onPrizeDefined();
    });
    act(() => {
      vi.advanceTimersByTime(1500);
    });

    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("renders nothing for an empty catalog instead of throwing", () => {
    const { container } = renderRoulette(-1, vi.fn(), []);

    expect(container).toBeEmptyDOMElement();
  });
});
