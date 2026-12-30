import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { VoiceActivationSettingsDto } from "@/shared/api/manual/voiceActivation";

const apiMocks = vi.hoisted(() => ({
  getSettings: vi.fn(),
  setPaused: vi.fn(),
}));

vi.mock("@/shared/api/manual/voiceActivation", async importOriginal => {
  const actual =
    await importOriginal<
      typeof import("@/shared/api/manual/voiceActivation")
    >();

  class VoiceActivationApi {
    getSettings = apiMocks.getSettings;
    setPaused = apiMocks.setPaused;
  }

  return { ...actual, VoiceActivationApi };
});

import { useVoiceActivationPause } from "./useVoiceActivationPause";

const settings = (
  overrides: Partial<VoiceActivationSettingsDto> = {}
): VoiceActivationSettingsDto => ({
  globalCooldownSeconds: 5,
  perAlertCooldownSeconds: 30,
  transcriptWindowWords: 20,
  isPaused: false,
  ...overrides,
});

const flush = async (): Promise<void> => {
  for (let index = 0; index < 8; index += 1) await Promise.resolve();
};

describe("useVoiceActivationPause", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    apiMocks.getSettings.mockReset();
    apiMocks.getSettings.mockResolvedValue(settings());
    apiMocks.setPaused.mockReset();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("загружает статус и опрашивает сервер каждые 3 секунды", async () => {
    const { result, unmount } = renderHook(() => useVoiceActivationPause());
    await act(async () => {
      await flush();
    });
    expect(result.current.loading).toBe(false);
    expect(result.current.isPaused).toBe(false);
    expect(apiMocks.getSettings).toHaveBeenCalledTimes(1);

    apiMocks.getSettings.mockResolvedValueOnce(settings({ isPaused: true }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000);
      await flush();
    });
    expect(apiMocks.getSettings).toHaveBeenCalledTimes(2);
    expect(result.current.isPaused).toBe(true);

    unmount();
  });

  it("ошибка паузы показывается и не меняет статус", async () => {
    apiMocks.setPaused.mockRejectedValueOnce(new Error("Сервис недоступен"));
    const { result, unmount } = renderHook(() => useVoiceActivationPause());
    await act(async () => {
      await flush();
    });

    await act(async () => {
      await result.current.setPaused(true);
      await flush();
    });
    expect(result.current.isPaused).toBe(false);
    expect(result.current.error).toBe("Сервис недоступен");
    expect(result.current.pending).toBe(false);
    unmount();
  });

  it("успешная пауза обновляет настройки и снимает ошибку", async () => {
    apiMocks.getSettings.mockRejectedValueOnce(new Error("нет связи"));
    const { result, unmount } = renderHook(() => useVoiceActivationPause());
    await act(async () => {
      await flush();
    });
    expect(result.current.error).toBe("нет связи");

    apiMocks.setPaused.mockResolvedValueOnce(settings({ isPaused: true }));
    await act(async () => {
      await result.current.setPaused(true);
      await flush();
    });
    expect(apiMocks.setPaused).toHaveBeenCalledWith({ paused: true });
    expect(result.current.isPaused).toBe(true);
    expect(result.current.error).toBeUndefined();
    unmount();
  });

  it("устаревший ответ опроса не перезаписывает результат паузы", async () => {
    const { result, unmount } = renderHook(() => useVoiceActivationPause());
    await act(async () => {
      await flush();
    });

    const stalePoll = Promise.withResolvers<VoiceActivationSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(stalePoll.promise);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000);
    });

    apiMocks.setPaused.mockResolvedValueOnce(settings({ isPaused: true }));
    await act(async () => {
      await result.current.setPaused(true);
      await flush();
    });
    expect(result.current.isPaused).toBe(true);

    await act(async () => {
      stalePoll.resolve(settings({ isPaused: false }));
      await flush();
    });
    expect(result.current.isPaused).toBe(true);
    unmount();
  });
});
