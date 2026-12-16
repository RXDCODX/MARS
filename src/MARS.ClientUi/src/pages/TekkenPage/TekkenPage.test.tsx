import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type {
  TekkenStatusDto,
  TekkenTargetPreviewDto,
} from "@/shared/api/tekken";

import { Providers } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  getStatus: vi.fn(),
  previewTarget: vi.fn(),
  confirmTarget: vi.fn(),
  clearTarget: vi.fn(),
  updateSettings: vi.fn(),
  refresh: vi.fn(),
  getOverlay: vi.fn(),
}));

vi.mock("@/shared/api/tekken", () => ({
  tekkenApi: {
    getStatus: mocks.getStatus,
    previewTarget: mocks.previewTarget,
    confirmTarget: mocks.confirmTarget,
    clearTarget: mocks.clearTarget,
    updateSettings: mocks.updateSettings,
    refresh: mocks.refresh,
    getOverlay: mocks.getOverlay,
  },
}));

const framedataMocks = vi.hoisted(() => ({
  getCharacters: vi.fn().mockResolvedValue([]),
  getCharacter: vi.fn(),
  search: vi.fn(),
  addAlias: vi.fn(),
  removeAlias: vi.fn(),
}));

vi.mock("@/shared/api/framedata", () => ({
  framedataApi: framedataMocks,
}));

import TekkenPage from "./TekkenPage";

const preview: TekkenTargetPreviewDto = {
  tekkenId: "3S0-0002",
  displayTekkenId: "3S0-0002",
  playerName: "JinPlayer",
  platform: 2,
  platformLabel: "PlayStation 5",
  steamId64: null,
  steamNickname: null,
  avatarUrl: null,
  mainCharaId: "2",
  mainCharaName: "Jin Kazama",
  mainCharaRank: 20,
  mainCharaRankName: "Mighty Ruler",
  mainCharaRankPoint: 500,
  tekkenPower: 123456,
};

const statusWithoutTarget: TekkenStatusDto = {
  target: null,
  pollIntervalSeconds: 45,
  isTracking: false,
  errorMessage: null,
  lastSuccessAtUtc: null,
  stats: null,
};

const statusWithTarget: TekkenStatusDto = {
  target: {
    tekkenId: "3S0-0001",
    displayTekkenId: "3S0-0001",
    playerName: "KazuyaMain",
    steamNickname: "KazuyaSteam",
    platform: 1,
    platformLabel: "Steam",
    avatarUrl: "https://example.test/kazuya.png",
    mainCharaId: "1",
    mainCharaName: "Kazuya Mishima",
    mainCharaRank: 25,
    mainCharaRankName: "Tekken God",
    mainCharaRankPoint: 1200,
  },
  pollIntervalSeconds: 30,
  isTracking: true,
  errorMessage: null,
  lastSuccessAtUtc: "2026-01-01T12:00:00Z",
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
};

const renderPage = () => {
  const result = render(
    <Providers>
      <TekkenPage />
    </Providers>
  );
  fireEvent.click(screen.getByRole("tab", { name: "Слежение" }));
  return result;
};

const findPopconfirm = async () => {
  await waitFor(() => {
    expect(document.querySelector(".ant-popconfirm")).not.toBeNull();
  });
  return document.querySelector(".ant-popconfirm") as HTMLElement;
};

describe("TekkenPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.getStatus.mockResolvedValue(statusWithTarget);
    mocks.previewTarget.mockResolvedValue(preview);
    mocks.confirmTarget.mockResolvedValue(statusWithTarget);
    mocks.clearTarget.mockResolvedValue(statusWithoutTarget);
    mocks.updateSettings.mockResolvedValue({
      ...statusWithTarget,
      pollIntervalSeconds: 60,
    });
    mocks.refresh.mockResolvedValue(statusWithTarget);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("показывает текущую цель, статистику и понятную ошибку сервиса", async () => {
    mocks.getStatus.mockResolvedValue({
      ...statusWithTarget,
      errorMessage: "MARS.Steam не подключён: войдите в Steam",
    });

    renderPage();

    expect(
      await screen.findByText("Ошибка слежения Tekken")
    ).toBeInTheDocument();
    expect(
      screen.getByText("MARS.Steam не подключён: войдите в Steam")
    ).toBeInTheDocument();
    expect(screen.getByText("KazuyaMain")).toBeInTheDocument();
    expect(screen.getByText("KazuyaSteam")).toBeInTheDocument();
    expect(screen.getAllByText("3S0-0001").length).toBeGreaterThan(0);
    expect(screen.getByText("Kazuya Mishima")).toBeInTheDocument();
    expect(screen.getByText("Tekken God · 1200 очков")).toBeInTheDocument();
    expect(screen.getByText("Победы")).toBeInTheDocument();
    expect(screen.getByText("12")).toBeInTheDocument();
    expect(screen.getByText("4")).toBeInTheDocument();
    expect(screen.getByText("+150")).toBeInTheDocument();
    expect(screen.getByText("-40")).toBeInTheDocument();
    expect(screen.getByText("+110")).toBeInTheDocument();
    expect(
      screen.getByRole("img", { name: "Аватар KazuyaMain" })
    ).toHaveAttribute("src", "https://example.test/kazuya.png");
  });

  it("показывает ошибку загрузки и восстанавливается по «Повторить»", async () => {
    mocks.getStatus
      .mockRejectedValueOnce(new Error("сервис недоступен"))
      .mockResolvedValue(statusWithTarget);

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить статус Tekken")
    ).toBeInTheDocument();
    expect(screen.getByText("сервис недоступен")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("KazuyaMain")).toBeInTheDocument();
  });

  it("проверяет Tekken ID, показывает консольного кандидата и подтверждает цель", async () => {
    mocks.getStatus.mockResolvedValue(statusWithoutTarget);
    mocks.confirmTarget.mockResolvedValue({
      ...statusWithTarget,
      target: {
        ...statusWithTarget.target!,
        tekkenId: preview.tekkenId,
        displayTekkenId: preview.displayTekkenId,
        playerName: preview.playerName,
        platform: preview.platform,
        platformLabel: preview.platformLabel,
        avatarUrl: null,
        mainCharaId: preview.mainCharaId,
        mainCharaName: preview.mainCharaName,
        mainCharaRank: preview.mainCharaRank,
        mainCharaRankName: preview.mainCharaRankName,
        mainCharaRankPoint: preview.mainCharaRankPoint,
      },
    });

    renderPage();
    expect(
      await screen.findByText(/Цель Tekken не выбрана/)
    ).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Tekken ID"), {
      target: { value: " 3S0-0002 " },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Проверить Tekken ID" })
    );

    await waitFor(() => {
      expect(mocks.previewTarget).toHaveBeenCalledWith("3S0-0002");
    });
    expect(await screen.findByText("JinPlayer")).toBeInTheDocument();
    expect(
      screen.getByText("Steam: не привязан · PlayStation 5")
    ).toBeInTheDocument();
    expect(screen.getByText("Tekken Power")).toBeInTheDocument();
    expect(
      screen.getByRole("img", { name: "Аватар JinPlayer, PlayStation 5" })
    ).toBeInTheDocument();

    fireEvent.click(
      screen.getByRole("button", { name: "Подтвердить и следить" })
    );

    await waitFor(() => {
      expect(mocks.confirmTarget).toHaveBeenCalledWith("3S0-0002");
    });
    expect(await screen.findByText("JinPlayer")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Подтвердить и следить" })
    ).toBeNull();
  });

  it("«Отмена» скрывает карточку кандидата, а ошибка preview показывается текстом", async () => {
    mocks.getStatus.mockResolvedValue(statusWithoutTarget);
    mocks.previewTarget
      .mockRejectedValueOnce(new Error("Игрок не найден"))
      .mockResolvedValueOnce({ ...preview, steamNickname: "JinSteam" });

    renderPage();
    await screen.findByText(/Цель Tekken не выбрана/);

    fireEvent.change(screen.getByLabelText("Tekken ID"), {
      target: { value: "bad" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Проверить Tekken ID" })
    );

    expect(
      (await screen.findAllByText("Игрок не найден")).length
    ).toBeGreaterThan(0);

    fireEvent.change(screen.getByLabelText("Tekken ID"), {
      target: { value: "3S0-0002" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Проверить Tekken ID" })
    );
    expect(await screen.findByText("Steam: JinSteam")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));

    await waitFor(() => {
      expect(
        screen.queryByRole("button", { name: "Подтвердить и следить" })
      ).toBeNull();
    });
    expect(mocks.confirmTarget).not.toHaveBeenCalled();
  });

  it("валидирует интервал опроса 15–600 и сохраняет корректный", async () => {
    renderPage();
    await screen.findByText("KazuyaMain");

    const input = screen.getByLabelText("Интервал опроса, секунд");
    expect(input).toHaveValue(30);

    fireEvent.change(input, { target: { value: "14" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить интервал" }));

    expect(
      await screen.findByText(/Укажите целое число от 15 до 600/)
    ).toBeInTheDocument();
    expect(mocks.updateSettings).not.toHaveBeenCalled();

    fireEvent.change(input, { target: { value: "60" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить интервал" }));

    await waitFor(() => {
      expect(mocks.updateSettings).toHaveBeenCalledWith(60);
    });
    expect(input).toHaveValue(60);
  });

  it("останавливает слежение через Popconfirm и очищает цель", async () => {
    mocks.getStatus.mockResolvedValue(statusWithTarget);

    renderPage();
    await screen.findByText("KazuyaMain");

    fireEvent.click(
      screen.getByRole("button", {
        name: "Остановить слежение и очистить",
      })
    );
    const popconfirm = await findPopconfirm();

    fireEvent.click(
      within(popconfirm).getByRole("button", {
        name: "Остановить и очистить",
      })
    );

    await waitFor(() => {
      expect(mocks.clearTarget).toHaveBeenCalledTimes(1);
    });
    expect(
      await screen.findByText(/Цель Tekken не выбрана/)
    ).toBeInTheDocument();
  });

  it("«Обновить сейчас» вызывает refresh и применяет ответ", async () => {
    mocks.getStatus.mockResolvedValue(statusWithoutTarget);
    mocks.refresh.mockResolvedValue(statusWithTarget);

    renderPage();
    await screen.findByText(/Цель Tekken не выбрана/);

    fireEvent.click(
      screen.getByRole("button", { name: "Обновить статистику Tekken сейчас" })
    );

    await waitFor(() => {
      expect(mocks.refresh).toHaveBeenCalledTimes(1);
    });
    expect(await screen.findByText("KazuyaMain")).toBeInTheDocument();
  });

  it("опрашивает статус каждые 15 секунд и сохраняет данные при ошибке опроса", async () => {
    mocks.getStatus
      .mockResolvedValueOnce(statusWithTarget)
      .mockRejectedValueOnce(new Error("сеть недоступна"));

    const setIntervalSpy = vi.spyOn(window, "setInterval");
    renderPage();
    await screen.findByText("KazuyaMain");

    const pollCall = setIntervalSpy.mock.calls.find(call => call[1] === 15_000);
    expect(pollCall).toBeTruthy();

    await act(async () => {
      (pollCall?.[0] as () => void)();
    });

    await waitFor(() => {
      expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    });
    expect(
      await screen.findByText("Не удалось обновить статус Tekken")
    ).toBeInTheDocument();
    expect(screen.getByText("KazuyaMain")).toBeInTheDocument();
  });
});
