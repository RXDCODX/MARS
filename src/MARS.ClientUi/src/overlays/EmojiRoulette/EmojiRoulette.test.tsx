import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { TwitchUser } from "@/shared/api";

import EmojiRoulette, {
  type EmojiRouletteResult,
  type EmojiRouletteSlot,
} from "./EmojiRoulette";

const user = {
  twitchId: "1001",
  userLogin: "viewer",
  displayName: "Pyro",
  profileImageUrl: "https://example.test/pyro.png",
  chatColor: "#ff7f50",
} as unknown as TwitchUser;

const kappa: EmojiRouletteSlot = {
  provider: "twitch",
  scope: "global",
  emoteId: "25",
  name: "Kappa",
};
const okayeg: EmojiRouletteSlot = {
  provider: "7tv",
  scope: "channel",
  emoteId: "01EZPFKAH8000FNWX000ADZW5H",
  name: "Okayeg",
};
const lul: EmojiRouletteSlot = {
  provider: "bttv",
  scope: "global",
  emoteId: "567b00c61ddbe1786688a633",
  name: "LuL",
};

function result(
  overrides: Partial<EmojiRouletteResult> = {}
): EmojiRouletteResult {
  return {
    user,
    slots: [okayeg, lul, kappa],
    outcome: "Miss",
    refundedPoints: 0,
    refundedRedemptions: 0,
    ...overrides,
  };
}

describe("EmojiRoulette", () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it("показывает зрителя и три барабана до результата", () => {
    render(<EmojiRoulette result={result()} onComplete={vi.fn()} />);

    expect(screen.getByTestId("emoji-roulette-content")).toBeTruthy();
    expect(screen.getByTestId("text-user-name")).toHaveTextContent("Pyro");
    expect(screen.getByTestId("reel-0")).toBeTruthy();
    expect(screen.getByTestId("reel-1")).toBeTruthy();
    expect(screen.getByTestId("reel-2")).toBeTruthy();
    expect(screen.queryByTestId("text-result")).toBeNull();
  });

  it("Miss: нейтральный текст после остановки барабанов", () => {
    render(<EmojiRoulette result={result()} onComplete={vi.fn()} />);

    act(() => {
      vi.advanceTimersByTime(7500);
    });

    expect(screen.getByTestId("text-result")).toHaveTextContent(
      "Не повезло..."
    );
  });

  it("SameEmoji: возврат стоимости активации", () => {
    render(
      <EmojiRoulette
        result={result({
          slots: [lul, lul, lul],
          outcome: "SameEmoji",
          refundedPoints: 8,
          refundedRedemptions: 1,
        })}
        onComplete={vi.fn()}
      />
    );

    act(() => {
      vi.advanceTimersByTime(7500);
    });

    expect(screen.getByTestId("text-result")).toHaveTextContent(
      "+8 баллов возвращено"
    );
  });

  it("SameEmoji без возврата: нейтральный текст неудачи вместо +0", () => {
    render(
      <EmojiRoulette
        result={result({
          slots: [lul, lul, lul],
          outcome: "SameEmoji",
          refundedPoints: 0,
          refundedRedemptions: 0,
        })}
        onComplete={vi.fn()}
      />
    );

    act(() => {
      vi.advanceTimersByTime(7500);
    });

    expect(screen.getByTestId("text-result")).toHaveTextContent(
      "возврат баллов не удался"
    );
    expect(screen.getByTestId("text-result")).not.toHaveTextContent(
      "+0 баллов возвращено"
    );
  });

  it("Jackpot: джекпот и все возвраты", () => {
    render(
      <EmojiRoulette
        result={result({
          slots: [kappa, kappa, kappa],
          outcome: "Jackpot",
          refundedPoints: 320,
          refundedRedemptions: 3,
        })}
        onComplete={vi.fn()}
      />
    );

    act(() => {
      vi.advanceTimersByTime(7500);
    });

    expect(screen.getByTestId("text-result")).toHaveTextContent(
      "ДЖЕКПОТ! Возвращено 320 баллов (3 погашения)"
    );
  });

  it.each([
    [1, 1, "ДЖЕКПОТ! Возвращено 1 балл (1 погашение)"],
    [3, 3, "ДЖЕКПОТ! Возвращено 3 балла (3 погашения)"],
    [5, 5, "ДЖЕКПОТ! Возвращено 5 баллов (5 погашений)"],
    [21, 21, "ДЖЕКПОТ! Возвращено 21 балл (21 погашение)"],
  ])(
    "Jackpot согласует числительные: %i баллов, %i погашений",
    (refundedPoints, refundedRedemptions, expected) => {
      render(
        <EmojiRoulette
          result={result({
            slots: [kappa, kappa, kappa],
            outcome: "Jackpot",
            refundedPoints,
            refundedRedemptions,
          })}
          onComplete={vi.fn()}
        />
      );

      act(() => {
        vi.advanceTimersByTime(7500);
      });

      expect(screen.getByTestId("text-result")).toHaveTextContent(expected);
    }
  );

  it("барабаны крутятся и останавливаются на выпавших эмодзи", () => {
    render(<EmojiRoulette result={result()} onComplete={vi.fn()} />);

    const initialSource = screen
      .getByTestId("reel-0")
      .querySelector("img")
      ?.getAttribute("src");

    act(() => {
      vi.advanceTimersByTime(100);
    });

    const spunSource = screen
      .getByTestId("reel-0")
      .querySelector("img")
      ?.getAttribute("src");
    expect(spunSource).not.toBe(initialSource);

    act(() => {
      vi.advanceTimersByTime(7400);
    });

    expect(
      screen.getByTestId("reel-0").querySelector("img")?.getAttribute("src")
    ).toContain(okayeg.emoteId);
    expect(
      screen.getByTestId("reel-1").querySelector("img")?.getAttribute("src")
    ).toContain(lul.emoteId);
    expect(
      screen.getByTestId("reel-2").querySelector("img")?.getAttribute("src")
    ).toContain(kappa.emoteId);
  });

  it("prefers-reduced-motion: не прокручивает барабаны", () => {
    vi.stubGlobal("matchMedia", () => ({ matches: true }));

    render(<EmojiRoulette result={result()} onComplete={vi.fn()} />);

    const initialSource = screen
      .getByTestId("reel-0")
      .querySelector("img")
      ?.getAttribute("src");

    act(() => {
      vi.advanceTimersByTime(100);
    });

    expect(
      screen.getByTestId("reel-0").querySelector("img")?.getAttribute("src")
    ).toBe(initialSource);
  });

  it("завершается через 8 секунд ровно один раз", () => {
    const onComplete = vi.fn();
    render(<EmojiRoulette result={result()} onComplete={onComplete} />);

    act(() => {
      vi.advanceTimersByTime(7999);
    });
    expect(onComplete).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);

    act(() => {
      vi.advanceTimersByTime(5000);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });
});
