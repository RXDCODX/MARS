import {
  act,
  fireEvent,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type {
  CookieEventDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { renderWithProviders } from "@/tests/renderWithProviders";

import MediaCookieLogsCard, {
  LOGS_LIMIT,
  LOGS_REFRESH_INTERVAL_MS,
} from "./MediaCookieLogsCard";

const envelope = <T,>(result: T) => ({
  success: true,
  result,
  errorMessage: undefined,
  statusCode: 200,
});

const deferred = <T,>() => Promise.withResolvers<T>();

const logEntry = (overrides: Partial<CookieEventDto> = {}): CookieEventDto => ({
  id: 1,
  occurredAtUtc: "2026-12-20T12:00:00Z",
  provider: "youtube",
  source: "userscript",
  action: "sync",
  outcome: "saved",
  level: "info",
  message: "Cookies сохранены.",
  durationMs: 120,
  revision: 2,
  ...overrides,
});

const createApi = () => {
  const apiMocks = {
    getLogs: vi.fn().mockResolvedValue(envelope([logEntry()])),
  };

  return { apiMocks, api: apiMocks as unknown as YouTubeCookiesApi };
};

const originalVisibility = Object.getOwnPropertyDescriptor(
  document,
  "visibilityState"
);

const setVisibility = (value: DocumentVisibilityState) => {
  Object.defineProperty(document, "visibilityState", {
    configurable: true,
    get: () => value,
  });
};

afterEach(() => {
  if (originalVisibility) {
    Object.defineProperty(document, "visibilityState", originalVisibility);
  } else {
    Reflect.deleteProperty(document, "visibilityState");
  }
  vi.useRealTimers();
});

describe("MediaCookieLogsCard", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("загружает логи, сортирует новые сверху и показывает все колонки", async () => {
    const { api, apiMocks } = createApi();
    const cookieGetter = vi.fn(() => "");

    Object.defineProperty(document, "cookie", {
      configurable: true,
      get: cookieGetter,
    });

    apiMocks.getLogs.mockResolvedValue(
      envelope([
        logEntry({
          id: 1,
          occurredAtUtc: "2026-12-20T10:00:00Z",
          level: "info",
          message: "Старое событие",
        }),
        logEntry({
          id: 2,
          occurredAtUtc: "2026-12-20T12:00:00Z",
          provider: "twitch",
          source: "cron",
          action: "refresh",
          outcome: "failed",
          level: "debug",
          message: "Новое событие <script>alert(1)</script>",
          durationMs: undefined,
          revision: undefined,
        }),
        logEntry({
          id: 3,
          occurredAtUtc: "2026-12-20T11:00:00Z",
          provider: "yandex-music",
          source: "manual",
          level: "warning",
          message: "Текст предупреждения",
          durationMs: 42,
          revision: 3,
        }),
      ])
    );

    const view = renderWithProviders(<MediaCookieLogsCard api={api} />);

    expect(await screen.findByText(/Новое событие/)).toBeTruthy();
    expect(apiMocks.getLogs).toHaveBeenCalledWith(
      expect.objectContaining({
        provider: undefined,
        source: undefined,
        limit: LOGS_LIMIT,
        signal: expect.any(AbortSignal),
      })
    );

    const newer = screen.getByText(/Новое событие/);
    const older = screen.getByText("Старое событие");
    expect(
      newer.compareDocumentPosition(older) & Node.DOCUMENT_POSITION_FOLLOWING
    ).toBeTruthy();

    const table = within(screen.getByTestId("media-cookie-logs-table"));
    expect(table.getByText("YouTube")).toBeTruthy();
    expect(table.getByText("Userscript")).toBeTruthy();
    expect(table.getByText("twitch")).toBeTruthy();
    expect(table.getByText("cron")).toBeTruthy();
    expect(table.getByText("debug")).toBeTruthy();
    expect(table.getByText("Яндекс.Музыка")).toBeTruthy();
    expect(table.getByText("Ручная загрузка")).toBeTruthy();
    expect(table.getByText("Предупреждение")).toBeTruthy();
    expect(table.getByText("Текст предупреждения")).toBeTruthy();
    expect(table.getByText("Информация")).toBeTruthy();
    expect(table.getByText("120 мс")).toBeTruthy();
    expect(table.getByText("42 мс")).toBeTruthy();
    expect(table.getByText("#3")).toBeTruthy();
    expect(table.getAllByText("—").length).toBeGreaterThanOrEqual(2);
    expect(view.container.querySelector("script")).toBeNull();
    expect(cookieGetter).not.toHaveBeenCalled();
  });

  it("показывает загрузку, ошибку и повторяет запрос", async () => {
    const { api, apiMocks } = createApi();
    const pending = deferred<ReturnType<typeof envelope>>();

    apiMocks.getLogs
      .mockReturnValueOnce(pending.promise)
      .mockResolvedValueOnce(envelope([logEntry()]));

    renderWithProviders(<MediaCookieLogsCard api={api} />);

    expect(await screen.findByText("Загрузка логов cookies...")).toBeTruthy();

    pending.reject(new Error("Сеть недоступна"));

    expect(
      await screen.findByText("Не удалось загрузить логи cookies")
    ).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("Cookies сохранены.")).toBeTruthy();
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(2);
  });

  it("показывает пустое состояние", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getLogs.mockResolvedValue(envelope([]));

    renderWithProviders(<MediaCookieLogsCard api={api} />);

    expect(await screen.findByText("Логов cookies пока нет.")).toBeTruthy();
  });

  it("передаёт выбранные фильтры в запрос логов", async () => {
    const { api, apiMocks } = createApi();

    renderWithProviders(<MediaCookieLogsCard api={api} />);
    await screen.findByText("Cookies сохранены.");

    fireEvent.change(screen.getByLabelText("Провайдер"), {
      target: { value: "yandex-music" },
    });
    fireEvent.change(screen.getByLabelText("Источник"), {
      target: { value: "telegram" },
    });

    await waitFor(() => {
      expect(apiMocks.getLogs).toHaveBeenLastCalledWith(
        expect.objectContaining({
          provider: "yandex-music",
          source: "telegram",
          limit: LOGS_LIMIT,
        })
      );
    });
  });

  it("обновляет логи по кнопке и предупреждает об ошибке обновления", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getLogs
      .mockResolvedValueOnce(envelope([logEntry()]))
      .mockRejectedValueOnce(new Error("Сервис недоступен"))
      .mockResolvedValueOnce(
        envelope([logEntry({ id: 8, message: "Свежее событие" })])
      );

    renderWithProviders(<MediaCookieLogsCard api={api} />);
    await screen.findByText("Cookies сохранены.");

    fireEvent.click(
      screen.getByRole("button", { name: "Обновить логи cookies" })
    );

    expect(
      await screen.findByText("Не удалось обновить логи cookies")
    ).toBeTruthy();
    expect(screen.getByText("Cookies сохранены.")).toBeTruthy();
    expect(screen.getByText("Сервис недоступен")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("Свежее событие")).toBeTruthy();
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(3);
  });

  it("автообновляет логи каждые 15 секунд только на видимой вкладке", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const { api, apiMocks } = createApi();

    renderWithProviders(<MediaCookieLogsCard api={api} />);

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(1);
    expect(screen.getByText("Cookies сохранены.")).toBeTruthy();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(LOGS_REFRESH_INTERVAL_MS);
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(2);

    setVisibility("hidden");
    await act(async () => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(LOGS_REFRESH_INTERVAL_MS * 3);
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(2);

    setVisibility("visible");
    await act(async () => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(LOGS_REFRESH_INTERVAL_MS);
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(3);
  });

  it("не запрашивает логи в фоне, если вкладка изначально скрыта", async () => {
    setVisibility("hidden");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const { api, apiMocks } = createApi();

    renderWithProviders(<MediaCookieLogsCard api={api} />);

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(1);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(LOGS_REFRESH_INTERVAL_MS * 2);
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(1);
  });

  it("очищает старые строки при смене фильтра, даже если новый запрос упал", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getLogs
      .mockResolvedValueOnce(
        envelope([logEntry({ message: "Старое событие" })])
      )
      .mockRejectedValueOnce(new Error("Фильтр недоступен"));

    renderWithProviders(<MediaCookieLogsCard api={api} />);
    expect(await screen.findByText("Старое событие")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Провайдер"), {
      target: { value: "youtube" },
    });

    expect(
      await screen.findByText("Не удалось загрузить логи cookies")
    ).toBeTruthy();
    expect(screen.getByText("Фильтр недоступен")).toBeTruthy();
    expect(screen.queryByText("Старое событие")).toBeNull();
  });

  it("снимает индикатор загрузки, если фоновый запрос прервал первичный", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const { api, apiMocks } = createApi();
    const first = deferred<ReturnType<typeof envelope>>();
    const second = deferred<ReturnType<typeof envelope>>();

    apiMocks.getLogs
      .mockReturnValueOnce(first.promise)
      .mockReturnValueOnce(second.promise);

    renderWithProviders(<MediaCookieLogsCard api={api} />);
    expect(screen.getByText("Загрузка логов cookies...")).toBeTruthy();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(LOGS_REFRESH_INTERVAL_MS);
    });
    expect(apiMocks.getLogs).toHaveBeenCalledTimes(2);

    await act(async () => {
      second.reject(new Error("Фоновый сбой"));
      await Promise.resolve();
    });

    expect(
      await screen.findByText("Не удалось загрузить логи cookies")
    ).toBeTruthy();
    expect(screen.queryByText("Загрузка логов cookies...")).toBeNull();

    await act(async () => {
      first.reject(new Error("Прерванный запрос"));
      await Promise.resolve();
    });
  });
});
