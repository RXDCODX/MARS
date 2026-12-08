import type { PrizeType } from "react-roulette-pro";
import { describe, expect, it } from "vitest";

import {
  buildRouletteSpinList,
  ROULETTE_MIN_TRAVEL_ITEMS,
  ROULETTE_TAIL_ITEMS,
} from "./rouletteSpinList";

function prize(id: string): PrizeType {
  return { id, image: `img/${id}.png`, text: id };
}

function catalog(size: number): PrizeType[] {
  return Array.from({ length: size }, (_, index) => prize(`p${index}`));
}

/** Повторённая карточка получает id вида `copy:base`. */
function baseId(value: string | number): string {
  const raw = String(value);
  return raw.includes(":") ? raw.slice(raw.lastIndexOf(":") + 1) : raw;
}

function expectWinnerCentered(
  prizes: PrizeType[],
  prizeIndex: number,
  winnerId: string
) {
  expect(prizeIndex).toBeGreaterThanOrEqual(0);
  expect(prizeIndex).toBeLessThan(prizes.length);
  expect(baseId(prizes[prizeIndex].id)).toBe(winnerId);
  expect(prizeIndex).toBeGreaterThanOrEqual(ROULETTE_MIN_TRAVEL_ITEMS / 2);
  expect(prizes.length - 1 - prizeIndex).toBeGreaterThanOrEqual(
    ROULETTE_TAIL_ITEMS
  );
  expect(new Set(prizes.map(item => String(item.id))).size).toBe(prizes.length);
}

describe("buildRouletteSpinList", () => {
  it("returns an empty list for an empty catalog", () => {
    expect(buildRouletteSpinList([], 0)).toEqual({
      prizes: [],
      prizeIndex: -1,
    });
  });

  it("fills a short catalog so the strip is long enough to spin", () => {
    const prizes = catalog(3);

    const spin = buildRouletteSpinList(prizes, 0);

    expect(spin.prizes.length).toBeGreaterThanOrEqual(
      ROULETTE_MIN_TRAVEL_ITEMS + ROULETTE_TAIL_ITEMS + 1
    );
    expect(spin.prizes.length).toBeGreaterThan(prizes.length);
    expect(spin.prizeIndex).toBeGreaterThan(ROULETTE_MIN_TRAVEL_ITEMS / 2);
    expectWinnerCentered(spin.prizes, spin.prizeIndex, "p0");
  });

  it("keeps the winner for every index of a short catalog", () => {
    const prizes = catalog(3);

    for (let index = 0; index < prizes.length; index += 1) {
      const spin = buildRouletteSpinList(prizes, index);

      expectWinnerCentered(spin.prizes, spin.prizeIndex, `p${index}`);
    }
  });

  it("rotates a long catalog instead of duplicating it", () => {
    const prizes = catalog(40);

    const spin = buildRouletteSpinList(prizes, 7);

    expect(spin.prizes).toHaveLength(prizes.length);
    expect(new Set(spin.prizes.map(item => item.id))).toEqual(
      new Set(prizes.map(item => item.id))
    );
    expectWinnerCentered(spin.prizes, spin.prizeIndex, "p7");
  });

  it("guarantees travel for a winner at the very start of a long catalog", () => {
    const prizes = catalog(40);

    const spin = buildRouletteSpinList(prizes, 0);

    expect(spin.prizeIndex).toBeGreaterThanOrEqual(ROULETTE_MIN_TRAVEL_ITEMS);
    expectWinnerCentered(spin.prizes, spin.prizeIndex, "p0");
  });

  it("handles a single-prize catalog", () => {
    const spin = buildRouletteSpinList([prize("only")], 0);

    expect(spin.prizes.length).toBeGreaterThanOrEqual(
      ROULETTE_MIN_TRAVEL_ITEMS + ROULETTE_TAIL_ITEMS + 1
    );
    expectWinnerCentered(spin.prizes, spin.prizeIndex, "only");
  });

  it("wraps an out-of-range index onto the catalog", () => {
    const prizes = catalog(3);

    expect(buildRouletteSpinList(prizes, 4).prizeIndex).toBe(
      buildRouletteSpinList(prizes, 1).prizeIndex
    );
    expect(buildRouletteSpinList(prizes, -1).prizeIndex).toBe(
      buildRouletteSpinList(prizes, 2).prizeIndex
    );
  });

  it("keeps unique ids in the repeated strip", () => {
    const spin = buildRouletteSpinList(catalog(2), 1);
    const ids = spin.prizes.map(item => String(item.id));

    expect(new Set(ids).size).toBe(ids.length);
  });
});
