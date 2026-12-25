import { act, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

const mocks = vi.hoisted(() => ({
  getOverlay: vi.fn(),
}));

vi.mock("@/shared/api/tekken", () => ({
  tekkenApi: {
    getOverlay: mocks.getOverlay,
  },
}));

import TekkenRankOverlay, { TekkenRankOverlayCard } from "./TekkenRankOverlay";

function rankData(
  overrides: Partial<{
    rank: number | null;
    rankName: string | null;
    points: number | null;
    targetRank: number | null;
    targetRankName: string | null;
    targetPoints: number | null;
    charaId: string | null;
    charaName: string | null;
    errorMessage: string | null;
  }> = {}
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

  return {
    isTracking: true,
    target: {
      tekkenId: "3S0-0001",
      displayTekkenId: "3S0-0001",
      playerName: "KazuyaMain",
      platform: 1,
      platformLabel: "Steam",
      avatarUrl: "https://example.test/avatar.png",
      mainCharaId:
        overrides.charaId !== undefined ? overrides.charaId : "chr_0029",
      mainCharaName:
        overrides.charaName !== undefined ? overrides.charaName : "Leroy Smith",
      mainCharaRank: targetRank,
      mainCharaRankName: targetRankName,
      mainCharaRankPoint: targetPoints,
    },
    stats: {
      wins: 12,
      losses: 4,
      pointsGained: 150,
      pointsLost: 40,
      pointsBalance: 110,
      currentRank: rank,
      currentRankName: rankName,
      currentRankPoint: points,
    },
    errorMessage: overrides.errorMessage ?? null,
    lastSuccessAtUtc: "2026-01-01T12:34:56Z",
  };
}

const idleData: TekkenOverlayDto = {
  isTracking: false,
  target: null,
  stats: null,
  errorMessage: null,
  lastSuccessAtUtc: null,
};

function percentStyle(element: HTMLElement, property: "left" | "width") {
  return Number.parseFloat(element.style[property]);
}

describe("TekkenRankOverlay", () => {
  beforeEach(() => {
    mocks.getOverlay.mockReset();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("рисует GoD V 356 305: очки, полосу, маркер, Leroy Smith и соседние ранги", () => {
    render(<TekkenRankOverlayCard data={rankData()} />);

    const root = screen.getByTestId("tekken-rank-overlay");
    expect(root).toHaveAttribute("data-state", "rank");
    expect(root).toHaveAttribute("data-rank-mode", "progress");
    expect(root).toHaveAttribute("aria-label", "Прогресс ранга Tekken 8");

    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent(
      "356 305"
    );
    expect(screen.getByTestId("tekken-rank-current-name")).toHaveTextContent(
      "God of Destruction V"
    );
    expect(screen.getByTestId("tekken-rank-current-bound")).toHaveTextContent(
      "374 999"
    );
    expect(screen.getByTestId("tekken-rank-next-name")).toHaveTextContent(
      "God of Destruction VI"
    );
    expect(screen.getByTestId("tekken-rank-next-bound")).toHaveTextContent(
      "399 999"
    );
    expect(
      screen.getByTestId("tekken-rank-current-icon").getAttribute("src")
    ).toContain("T_UI_CMN_RNK_L_hakaishin05.png");
    expect(
      screen.getByTestId("tekken-rank-next-icon").getAttribute("src")
    ).toContain("T_UI_CMN_RNK_L_hakaishin06.png");
    expect(
      screen.getByTestId("tekken-rank-character-icon").getAttribute("src")
    ).toContain("T_UI_HUD_Character_Icon_L_jly.png");

    const bar = screen.getByTestId("tekken-rank-bar");
    expect(bar).toHaveAttribute("role", "img");
    expect(bar).toHaveAttribute("aria-label", "Прогресс ранга 7%");

    const expectedPercent = (1305 / 19_999) * 100;
    expect(
      percentStyle(screen.getByTestId("tekken-rank-progress"), "width")
    ).toBeCloseTo(expectedPercent, 6);
    expect(
      percentStyle(screen.getByTestId("tekken-rank-marker"), "left")
    ).toBeCloseTo(expectedPercent, 6);
  });

  it("показывает Tekken God Supreme с верхними границами TGS и God of Destruction", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          rank: 28,
          rankName: "Tekken God Supreme",
          points: 245_000,
          targetRank: 28,
          targetRankName: "Tekken God Supreme",
          targetPoints: 245_000,
        })}
      />
    );

    expect(screen.getByTestId("tekken-rank-current-name")).toHaveTextContent(
      "Tekken God Supreme"
    );
    expect(screen.getByTestId("tekken-rank-current-bound")).toHaveTextContent(
      "252 999"
    );
    expect(screen.getByTestId("tekken-rank-next-name")).toHaveTextContent(
      "God of Destruction"
    );
    expect(screen.getByTestId("tekken-rank-next-bound")).toHaveTextContent(
      "274 999"
    );
    expect(screen.getByTestId("tekken-rank-bar")).toBeInTheDocument();
  });

  it("на GoD ∞ заполняет полосу на 100% и показывает слот максимального ранга", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          rank: 37,
          rankName: "God of Destruction ∞",
          points: 430_000,
          targetRank: 37,
          targetRankName: "God of Destruction ∞",
          targetPoints: 430_000,
        })}
      />
    );

    const root = screen.getByTestId("tekken-rank-overlay");
    expect(root).toHaveAttribute("data-rank-mode", "max");
    expect(screen.getByTestId("tekken-rank-current-name")).toHaveTextContent(
      "God of Destruction ∞"
    );
    expect(screen.getByTestId("tekken-rank-max")).toHaveTextContent(
      "Максимальный ранг"
    );
    expect(screen.queryByTestId("tekken-rank-next")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-current-bound")).toBeNull();
    expect(
      percentStyle(screen.getByTestId("tekken-rank-progress"), "width")
    ).toBe(100);
    expect(percentStyle(screen.getByTestId("tekken-rank-marker"), "left")).toBe(
      100
    );
  });

  it("для ранга ниже TGS показывает только ранг, очки и персонажа", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          rank: 27,
          rankName: "Tekken God",
          points: 1_200,
          targetRank: 27,
          targetRankName: "Tekken God",
          targetPoints: 1_200,
          charaId: "chr_0008",
          charaName: "Kazuya Mishima",
        })}
      />
    );

    const root = screen.getByTestId("tekken-rank-overlay");
    expect(root).toHaveAttribute("data-rank-mode", "below-tgs");
    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent("1 200");
    expect(screen.getByTestId("tekken-rank-current-name")).toHaveTextContent(
      "Tekken God"
    );
    expect(
      screen.getByTestId("tekken-rank-character-icon").getAttribute("src")
    ).toContain("T_UI_HUD_Character_Icon_L_grl.png");

    expect(screen.queryByTestId("tekken-rank-bar")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-marker")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-next")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-current-bound")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-max")).toBeNull();
  });

  it("использует fallback очков и имени ранга из target и запасную иконку персонажа", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          rank: 34,
          rankName: null,
          points: null,
          targetRank: 34,
          targetRankName: "God of Destruction V",
          targetPoints: 356_305,
          charaId: "chr_9999",
          charaName: null,
        })}
      />
    );

    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent(
      "356 305"
    );
    expect(screen.getByTestId("tekken-rank-current-name")).toHaveTextContent(
      "God of Destruction V"
    );
    expect(
      screen.getByTestId("tekken-rank-character-icon").getAttribute("src")
    ).toContain("data:image/svg+xml");
    expect(
      screen.getByTestId("tekken-rank-character-icon").getAttribute("alt")
    ).toBe("Персонаж");
  });

  it("показывает официальный портрет для персонажа без HUD-иконки", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          charaId: "chr_0038",
          charaName: "Eddy Gordo",
        })}
      />
    );

    const icon = screen.getByTestId("tekken-rank-character-icon");
    expect(icon.getAttribute("src")).toContain("dog");
    expect(icon).toHaveAttribute("alt", "Eddy Gordo");
    expect(icon.getAttribute("class") ?? "").toMatch(/characterIconPortrait/);
  });

  it("показывает прочерк и не рисует маркер при некорректных очках", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({
          points: Number.NaN,
          targetPoints: Number.NaN,
        })}
      />
    );

    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent("—");
    expect(screen.getByTestId("tekken-rank-bar")).toBeInTheDocument();
    expect(screen.queryByTestId("tekken-rank-marker")).toBeNull();
    expect(
      percentStyle(screen.getByTestId("tekken-rank-progress"), "width")
    ).toBe(0);
  });

  it("при ошибке с последними данными сохраняет данные и показывает мелкую ошибку", () => {
    render(
      <TekkenRankOverlayCard
        data={rankData({ errorMessage: "MARS.Steam не подключён" })}
      />
    );

    expect(screen.getByTestId("tekken-rank-overlay")).toHaveAttribute(
      "data-state",
      "rank-error"
    );
    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent(
      "356 305"
    );
    expect(screen.getByTestId("tekken-rank-bar")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent(
      "MARS.Steam не подключён"
    );
  });

  it("показывает только компактную ошибку, если данных ещё нет", () => {
    render(
      <TekkenRankOverlayCard
        data={{ ...idleData, errorMessage: "Нет доступа к Tekken 8" }}
      />
    );

    const root = screen.getByTestId("tekken-rank-overlay");
    expect(root).toHaveAttribute("data-state", "error-only");
    expect(root).not.toHaveAttribute("data-rank-mode");
    expect(screen.getByRole("alert")).toHaveTextContent(
      "Нет доступа к Tekken 8"
    );
    expect(screen.queryByTestId("tekken-rank-points")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-bar")).toBeNull();
    expect(screen.queryByTestId("tekken-rank-character")).toBeNull();
  });

  it("ничего не рендерит без данных, слежения и ошибки", () => {
    const { container } = render(
      <TekkenRankOverlayCard
        data={{ ...rankData(), isTracking: false, stats: null, target: null }}
      />
    );

    expect(container.firstChild).toBeNull();
    expect(screen.queryByTestId("tekken-rank-overlay")).toBeNull();
  });

  it("опрашивает API каждые 10 секунд и сохраняет данные при ошибке запроса", async () => {
    mocks.getOverlay
      .mockResolvedValueOnce(rankData())
      .mockRejectedValueOnce(new Error("сервер недоступен"));
    const setIntervalSpy = vi.spyOn(window, "setInterval");

    render(<TekkenRankOverlay />);
    await screen.findByTestId("tekken-rank-overlay");

    const pollCall = setIntervalSpy.mock.calls.find(call => call[1] === 10_000);
    expect(pollCall).toBeTruthy();

    await act(async () => {
      (pollCall?.[0] as () => void)();
    });

    await waitFor(() => {
      expect(mocks.getOverlay).toHaveBeenCalledTimes(2);
    });
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "сервер недоступен"
    );
    expect(screen.getByTestId("tekken-rank-points")).toHaveTextContent(
      "356 305"
    );
    expect(screen.getByTestId("tekken-rank-bar")).toBeInTheDocument();
  });

  it("ничего не рендерит в приложении, когда слежение не ведётся", async () => {
    mocks.getOverlay.mockResolvedValue(idleData);

    const { container } = render(<TekkenRankOverlay />);

    await waitFor(() => {
      expect(mocks.getOverlay).toHaveBeenCalledTimes(1);
    });
    expect(container.firstChild).toBeNull();
    expect(screen.queryByTestId("tekken-rank-overlay")).toBeNull();
  });
});
