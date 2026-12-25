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

import TekkenOverlay, { TekkenOverlayCard } from "./TekkenOverlay";

const trackingData: TekkenOverlayDto = {
  isTracking: true,
  target: {
    tekkenId: "3S0-0001",
    displayTekkenId: "3S0-0001",
    playerName: "KazuyaMain",
    platform: 1,
    platformLabel: "Steam",
    avatarUrl: "https://example.test/kazuya.png",
    mainCharaId: "1",
    mainCharaName: "Kazuya Mishima",
    mainCharaRank: 25,
    mainCharaRankName: "Tekken God",
    mainCharaRankPoint: 1200,
  },
  stats: {
    wins: 12,
    losses: 4,
    pointsGained: 150,
    pointsLost: 40,
    pointsBalance: 110,
    currentRank: 25,
    currentRankName: "Tekken God",
    currentRankPoint: 1200,
  },
  errorMessage: null,
  lastSuccessAtUtc: "2026-01-01T12:34:56Z",
};

const idleData: TekkenOverlayDto = {
  isTracking: false,
  target: null,
  stats: null,
  errorMessage: null,
  lastSuccessAtUtc: null,
};

function withBalance(pointsBalance: number): TekkenOverlayDto {
  return {
    ...trackingData,
    stats: {
      ...trackingData.stats!,
      pointsBalance,
    },
  };
}

function withRecord(wins: number, losses: number): TekkenOverlayDto {
  return {
    ...trackingData,
    stats: {
      ...trackingData.stats!,
      wins,
      losses,
    },
  };
}

describe("TekkenOverlay", () => {
  beforeEach(() => {
    mocks.getOverlay.mockReset();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("ничего не рендерит, когда слежение не ведётся", async () => {
    mocks.getOverlay.mockResolvedValue(idleData);

    const { container } = render(<TekkenOverlay />);

    await waitFor(() => {
      expect(mocks.getOverlay).toHaveBeenCalledTimes(1);
    });
    expect(container.firstChild).toBeNull();
    expect(screen.queryByTestId("tekken-overlay")).toBeNull();
  });

  it("ничего не рендерит без статистики и ошибки", () => {
    const { container } = render(
      <TekkenOverlayCard
        data={{
          ...trackingData,
          stats: null,
          errorMessage: null,
        }}
      />
    );

    expect(container.firstChild).toBeNull();
    expect(screen.queryByTestId("tekken-overlay")).toBeNull();
  });

  it("показывает победы, винрейт, поражения и баланс без удалённых данных", () => {
    render(<TekkenOverlayCard data={trackingData} />);

    const root = screen.getByTestId("tekken-overlay");
    expect(root).toHaveAttribute("data-state", "stats");
    expect(root).toHaveAttribute("data-balance", "positive");
    expect(root).toHaveAttribute("aria-label", "Статистика Tekken 8");
    expect(root).not.toHaveAttribute("data-variant");

    expect(screen.getByText("Победы")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-wins")).toHaveTextContent("12");
    expect(screen.getByText("Винрейт")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-winrate")).toHaveTextContent("75%");
    expect(screen.getByText("Поражения")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-losses")).toHaveTextContent("4");
    expect(screen.getByText("Баланс")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-balance")).toHaveTextContent("+110");

    const stage = screen.getByTestId("tekken-wins").closest("dl");
    expect(
      Array.from(stage?.querySelectorAll("dd") ?? []).map(
        cell => cell.dataset.testid
      )
    ).toEqual([
      "tekken-wins",
      "tekken-winrate",
      "tekken-losses",
      "tekken-balance",
    ]);

    expect(screen.queryByText("KazuyaMain")).toBeNull();
    expect(screen.queryByText("Steam")).toBeNull();
    expect(screen.queryByText(/Получено/)).toBeNull();
    expect(screen.queryByText(/Потеряно/)).toBeNull();
    expect(screen.queryByText(/Обновлено/)).toBeNull();
    expect(document.querySelector("img")).toBeNull();
  });

  it.each([
    ["positive", 110, "+110", "Положительный баланс"],
    ["negative", -120, "-120", "Отрицательный баланс"],
    ["neutral", 0, "0", "Нулевой баланс"],
  ] as const)(
    "передаёт состояние баланса %s в атрибуты и полосу",
    (sign, pointsBalance, formatted, barLabel) => {
      render(<TekkenOverlayCard data={withBalance(pointsBalance)} />);

      const root = screen.getByTestId("tekken-overlay");
      expect(root).toHaveAttribute("data-balance", sign);
      expect(screen.getByTestId("tekken-balance")).toHaveTextContent(formatted);

      const bar = screen.getByTestId("tekken-balance-bar");
      expect(bar).toHaveAttribute("data-balance", sign);
      expect(bar).toHaveAttribute("role", "img");
      expect(bar).toHaveAttribute("aria-label", barLabel);
    }
  );

  it.each([
    [12, 4, "75%"],
    [5, 9, "36%"],
    [6, 6, "50%"],
    [0, 0, "—"],
  ] as const)(
    "считает винрейт для %i побед и %i поражений",
    (wins, losses, expected) => {
      render(<TekkenOverlayCard data={withRecord(wins, losses)} />);

      expect(screen.getByTestId("tekken-wins")).toHaveTextContent(String(wins));
      expect(screen.getByTestId("tekken-losses")).toHaveTextContent(
        String(losses)
      );
      expect(screen.getByTestId("tekken-winrate")).toHaveTextContent(expected);
    }
  );

  it("при ошибке с последними данными сохраняет числа и полосу", () => {
    render(
      <TekkenOverlayCard
        data={{
          ...trackingData,
          errorMessage: "MARS.Steam не подключён",
        }}
      />
    );

    const root = screen.getByTestId("tekken-overlay");
    expect(root).toHaveAttribute("data-state", "stats-error");
    expect(screen.getByTestId("tekken-wins")).toHaveTextContent("12");
    expect(screen.getByTestId("tekken-winrate")).toHaveTextContent("75%");
    expect(screen.getByTestId("tekken-losses")).toHaveTextContent("4");
    expect(screen.getByTestId("tekken-balance")).toHaveTextContent("+110");
    expect(screen.getByTestId("tekken-balance-bar")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent(
      "MARS.Steam не подключён"
    );
  });

  it("показывает только компактную ошибку, если статистики ещё нет", () => {
    render(
      <TekkenOverlayCard
        data={{ ...idleData, errorMessage: "Нет доступа к Tekken 8" }}
      />
    );

    const root = screen.getByTestId("tekken-overlay");
    expect(root).toHaveAttribute("data-state", "error-only");
    expect(root).not.toHaveAttribute("data-balance");
    expect(screen.getByRole("alert")).toHaveTextContent(
      "Нет доступа к Tekken 8"
    );
    expect(screen.queryByTestId("tekken-wins")).toBeNull();
    expect(screen.queryByTestId("tekken-winrate")).toBeNull();
    expect(screen.queryByTestId("tekken-losses")).toBeNull();
    expect(screen.queryByTestId("tekken-balance")).toBeNull();
    expect(screen.queryByTestId("tekken-balance-bar")).toBeNull();
  });

  it("опрашивает API каждые 10 секунд и сохраняет данные при ошибке запроса", async () => {
    mocks.getOverlay
      .mockResolvedValueOnce(trackingData)
      .mockRejectedValueOnce(new Error("сервер недоступен"));
    const setIntervalSpy = vi.spyOn(window, "setInterval");

    render(<TekkenOverlay />);
    await screen.findByTestId("tekken-overlay");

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
    expect(screen.getByTestId("tekken-wins")).toHaveTextContent("12");
    expect(screen.getByTestId("tekken-winrate")).toHaveTextContent("75%");
    expect(screen.getByTestId("tekken-balance")).toHaveTextContent("+110");
  });
});
