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
});
