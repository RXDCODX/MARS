/* eslint-disable unicorn/no-null -- контракт API использует null для отсутствующих полей */
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  type VoiceClipHistoryEntryDto,
  VoiceClipsApiError,
} from "@/shared/api/manual/voiceClips";

import {
  useVoiceClipsHistory,
  VOICE_CLIPS_POLL_INTERVAL_MS,
  VOICE_CLIPS_POLL_TIMEOUT_MS,
} from "./useVoiceClipsHistory";

const entry = (
  overrides: Partial<VoiceClipHistoryEntryDto> = {}
): VoiceClipHistoryEntryDto => ({
  id: "clip-1",
  createdAtUtc: "2026-12-28T10:00:00Z",
  phrase: "привет мир",
  source: "auto",
  status: "creating",
  twitchClipId: null,
  editUrl: "https://clips.twitch.tv/edit/1",
  clipUrl: null,
  error: null,
  ...overrides,
});

const makeApi = () => ({
  getHistory: vi.fn(),
  getHistoryEntry: vi.fn(),
});

const flush = async () => {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
  });
};

describe("useVoiceClipsHistory", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2026-12-28T10:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("загружает историю и опрашивает creating до ready, затем останавливается", async () => {
    const api = makeApi();
    api.getHistory.mockResolvedValue([entry()]);
    api.getHistoryEntry.mockResolvedValueOnce(entry()).mockResolvedValueOnce(
      entry({
        status: "ready",
        clipUrl: "https://clips.twitch.tv/abc",
        twitchClipId: "abc",
      })
    );

    const { result } = renderHook(() => useVoiceClipsHistory(api));

    await flush();
    expect(result.current.loading).toBe(false);
    expect(result.current.entries).toHaveLength(1);
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(1);
    expect(result.current.entries[0].status).toBe("creating");

    await act(async () => {
      vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS);
    });
    await flush();

    expect(result.current.entries[0].status).toBe("ready");
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(2);
    expect(result.current.entries[0].clipUrl).toBe(
      "https://clips.twitch.tv/abc"
    );

    await act(async () => {
      vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS * 3);
    });
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(2);
  });

  it("останавливает опрос на 404 и помечает запись ошибкой", async () => {
    const api = makeApi();
    api.getHistory.mockResolvedValue([entry()]);
    api.getHistoryEntry.mockRejectedValue(
      new VoiceClipsApiError("Запись истории не найдена.", 404, {
        error: "Запись истории не найдена.",
      })
    );

    const { result } = renderHook(() => useVoiceClipsHistory(api));

    await flush();
    await flush();

    expect(result.current.entries[0].status).toBe("failed");
    expect(result.current.entries[0].error).toBe("Запись истории не найдена.");

    await act(async () => {
      vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS * 4);
    });
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(1);
  });

  it("прекращает опрос после двух минут и показывает таймаут", async () => {
    const api = makeApi();
    api.getHistory.mockResolvedValue([entry()]);
    api.getHistoryEntry.mockResolvedValue(entry());

    const { result } = renderHook(() => useVoiceClipsHistory(api));

    await flush();
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(1);
    expect(result.current.pollTimedOut).toBe(false);

    const steps = Math.ceil(
      VOICE_CLIPS_POLL_TIMEOUT_MS / VOICE_CLIPS_POLL_INTERVAL_MS
    );
    for (let step = 0; step <= steps; step += 1) {
      await act(async () => {
        vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS);
      });

      await flush();
    }

    expect(result.current.pollTimedOut).toBe(true);
    const callsAtTimeout = api.getHistoryEntry.mock.calls.length;

    await act(async () => {
      vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS * 5);
    });
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(callsAtTimeout);

    act(() => {
      result.current.refresh();
    });
    await flush();
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(callsAtTimeout + 1);
  });

  it("очищает интервал и прерывает опрос при размонтировании", async () => {
    const api = makeApi();
    api.getHistory.mockResolvedValue([entry()]);
    api.getHistoryEntry.mockResolvedValue(entry());

    const { unmount } = renderHook(() => useVoiceClipsHistory(api));

    await flush();
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(1);

    unmount();

    await act(async () => {
      vi.advanceTimersByTime(VOICE_CLIPS_POLL_INTERVAL_MS * 5);
    });
    await flush();
    expect(api.getHistoryEntry).toHaveBeenCalledTimes(1);
  });

  it("добавляет запись сверху без дублей и поддерживает ошибку загрузки", async () => {
    const api = makeApi();
    api.getHistory
      .mockRejectedValueOnce(new Error("Сеть недоступна"))
      .mockResolvedValueOnce([]);

    const { result } = renderHook(() => useVoiceClipsHistory(api));

    await flush();
    expect(result.current.loading).toBe(false);
    expect(result.current.error).toBeInstanceOf(Error);

    act(() => {
      result.current.refresh();
    });
    await flush();
    expect(result.current.loading).toBe(false);
    expect(result.current.error).toBeUndefined();

    act(() => {
      result.current.addEntry(entry({ id: "new", status: "ready" }));
      result.current.addEntry(entry({ id: "new", status: "ready" }));
    });
    expect(result.current.entries).toHaveLength(1);
    expect(result.current.entries[0].id).toBe("new");
  });
});
