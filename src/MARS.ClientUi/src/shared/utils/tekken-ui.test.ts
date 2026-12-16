import { describe, expect, it } from "vitest";

import {
  formatDateTime,
  formatLostPoints,
  formatRank,
  formatSignedPoints,
  formatUpdatedTime,
  parsePollInterval,
} from "./tekken-ui";

describe("tekkenUi", () => {
  it("валидирует интервал опроса 15–600 секунд", () => {
    expect(parsePollInterval("45")).toBe(45);
    expect(parsePollInterval(" 15 ")).toBe(15);
    expect(parsePollInterval("600")).toBe(600);
    expect(parsePollInterval("14")).toBeNull();
    expect(parsePollInterval("601")).toBeNull();
    expect(parsePollInterval("4.5")).toBeNull();
    expect(parsePollInterval("abc")).toBeNull();
    expect(parsePollInterval("")).toBeNull();
  });

  it("форматирует очки со знаком", () => {
    expect(formatSignedPoints(120)).toBe("+120");
    expect(formatSignedPoints(-45)).toBe("-45");
    expect(formatSignedPoints(0)).toBe("0");
    expect(formatLostPoints(30)).toBe("-30");
    expect(formatLostPoints(0)).toBe("0");
  });

  it("собирает подпись ранга из цели или статистики", () => {
    expect(
      formatRank(
        {
          mainCharaRankName: "Tekken God",
          mainCharaRankPoint: 1200,
        } as never,
        null
      )
    ).toBe("Tekken God · 1200 очков");
    expect(
      formatRank(null, {
        currentRankName: "Mighty Ruler",
        currentRankPoint: 500,
      } as never)
    ).toBe("Mighty Ruler · 500 очков");
    expect(formatRank(null, null)).toBe("—");
  });

  it("форматирует время и переживает пустые/битые даты", () => {
    expect(formatUpdatedTime(null)).toBeNull();
    expect(formatUpdatedTime("не-дата")).toBeNull();
    expect(formatUpdatedTime("2026-01-01T12:34:56Z")).toMatch(
      /\d{2}:\d{2}:\d{2}/
    );
    expect(formatDateTime(null)).toBe("—");
    expect(formatDateTime("не-дата")).toBe("—");
    expect(formatDateTime("2026-01-01T12:34:56Z")).not.toBe("—");
  });
});
