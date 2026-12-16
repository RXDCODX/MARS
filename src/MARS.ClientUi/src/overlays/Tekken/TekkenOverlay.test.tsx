import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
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

  it("показывает статистику, ранг и время обновления", async () => {
    mocks.getOverlay.mockResolvedValue(trackingData);

    render(<TekkenOverlay />);

    expect(await screen.findByTestId("tekken-overlay")).toBeInTheDocument();
    expect(screen.getByText("KazuyaMain")).toBeInTheDocument();
    expect(screen.getByText("Победы")).toBeInTheDocument();
    expect(screen.getByText("12")).toBeInTheDocument();
    expect(screen.getByText("Поражения")).toBeInTheDocument();
    expect(screen.getByText("4")).toBeInTheDocument();
    expect(screen.getByText("Получено")).toBeInTheDocument();
    expect(screen.getByText("+150")).toBeInTheDocument();
    expect(screen.getByText("Потеряно")).toBeInTheDocument();
    expect(screen.getByText("-40")).toBeInTheDocument();
    expect(screen.getByText("Баланс")).toBeInTheDocument();
    expect(screen.getByText("+110")).toBeInTheDocument();
    expect(
      screen.getByText(/Kazuya Mishima · Tekken God · 1200 очк\./)
    ).toBeInTheDocument();
    expect(screen.getByText(/Обновлено:/)).toBeInTheDocument();
    expect(
      screen.getByRole("img", { name: "Аватар KazuyaMain" })
    ).toHaveAttribute("src", "https://example.test/kazuya.png");
  });

  it("остаётся видимой при ошибке и показывает последние данные и текст ошибки", () => {
    render(
      <TekkenOverlayCard
        data={{
          ...trackingData,
          errorMessage: "MARS.Steam не подключён",
        }}
      />
    );

    expect(screen.getByText("KazuyaMain")).toBeInTheDocument();
    expect(screen.getByText("12")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent(
      "MARS.Steam не подключён"
    );
  });

  it("показывает карточку ошибки, даже если цели и статистики ещё нет", () => {
    render(
      <TekkenOverlayCard
        data={{ ...idleData, errorMessage: "Нет доступа к Tekken 8" }}
      />
    );

    expect(screen.getByTestId("tekken-overlay")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent(
      "Нет доступа к Tekken 8"
    );
  });

  it("для консоли показывает запасной аватар с платформой и переживает ошибку картинки", () => {
    const consoleData: TekkenOverlayDto = {
      ...trackingData,
      target: {
        ...trackingData.target!,
        avatarUrl: null,
        platform: 2,
        platformLabel: "PlayStation 5",
      },
    };

    const { rerender } = render(<TekkenOverlayCard data={consoleData} />);

    expect(
      screen.getByRole("img", { name: "Аватар KazuyaMain, PlayStation 5" })
    ).toBeInTheDocument();
    expect(screen.queryByRole("img", { name: "Аватар KazuyaMain" })).toBeNull();

    rerender(<TekkenOverlayCard data={trackingData} />);
    fireEvent.error(screen.getByRole("img", { name: "Аватар KazuyaMain" }));

    expect(
      screen.getByRole("img", { name: "Аватар KazuyaMain, Steam" })
    ).toBeInTheDocument();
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
    expect(screen.getByText("KazuyaMain")).toBeInTheDocument();
  });
});
