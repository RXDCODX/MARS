import { beforeEach, describe, expect, it, vi } from "vitest";

/**
 * Модуль держит флаг `isBackgroundAudioMuted` на уровне модуля, поэтому
 * каждый тест импортирует свежую копию модуля и свежего стора хаба.
 */
async function loadModules() {
  vi.resetModules();
  const audio = await import("./mikuMondayAudio");
  const { useOverlayHubStore } =
    await import("@/shared/stores/overlayHubStore");
  return { audio, useOverlayHubStore };
}

beforeEach(() => {
  vi.restoreAllMocks();
});

describe("mikuMondayAudio", () => {
  it("без подключения к хабу mute ничего не делает и флаг не ставит", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({
      status: "disconnected",
      invoke,
    } as never);

    await audio.requestMuteOtherAudio();

    expect(invoke).not.toHaveBeenCalled();
    expect(audio.isOtherAudioMuted()).toBe(false);
  });

  it("connected: mute ставит флаг, повторный mute — early return", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await audio.requestMuteOtherAudio();
    expect(invoke).toHaveBeenCalledWith("MuteAll");
    expect(audio.isOtherAudioMuted()).toBe(true);

    await audio.requestMuteOtherAudio();
    expect(invoke).toHaveBeenCalledTimes(1);
    expect(audio.isOtherAudioMuted()).toBe(true);
  });

  it("отказ invoke при mute: флаг сброшен, ошибка проброшена, можно повторить", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi
      .fn()
      .mockRejectedValueOnce(new Error("hub down"))
      .mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await expect(audio.requestMuteOtherAudio()).rejects.toThrow("hub down");
    expect(audio.isOtherAudioMuted()).toBe(false);

    await audio.requestMuteOtherAudio();
    expect(audio.isOtherAudioMuted()).toBe(true);
  });

  it("unmute без mute — no-op, invoke не зовётся", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await audio.requestUnmuteOtherAudio();

    expect(invoke).not.toHaveBeenCalled();
    expect(audio.isOtherAudioMuted()).toBe(false);
  });

  it("mute -> unmute при connected: UnmuteSessions и флаг сброшен в finally", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await audio.requestMuteOtherAudio();
    expect(audio.isOtherAudioMuted()).toBe(true);

    await audio.requestUnmuteOtherAudio();
    expect(invoke).toHaveBeenCalledWith("UnmuteSessions");
    expect(audio.isOtherAudioMuted()).toBe(false);
  });

  it("mute -> отключение хаба -> unmute: invoke не зовётся, флаг всё равно сброшен", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await audio.requestMuteOtherAudio();
    useOverlayHubStore.setState({ status: "disconnected" } as never);

    await audio.requestUnmuteOtherAudio();
    expect(invoke).toHaveBeenCalledTimes(1);
    expect(invoke).not.toHaveBeenCalledWith("UnmuteSessions");
    expect(audio.isOtherAudioMuted()).toBe(false);
  });

  it("unmute с отказом invoke: ошибка проброшена, finally всё равно сбрасывает флаг", async () => {
    const { audio, useOverlayHubStore } = await loadModules();
    const invoke = vi
      .fn()
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(new Error("unmute down"));
    useOverlayHubStore.setState({ status: "connected", invoke } as never);

    await audio.requestMuteOtherAudio();
    await expect(audio.requestUnmuteOtherAudio()).rejects.toThrow(
      "unmute down"
    );
    expect(audio.isOtherAudioMuted()).toBe(false);
  });
});
