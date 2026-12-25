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

import TekkenOverlay, {
  DEFAULT_TEKKEN_OVERLAY_VARIANT,
  parseTekkenOverlayVariant,
  TEKKEN_OVERLAY_VARIANTS,
  TekkenOverlayCard,
} from "./TekkenOverlay";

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

describe("TekkenOverlay", () => {
  beforeEach(() => {
    mocks.getOverlay.mockReset();
    window.history.replaceState({}, "", "/");
  });

  afterEach(() => {
    vi.restoreAllMocks();
    window.history.replaceState({}, "", "/");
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

  it("показывает победы, поражения и баланс без удалённых данных", () => {
    render(<TekkenOverlayCard data={trackingData} />);

    const root = screen.getByTestId("tekken-overlay");
    expect(root).toHaveAttribute("data-variant", "arena");
    expect(root).toHaveAttribute("data-state", "stats");
    expect(root).toHaveAttribute("data-balance", "positive");
    expect(root).toHaveAttribute("aria-label", "Статистика Tekken 8");

    expect(screen.getByText("Победы")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-wins")).toHaveTextContent("12");
    expect(screen.getByText("Поражения")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-losses")).toHaveTextContent("4");
    expect(screen.getByText("Баланс")).toBeInTheDocument();
    expect(screen.getByTestId("tekken-balance")).toHaveTextContent("+110");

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
    expect(screen.queryByTestId("tekken-losses")).toBeNull();
    expect(screen.queryByTestId("tekken-balance")).toBeNull();
    expect(screen.queryByTestId("tekken-balance-bar")).toBeNull();
  });

  it("разбирает варианты и откатывается на arena", () => {
    expect(TEKKEN_OVERLAY_VARIANTS).toEqual([
      "arena",
      "duel",
      "bulletin",
      "rails",
      "neon",
    ]);
    expect(DEFAULT_TEKKEN_OVERLAY_VARIANT).toBe("arena");

    for (const variant of TEKKEN_OVERLAY_VARIANTS) {
      expect(parseTekkenOverlayVariant(variant)).toBe(variant);
    }

    expect(parseTekkenOverlayVariant(null)).toBe("arena");
    expect(parseTekkenOverlayVariant(undefined)).toBe("arena");
    expect(parseTekkenOverlayVariant("")).toBe("arena");
    expect(parseTekkenOverlayVariant("unknown")).toBe("arena");
    expect(parseTekkenOverlayVariant("DUEL")).toBe("duel");
  });

  it("берёт вариант из ?variant= и поддерживает variant напрямую", async () => {
    mocks.getOverlay.mockResolvedValue(trackingData);
    window.history.replaceState({}, "", "/tekken-overlay?variant=duel");

    const { unmount } = render(<TekkenOverlay />);

    expect(await screen.findByTestId("tekken-overlay")).toHaveAttribute(
      "data-variant",
      "duel"
    );
    unmount();

    window.history.replaceState({}, "", "/tekken-overlay?variant=unknown");
    const { unmount: unmountUnknown } = render(<TekkenOverlay />);

    expect(await screen.findByTestId("tekken-overlay")).toHaveAttribute(
      "data-variant",
      "arena"
    );
    unmountUnknown();

    render(<TekkenOverlayCard data={trackingData} variant="neon" />);
    expect(screen.getByTestId("tekken-overlay")).toHaveAttribute(
      "data-variant",
      "neon"
    );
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
    expect(screen.getByTestId("tekken-balance")).toHaveTextContent("+110");
  });
});
