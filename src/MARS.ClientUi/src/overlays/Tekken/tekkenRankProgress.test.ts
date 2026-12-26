import { describe, expect, it } from "vitest";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

import {
  CHARACTER_ICON_FILES,
  characterIconUrl,
  isPortraitCharacterIcon,
  rankIconUrl,
} from "./tekkenRankAssets";
import {
  buildTekkenRankProgress,
  formatRankPoints,
  resolveRankPoints,
  resolveTekkenRank,
} from "./tekkenRankProgress";
import { TEKKEN_RANKS } from "./tekkenRanks";

function dataWith(
  overrides: {
    rank?: number | null;
    rankName?: string | null;
    points?: number | null;
    targetRank?: number | null;
    targetRankName?: string | null;
    targetPoints?: number | null;
    charaId?: string | null;
    charaName?: string | null;
  } = {}
): TekkenOverlayDto {
  const rank = overrides.rank !== undefined ? overrides.rank : 34;
  const rankName =
    overrides.rankName !== undefined
      ? overrides.rankName
      : "God of Destruction V";
  const points = overrides.points !== undefined ? overrides.points : 356_305;
  const targetRank =
    overrides.targetRank !== undefined ? overrides.targetRank : rank;
  const targetRankName =
    overrides.targetRankName !== undefined
      ? overrides.targetRankName
      : rankName;
  const targetPoints =
    overrides.targetPoints !== undefined ? overrides.targetPoints : points;
  const charaId =
    overrides.charaId !== undefined ? overrides.charaId : "chr_0029";
  const charaName =
    overrides.charaName !== undefined ? overrides.charaName : "Leroy Smith";

  return {
    isTracking: true,
    target: {
      tekkenId: "3S0-0001",
      displayTekkenId: "3S0-0001",
      playerName: "Player",
      platform: 1,
      platformLabel: "Steam",
      avatarUrl: null,
      mainCharaId: charaId,
      mainCharaName: charaName,
      mainCharaRank: targetRank,
      mainCharaRankName: targetRankName,
      mainCharaRankPoint: targetPoints,
    },
    stats: {
      wins: 10,
      losses: 5,
      pointsGained: 100,
      pointsLost: 20,
      pointsBalance: 80,
      currentRank: rank,
      currentRankName: rankName,
      currentRankPoint: points,
    },
    errorMessage: null,
    lastSuccessAtUtc: "2026-01-01T12:34:56Z",
  };
}

describe("Tekken rank thresholds", () => {
  it("хранит цепочку Tekken God Supreme → God of Destruction ∞ по Season 3", () => {
    const chain = TEKKEN_RANKS.filter(rank => rank.id >= 28).map(rank => [
      rank.name,
      rank.minPoints,
      rank.maxPoints,
      rank.nextRankId,
    ]);

    expect(chain).toEqual([
      ["Tekken God Supreme", 237_000, 252_999, 29],
      ["God of Destruction", 253_000, 274_999, 30],
      ["God of Destruction I", 275_000, 294_999, 31],
      ["God of Destruction II", 295_000, 314_999, 32],
      ["God of Destruction III", 315_000, 334_999, 33],
      ["God of Destruction IV", 335_000, 354_999, 34],
      ["God of Destruction V", 355_000, 374_999, 35],
      ["God of Destruction VI", 375_000, 399_999, 36],
      ["God of Destruction VII", 400_000, 429_999, 37],
      ["God of Destruction ∞", 430_000, null, null],
    ]);
  });
});

describe("formatRankPoints", () => {
  it.each([
    [356_305, "356 305"],
    [252_999, "252 999"],
    [1_000, "1 000"],
    [0, "0"],
    [356_305.9, "356 305"],
  ])("форматирует %s как %s", (value, expected) => {
    expect(formatRankPoints(value)).toBe(expected);
  });

  it.each([null, Number.NaN, Number.POSITIVE_INFINITY, -1])(
    "показывает прочерк для некорректного значения %s",
    value => {
      expect(formatRankPoints(value as number | null)).toBe("—");
    }
  );
});

describe("resolveRankPoints", () => {
  it("берёт очки из stats с fallback на target", () => {
    expect(
      resolveRankPoints(dataWith({ points: 356_305, targetPoints: 1 }))
    ).toBe(356_305);
    expect(
      resolveRankPoints(dataWith({ points: null, targetPoints: 356_305 }))
    ).toBe(356_305);
    expect(
      resolveRankPoints(dataWith({ points: Number.NaN, targetPoints: 356_305 }))
    ).toBe(356_305);
  });

  it("возвращает null при отсутствующих или некорректных очках", () => {
    expect(
      resolveRankPoints(
        dataWith({
          points: Number.NaN,
          targetPoints: Number.POSITIVE_INFINITY,
        })
      )
    ).toBeNull();
    expect(
      resolveRankPoints(dataWith({ points: -5, targetPoints: null }))
    ).toBeNull();
  });
});

describe("resolveTekkenRank", () => {
  it("берёт ранг и имя из stats с fallback на target и каталог", () => {
    expect(
      resolveTekkenRank(
        dataWith({
          rank: null,
          rankName: null,
          targetRank: 34,
          targetRankName: null,
        })
      )
    ).toMatchObject({ id: 34, name: "God of Destruction V" });

    expect(
      resolveTekkenRank(
        dataWith({
          rank: null,
          rankName: "God of Destruction V",
          targetRank: null,
          targetRankName: null,
        })
      )
    ).toMatchObject({ id: 34, name: "God of Destruction V" });
  });
});

describe("buildTekkenRankProgress", () => {
  it("считает прогресс GoD V 356 305 и пороги входа текущего и следующего ранга", () => {
    const view = buildTekkenRankProgress(dataWith());

    expect(view).toMatchObject({
      mode: "progress",
      formattedPoints: "356 305",
      rankId: 34,
      rankName: "God of Destruction V",
      currentBoundLabel: "355 000",
      nextRankName: "God of Destruction VI",
      nextBoundLabel: "375 000",
      showBar: true,
      showMarker: true,
      isMax: false,
    });
    expect(view.progressPercent).toBeCloseTo((1305 / 19_999) * 100, 6);
  });

  it.each([
    [237_000, 0],
    [252_999, 100],
    [245_000, (8000 / 15_999) * 100],
  ])("считает прогресс TGS для %s очков", (points, expected) => {
    const view = buildTekkenRankProgress(
      dataWith({
        rank: 28,
        rankName: "Tekken God Supreme",
        points,
        targetRank: 28,
        targetRankName: "Tekken God Supreme",
        targetPoints: points,
      })
    );

    expect(view.currentBoundLabel).toBe("237 000");
    expect(view.nextRankName).toBe("God of Destruction");
    expect(view.nextBoundLabel).toBe("253 000");
    expect(view.progressPercent).toBeCloseTo(expected, 6);
  });

  it("показывает порог входа GoD ∞ под следующим рангом для GoD VII", () => {
    const view = buildTekkenRankProgress(
      dataWith({
        rank: 36,
        rankName: "God of Destruction VII",
        points: 415_000,
        targetRank: 36,
        targetRankName: "God of Destruction VII",
        targetPoints: 415_000,
      })
    );

    expect(view.currentBoundLabel).toBe("400 000");
    expect(view.nextRankName).toBe("God of Destruction ∞");
    expect(view.nextBoundLabel).toBe("430 000");
  });

  it("ограничивает прогресс диапазоном 0–100%", () => {
    const below = buildTekkenRankProgress(dataWith({ points: 300_000 }));
    const above = buildTekkenRankProgress(dataWith({ points: 500_000 }));

    expect(below.progressPercent).toBe(0);
    expect(above.progressPercent).toBe(100);
  });

  it("показывает максимальный ранг и полосу на 100% для GoD ∞", () => {
    const view = buildTekkenRankProgress(
      dataWith({
        rank: 37,
        rankName: "God of Destruction ∞",
        points: 430_000,
        targetRank: 37,
        targetRankName: "God of Destruction ∞",
        targetPoints: 430_000,
      })
    );

    expect(view).toMatchObject({
      mode: "max",
      rankName: "God of Destruction ∞",
      progressPercent: 100,
      showBar: true,
      showMarker: true,
      isMax: true,
      currentBoundLabel: null,
      nextRank: null,
      nextRankName: null,
      nextBoundLabel: null,
    });
  });

  it("для ранга ниже Tekken God Supreme не показывает прогресс, следующий ранг и пороги", () => {
    const view = buildTekkenRankProgress(
      dataWith({
        rank: 27,
        rankName: "Tekken God",
        points: 120_000,
        targetRank: 27,
        targetRankName: "Tekken God",
        targetPoints: 120_000,
      })
    );

    expect(view).toMatchObject({
      mode: "below-tgs",
      formattedPoints: "120 000",
      rankName: "Tekken God",
      currentBoundLabel: null,
      nextRank: null,
      nextRankName: null,
      nextBoundLabel: null,
      progressPercent: 0,
      showBar: false,
      showMarker: false,
      isMax: false,
    });
  });

  it("не ставит маркер при отсутствующих очках", () => {
    const view = buildTekkenRankProgress(
      dataWith({
        points: null,
        targetPoints: null,
      })
    );

    expect(view.formattedPoints).toBe("—");
    expect(view.points).toBeNull();
    expect(view.showBar).toBe(true);
    expect(view.showMarker).toBe(false);
    expect(view.progressPercent).toBe(0);
  });

  it("на GoD ∞ оставляет полосу на 100%, но скрывает маркер без очков", () => {
    const view = buildTekkenRankProgress(
      dataWith({
        rank: 37,
        rankName: "God of Destruction ∞",
        points: null,
        targetRank: 37,
        targetRankName: "God of Destruction ∞",
        targetPoints: null,
      })
    );

    expect(view.mode).toBe("max");
    expect(view.progressPercent).toBe(100);
    expect(view.showMarker).toBe(false);
  });
});

describe("rank and character assets", () => {
  it("подбирает локальную иконку для каждого ранга каталога", () => {
    for (const rank of TEKKEN_RANKS) {
      expect(rankIconUrl(rank.id)).not.toBe("");
      expect(rankIconUrl(rank.id)).toContain(rank.iconFile);
    }

    expect(rankIconUrl(999)).not.toBe(rankIconUrl(34));
    expect(rankIconUrl(999)).toContain("data:image/svg+xml");
  });

  it("подбирает локальную иконку для каждого известного персонажа каталога", () => {
    const generic = characterIconUrl(null);

    for (const charaId of Object.keys(CHARACTER_ICON_FILES)) {
      const url = characterIconUrl(charaId);
      expect(url).not.toBe("");
      expect(url).not.toBe(generic);
    }

    expect(characterIconUrl("chr_0029")).toContain("jly");
    expect(characterIconUrl("chr_0038")).toContain("dog");
    expect(characterIconUrl("chr_0039")).toContain("cbr");
    expect(characterIconUrl("chr_0041")).toContain("okm");
    expect(characterIconUrl("chr_0047")).toContain("usi");
    expect(characterIconUrl("chr_0048")).toContain("inu");
    expect(characterIconUrl("chr_9999")).toBe(generic);
  });

  it("помечает вертикальные портреты персонажей для отдельного масштаба", () => {
    expect(isPortraitCharacterIcon("chr_0038")).toBe(true);
    expect(isPortraitCharacterIcon("chr_0039")).toBe(true);
    expect(isPortraitCharacterIcon("chr_0047")).toBe(true);
    expect(isPortraitCharacterIcon("chr_0048")).toBe(true);
    expect(isPortraitCharacterIcon("chr_0029")).toBe(false);
    expect(isPortraitCharacterIcon("chr_0041")).toBe(false);
    expect(isPortraitCharacterIcon(null)).toBe(false);
  });
});
