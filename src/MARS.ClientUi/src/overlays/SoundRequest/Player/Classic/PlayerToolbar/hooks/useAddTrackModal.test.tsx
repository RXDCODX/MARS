import { renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const apiMocks = vi.hoisted(() => ({
  search: vi.fn(),
  addTrack: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    SoundRequest: function () {
      return {
        soundRequestSearchList: apiMocks.search,
        soundRequestAddTrackCreate: apiMocks.addTrack,
      };
    },
  };
});

vi.mock("@/shared/api/api-config", () => ({
  defaultApiConfig: { baseURL: "" },
  getApiBaseUrl: () => "",
}));

import { Providers } from "@/tests/renderWithProviders";

import { useAddTrackModal } from "./useAddTrackModal";

const searchResult = {
  videoId: "dQw4w9WgXcQ",
  title: "Never Gonna Give You Up",
  author: "Rick Astley",
  durationSeconds: 213,
  thumbnailUrl: "https://example.test/thumb.jpg",
  url: "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
};

function renderAddTrackHook() {
  return renderHook(() => useAddTrackModal(), { wrapper: Providers });
}

describe("useAddTrackModal", () => {
  beforeEach(() => {
    apiMocks.search.mockReset();
    apiMocks.addTrack.mockReset();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("возвращает результаты поиска и просит десять записей", async () => {
    apiMocks.search.mockResolvedValue({
      data: { success: true, message: "ok", data: [searchResult] },
    });

    const { result } = renderAddTrackHook();
    const outcome = await result.current.search("  nightcall  ");

    expect(apiMocks.search).toHaveBeenCalledWith(
      {
        query: "nightcall",
        limit: 10,
      },
      { signal: undefined }
    );
    expect(outcome).toEqual({ results: [searchResult] });
  });

  it("пробрасывает signal в запрос поиска", async () => {
    apiMocks.search.mockResolvedValue({
      data: { success: true, data: [searchResult] },
    });
    const controller = new AbortController();

    const { result } = renderAddTrackHook();
    await result.current.search("nightcall", { signal: controller.signal });

    expect(apiMocks.search).toHaveBeenCalledWith(
      { query: "nightcall", limit: 10 },
      { signal: controller.signal }
    );
  });

  it("возвращает aborted без ошибки, если запрос отменён", async () => {
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});
    const controller = new AbortController();
    apiMocks.search.mockRejectedValue({
      name: "CanceledError",
      code: "ERR_CANCELED",
    });

    const { result } = renderAddTrackHook();
    const pending = result.current.search("nightcall", {
      signal: controller.signal,
    });
    controller.abort();
    const outcome = await pending;

    expect(outcome).toEqual({ results: [], aborted: true });
    expect(consoleError).not.toHaveBeenCalled();
  });

  it("не вызывает API для уже отменённого signal", async () => {
    const controller = new AbortController();
    controller.abort();

    const { result } = renderAddTrackHook();
    const outcome = await result.current.search("nightcall", {
      signal: controller.signal,
    });

    expect(outcome).toEqual({ results: [], aborted: true });
    expect(apiMocks.search).not.toHaveBeenCalled();
  });

  it("читает полезную нагрузку из result, если data пуст", async () => {
    apiMocks.search.mockResolvedValue({
      data: { success: true, result: [searchResult] },
    });

    const { result } = renderAddTrackHook();
    const outcome = await result.current.search("nightcall");

    expect(outcome.results).toEqual([searchResult]);
    expect(outcome.error).toBeUndefined();
  });

  it("возвращает сообщение сервиса при неуспешном поиске", async () => {
    apiMocks.search.mockResolvedValue({
      data: { success: false, message: "Поиск временно недоступен" },
    });

    const { result } = renderAddTrackHook();
    const outcome = await result.current.search("nightcall");

    expect(outcome).toEqual({
      results: [],
      error: "Поиск временно недоступен",
    });
  });

  it("не бросает исключение при сетевой ошибке поиска", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    apiMocks.search.mockRejectedValue(new Error("network"));

    const { result } = renderAddTrackHook();
    const outcome = await result.current.search("nightcall");

    expect(outcome.results).toEqual([]);
    expect(outcome.error).toContain("Не удалось выполнить поиск");
  });

  it("добавляет выбранный видео-ID без пробелов по краям", async () => {
    apiMocks.addTrack.mockResolvedValue({
      data: { success: true, message: "Трек добавлен" },
    });

    const { result } = renderAddTrackHook();
    const success = await result.current.addTrack("  dQw4w9WgXcQ  ");

    expect(success).toBe(true);
    expect(apiMocks.addTrack).toHaveBeenCalledWith({ query: "dQw4w9WgXcQ" });
  });

  it("возвращает false, если сервис отказал в добавлении", async () => {
    apiMocks.addTrack.mockResolvedValue({
      data: { success: false, message: "Трек уже в очереди" },
    });

    const { result } = renderAddTrackHook();
    const success = await result.current.addTrack("dQw4w9WgXcQ");

    expect(success).toBe(false);
  });

  it("не обращается к API для пустой строки", async () => {
    const { result } = renderAddTrackHook();

    await expect(result.current.addTrack(" ".repeat(3))).resolves.toBe(false);
    expect(apiMocks.addTrack).not.toHaveBeenCalled();
  });
});
