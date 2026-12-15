import "@testing-library/jest-dom/vitest";

import { act, fireEvent, render } from "@testing-library/react";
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
  designPlugin?: () => {
    topChildren: null;
    bottomChildren: null;
    prizeItemWidth: number;
    prizeItemHeight: number;
    classes: Record<string, never>;
  };
  prizeItemRenderFunction?: (prize: LibraryPrizeType) => ReactNode;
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

describe("WaifuRoulette direct branches", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    roulettePro.current = undefined;
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const renderWith = (
    options: {
      prizes?: PrizeType[];
      index?: number;
      size?: string;
      callback?: () => void;
      shuffle?: () => void;
      user?: unknown;
      color?: string;
    } = {}
  ) =>
    render(
      createElement(WaifuRoulette, {
        prizes: options.prizes ?? PRIZES,
        rouletteIndex: options.index ?? 0,
        callback: options.callback ?? vi.fn(),
        shuffle: options.shuffle ?? vi.fn(),
        twitchUser: (options.user ?? TWITCH_USER) as never,
        size: (options.size ?? "l") as never,
        color: options.color,
      })
    );

  const makePrizes = (count: number): PrizeType[] =>
    Array.from({ length: count }, (_, index) => ({
      id: String(index + 1),
      image: `/prize-${index}.jpg`,
      text: `Prize ${index + 1}`,
    }));

  it.each([1, 5, 20, 25])(
    "prize count %i still yields a long strip ending on the winner",
    count => {
      const index = count === 1 ? 0 : 2;
      renderWith({ prizes: makePrizes(count), index });

      const properties = roulettePro.current!;
      expect(properties.prizes.length).toBeGreaterThanOrEqual(33);
      const winner = properties.prizes[properties.prizeIndex]!;
      expect(String(winner.id).endsWith(`:${String(index + 1)}`)).toBe(true);
    }
  );

  it("size=fill derives the preset from the viewport height", () => {
    const original = window.innerHeight;
    Object.defineProperty(window, "innerHeight", {
      value: 1000,
      configurable: true,
    });
    try {
      renderWith({ size: "fill" });
      const plugin = roulettePro.current!.designPlugin!();
      // (1000-200)*0.85=680 height, xxxxl ratio 380/440 -> width 587.
      expect(plugin.prizeItemHeight).toBe(680);
      expect(plugin.prizeItemWidth).toBe(587);
      expect(plugin.topChildren).toBeNull();
      expect(plugin.bottomChildren).toBeNull();
    } finally {
      Object.defineProperty(window, "innerHeight", {
        value: original,
        configurable: true,
      });
    }
  });

  it("size=fill never goes below the xxxxl preset on a short viewport", () => {
    const original = window.innerHeight;
    Object.defineProperty(window, "innerHeight", {
      value: 300,
      configurable: true,
    });
    try {
      renderWith({ size: "fill" });
      const plugin = roulettePro.current!.designPlugin!();
      expect(plugin.prizeItemHeight).toBe(440);
      expect(plugin.prizeItemWidth).toBe(380);
    } finally {
      Object.defineProperty(window, "innerHeight", {
        value: original,
        configurable: true,
      });
    }
  });

  it("designPlugin and prizeItemRenderFunction use the size=l preset", () => {
    renderWith({ size: "l" });
    const properties = roulettePro.current!;
    expect(properties.designPlugin!().prizeItemWidth).toBe(205);
    expect(properties.designPlugin!().prizeItemHeight).toBe(234);

    const item = properties.prizeItemRenderFunction!({
      id: "x",
      image: "/x.jpg",
      text: "  X prize  ",
    });
    const { getByTestId, getByAltText } = render(item as never);
    expect(getByTestId("waifu-prize-item")).toBeTruthy();
    expect(getByAltText("X prize")).toBeTruthy();
  });

  it("entrance animationEnd starts the spin and clears the start timer", () => {
    const callback = vi.fn();
    const { getByTestId } = renderWith({ callback });
    expect(roulettePro.current?.start).toBe(false);

    fireEvent.animationEnd(getByTestId("waifu-roulette"));

    expect(roulettePro.current?.start).toBe(true);
    act(() => {
      vi.advanceTimersByTime(2200);
    });
    expect(callback).not.toHaveBeenCalled();
  });

  it("animationEnd from a child is ignored", () => {
    const { getByTestId } = renderWith({});
    const root = getByTestId("waifu-roulette");
    const child = root.firstElementChild!;
    fireEvent.animationEnd(child);

    expect(roulettePro.current?.start).toBe(false);
    act(() => {
      vi.advanceTimersByTime(2200);
    });
    expect(roulettePro.current?.start).toBe(true);
  });

  it("animationEnd while spinning (not exiting) does not finish", () => {
    const callback = vi.fn();
    const { getByTestId } = renderWith({ callback });
    act(() => {
      vi.advanceTimersByTime(2200);
    });

    fireEvent.animationEnd(getByTestId("waifu-roulette"));

    expect(callback).not.toHaveBeenCalled();
  });

  it("exit animationEnd finishes once and clears the exit timer", () => {
    const callback = vi.fn();
    const { getByTestId } = renderWith({ callback });
    act(() => {
      vi.advanceTimersByTime(2200);
    });
    act(() => {
      roulettePro.current?.onPrizeDefined();
    });

    fireEvent.animationEnd(getByTestId("waifu-roulette"));

    expect(callback).toHaveBeenCalledTimes(1);
    act(() => {
      vi.advanceTimersByTime(1500);
    });
    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("shows the profile image and colours the name from the color prop", () => {
    const shuffle = vi.fn();
    const { getByAltText, getByText } = renderWith({
      shuffle,
      color: "#ff00aa",
      user: {
        displayName: "Mira",
        chatColor: "#00ffaa",
        profileImageUrl: "/mira.png",
      },
    });

    expect(shuffle).toHaveBeenCalled();
    const image = getByAltText("Mira") as HTMLImageElement;
    expect(image.src).toContain("/mira.png");
    expect(image.style.border).toContain("255, 0, 170");
    expect(getByText("Mira")).toBeTruthy();
    expect(getByText("рулетка для")).toBeTruthy();
  });

  it("falls back to white when neither color nor chatColor is set", () => {
    const { getByText } = renderWith({
      user: { displayName: "NoColor", chatColor: "" },
    });
    expect(getByText("NoColor").getAttribute("style") ?? "").toContain("white");
  });
});
