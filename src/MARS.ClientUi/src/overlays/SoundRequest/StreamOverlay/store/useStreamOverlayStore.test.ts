import { beforeEach, describe, expect, it, vi } from "vitest";

import { useStreamOverlayStore } from "./useStreamOverlayStore";

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: {
    acquire: vi.fn(),
    start: vi.fn(),
  },
}));

describe("useStreamOverlayStore", () => {
  beforeEach(() => {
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

  it("устанавливает громкость", () => {
    useStreamOverlayStore.getState().setLocalVolume(50);
    expect(useStreamOverlayStore.getState().localVolume).toBe(50);
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(true);
  });

  it("игнорирует некорректную громкость", () => {
    useStreamOverlayStore.getState().setLocalVolume(200);
    expect(useStreamOverlayStore.getState().localVolume).toBe(100);
  });

  it("отмечает взаимодействие пользователя", () => {
    useStreamOverlayStore.getState().markUserInteraction();
    expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(true);
  });

  it("устанавливает контекст основного плеера", () => {
    useStreamOverlayStore.getState().setIsMainPlayerContext(false);
    expect(useStreamOverlayStore.getState().isMainPlayerContext).toBe(false);
  });

  it("регистрирует получатель времени", () => {
    const getter = () => 42;
    useStreamOverlayStore.getState().registerTimeGetter(getter);
    expect(useStreamOverlayStore.getState().getCurrentTimeRef).toBe(getter);
  });

  it("reportProgress шлёт прогресс в хаб и игнорирует отрицательный", async () => {
    const send = vi.fn().mockResolvedValue(undefined);
    useStreamOverlayStore.setState({ connection: { send } as never });
    await useStreamOverlayStore.getState().reportProgress(12.7);
    expect(send).toHaveBeenCalledWith("TrackProgress", 12);
    expect(useStreamOverlayStore.getState().currentProgressSeconds).toBe(12.7);
    await useStreamOverlayStore.getState().reportProgress(-1);
    expect(send).toHaveBeenCalledTimes(1);
  });

  it("notifyStarted/Ended/Error шлют события только с соединением и треком", async () => {
    const send = vi.fn().mockResolvedValue(undefined);
    const track = { id: "t1" } as never;
    // без соединения — тихий выход
    await useStreamOverlayStore.getState().notifyStarted(track);
    expect(send).not.toHaveBeenCalled();
    useStreamOverlayStore.setState({ connection: { send } as never });
    await useStreamOverlayStore.getState().notifyStarted(track);
    await useStreamOverlayStore.getState().notifyEnded(track);
    await useStreamOverlayStore.getState().notifyError(track);
    expect(send).toHaveBeenCalledWith("Started", track);
    expect(send).toHaveBeenCalledWith("Ended", track);
    expect(send).toHaveBeenCalledWith("ErrorPlaying", track);
  });

  it("syncPlaybackState синхронизирует и откатывает при ошибке хаба", async () => {
    const { PlayerStateStateEnum } = await import("@/shared/api");
    const send = vi.fn().mockResolvedValue(undefined);
    useStreamOverlayStore.setState({
      connection: { send } as never,
      playerState: { state: PlayerStateStateEnum.Paused, volume: 80 } as never,
    });
    // то же состояние — без отправки
    await useStreamOverlayStore
      .getState()
      .syncPlaybackState(PlayerStateStateEnum.Paused);
    expect(send).not.toHaveBeenCalled();
    await useStreamOverlayStore
      .getState()
      .syncPlaybackState(PlayerStateStateEnum.Playing);
    expect(send).toHaveBeenCalledWith(
      "FrontStateChange",
      expect.objectContaining({ state: PlayerStateStateEnum.Playing })
    );
    send.mockRejectedValueOnce(new Error("down"));
    await useStreamOverlayStore
      .getState()
      .syncPlaybackState(PlayerStateStateEnum.Paused);
    expect(useStreamOverlayStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Playing
    );
  });

  it("init помечает инициализацию, повторный init не делает повторной работы", async () => {
    const { soundRequestConnection } =
      await import("@/shared/api/realtime/hubConnections");
    const { SoundRequest } = await import("@/shared/api");
    (
      SoundRequest.prototype as unknown as Record<string, unknown>
    ).soundRequestStateList = vi
      .fn()
      .mockResolvedValue({ data: { data: null } });
    vi.mocked(soundRequestConnection.acquire).mockReturnValue(vi.fn());
    vi.mocked(soundRequestConnection.start).mockResolvedValue({
      send: vi.fn(),
    } as never);
    await useStreamOverlayStore.getState().init(true);
    expect(useStreamOverlayStore.getState().isInitialized).toBe(true);
    expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(true);
    await useStreamOverlayStore.getState().init(false);
    expect(soundRequestConnection.acquire).toHaveBeenCalledTimes(1);
    await useStreamOverlayStore.getState().dispose();
    expect(useStreamOverlayStore.getState().isInitialized).toBe(false);
    expect(useStreamOverlayStore.getState().playerState).toBeNull();
  });
});
