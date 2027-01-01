/* eslint-disable unicorn/no-null -- null в моках хаба повторяет реальные типы стора */
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { useStreamOverlayStore } from "./useStreamOverlayStore";

const mocks = vi.hoisted(() => ({
  release: vi.fn(),
  acquire: vi.fn(),
  start: vi.fn(),
  send: vi.fn(),
  stateList: vi.fn(),
  handlers: {
    current: null as Record<string, (payload: never) => void> | null,
  },
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SoundRequestStub {
    soundRequestStateList = mocks.stateList;
  }
  return { ...actual, SoundRequest: SoundRequestStub };
});

const makePlayerState = (overrides: Record<string, unknown> = {}) => ({
  id: "state-1",
  stateVersion: "v1",
  state: PlayerStateStateEnum.Playing,
  volume: 70,
  currentTrackProgress: "1:30",
  currentQueueItem: { id: "q1", track: { id: "t1" } },
  ...overrides,
});

const ok = (data: unknown) => ({ data: { success: true, data } });

const handler = () => {
  const captured = mocks.handlers.current?.PlayerStateChange;
  if (!captured) throw new Error("PlayerStateChange handler not captured");
  return captured;
};

beforeEach(async () => {
  vi.clearAllMocks();
  vi.spyOn(console, "error").mockImplementation(() => {});
  mocks.handlers.current = null;
  mocks.send.mockResolvedValue(undefined);
  mocks.acquire.mockImplementation(
    (handlers: Record<string, (payload: never) => void>) => {
      mocks.handlers.current = handlers;
      return mocks.release;
    }
  );
  mocks.start.mockResolvedValue({ send: mocks.send });
  mocks.stateList.mockResolvedValue(ok(makePlayerState()));

  await useStreamOverlayStore.getState().dispose();
  useStreamOverlayStore.setState({
    playerState: null,
    hasUserInteracted: false,
    currentProgressSeconds: 0,
    connection: null,
    isInitialized: false,
    localVolume: 100,
    isVolumeManuallyChanged: false,
    isMainPlayerContext: true,
    getCurrentTimeRef: null,
  });
});

describe("useStreamOverlayStore: снимок состояния при init", () => {
  it("применяет снимок: прогресс и громкость из ответа API", async () => {
    await useStreamOverlayStore.getState().init(false);

    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().playerState).toBeTruthy()
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(90);
    expect(useStreamOverlayStore.getState().localVolume).toBe(70);
    expect(useStreamOverlayStore.getState().connection).toBeTruthy();
  });

  it("игнорирует снимок, если хаб уже прислал состояние раньше ответа API", async () => {
    let resolveSnapshot: (value: unknown) => void = () => {};
    mocks.stateList.mockReturnValue(
      new Promise(resolve => {
        resolveSnapshot = resolve;
      })
    );

    await useStreamOverlayStore.getState().init(false);
    handler()(
      makePlayerState({
        volume: 33,
        currentTrackProgress: "0:07",
        currentQueueItem: { id: "q-live", track: { id: "t-live" } },
      }) as never
    );
    expect(useStreamOverlayStore.getState().playerState?.volume).toBe(33);

    await resolveSnapshot(ok(makePlayerState({ volume: 99 })));
    await Promise.resolve();
    await Promise.resolve();

    expect(useStreamOverlayStore.getState().playerState?.volume).toBe(33);
  });

  it("отсутствие снимка оставляет playerState пустым, ошибка снимка логируется", async () => {
    mocks.stateList.mockResolvedValue(ok(null));
    await useStreamOverlayStore.getState().init(false);
    await Promise.resolve();
    await Promise.resolve();
    expect(useStreamOverlayStore.getState().playerState).toBeNull();

    await useStreamOverlayStore.getState().dispose();
    mocks.stateList.mockRejectedValueOnce(new Error("api down"));
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(console.error).toHaveBeenCalledWith(
        expect.stringContaining("Не удалось загрузить состояние плеера"),
        expect.anything()
      )
    );
    expect(useStreamOverlayStore.getState().playerState).toBeNull();
  });

  it("ошибка подключения к хабу логируется, init остаётся помеченным", async () => {
    mocks.start.mockRejectedValue(new Error("hub down"));
    await useStreamOverlayStore.getState().init(true);
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Не удалось подключиться к хабу"),
      expect.anything()
    );
    expect(useStreamOverlayStore.getState().isInitialized).toBe(true);
    expect(useStreamOverlayStore.getState().connection).toBeNull();
  });
});

describe("useStreamOverlayStore: обработчик PlayerStateChange", () => {
  it("авторитетный прогресс 0 на том же треке применяется как позиция", async () => {
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().playerState).toBeTruthy()
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(90);

    handler()(
      makePlayerState({ volume: 55, currentTrackProgress: "0:00" }) as never
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(0);
    expect(useStreamOverlayStore.getState().localVolume).toBe(55);
  });

  it("новый трек сбрасывает прогресс на значение из события", async () => {
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().playerState).toBeTruthy()
    );

    handler()(
      makePlayerState({
        volume: 60,
        currentTrackProgress: "0:05",
        currentQueueItem: { id: "q2", track: { id: "t2" } },
      }) as never
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(5);
    expect(useStreamOverlayStore.getState().localVolume).toBe(60);
  });

  it("ручная громкость сохраняется, пока серверная громкость не меняется", async () => {
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().playerState).toBeTruthy()
    );

    useStreamOverlayStore.getState().setLocalVolume(33);
    handler()(makePlayerState({ volume: 70 }) as never);
    expect(useStreamOverlayStore.getState().localVolume).toBe(33);
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(true);
  });

  it("изменение громкости с треклиста применяется поверх ручной правки", async () => {
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().playerState).toBeTruthy()
    );

    useStreamOverlayStore.getState().setLocalVolume(33);
    handler()(makePlayerState({ volume: 80 }) as never);
    expect(useStreamOverlayStore.getState().localVolume).toBe(80);
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(
      false
    );

    handler()(makePlayerState({ volume: 55 }) as never);
    expect(useStreamOverlayStore.getState().localVolume).toBe(55);
  });

  it("первое событие без предыдущего состояния берёт прогресс из события, событие без трека не сбрасывает", async () => {
    mocks.stateList.mockResolvedValue(ok(null));
    await useStreamOverlayStore.getState().init(false);
    await Promise.resolve();
    expect(useStreamOverlayStore.getState().playerState).toBeNull();

    handler()(
      makePlayerState({
        volume: 44,
        currentTrackProgress: "0:12",
        currentQueueItem: { id: "q-first", track: { id: "t-first" } },
      }) as never
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(12);
    expect(useStreamOverlayStore.getState().localVolume).toBe(44);

    handler()(
      makePlayerState({
        volume: 45,
        currentTrackProgress: "0:00",
        currentQueueItem: { id: "q-first", track: { id: "t-first" } },
      }) as never
    );
    // Тот же трек, но прогресс 0 — это авторитетная позиция перемотки в начало.
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(0);

    handler()(
      makePlayerState({
        volume: 46,
        currentTrackProgress: "0:20",
        currentQueueItem: null,
      }) as never
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(20);
  });

  it("dispose отпускает владение соединением и сбрасывает стор", async () => {
    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(useStreamOverlayStore.getState().isInitialized).toBe(true)
    );
    mocks.release.mockClear();

    await useStreamOverlayStore.getState().dispose();
    expect(mocks.release).toHaveBeenCalledTimes(1);
    expect(useStreamOverlayStore.getState().playerState).toBeNull();
    expect(useStreamOverlayStore.getState().localVolume).toBe(100);
  });

  it("проводит browserTrack через REST-снимок и SignalR, очищает при null", async () => {
    const browserTrack = {
      source: "soundcloud",
      title: "Browser Song",
      artist: "Browser Artist",
      album: null,
      artworkUrl: null,
      url: "https://soundcloud.com/artist/song",
      durationSeconds: null,
      positionSeconds: 5,
      reportedAtUtc: "2026-01-01T12:00:00.000Z",
    };
    mocks.stateList.mockResolvedValueOnce(
      ok(
        makePlayerState({
          state: PlayerStateStateEnum.Stopped,
          currentQueueItem: undefined,
          currentTrackProgress: undefined,
          browserTrack,
        })
      )
    );

    await useStreamOverlayStore.getState().init(false);
    await vi.waitFor(() =>
      expect(
        useStreamOverlayStore.getState().playerState?.browserTrack
      ).toEqual(browserTrack)
    );
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(0);

    const updatedTrack = { ...browserTrack, title: "Updated Browser Song" };
    handler()(
      makePlayerState({
        currentQueueItem: undefined,
        browserTrack: updatedTrack,
      }) as never
    );
    expect(useStreamOverlayStore.getState().playerState?.browserTrack).toEqual(
      updatedTrack
    );

    handler()(
      makePlayerState({
        currentQueueItem: undefined,
        browserTrack: null,
      }) as never
    );
    expect(
      useStreamOverlayStore.getState().playerState?.browserTrack
    ).toBeNull();
  });
});
