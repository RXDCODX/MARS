import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

class FakeAudio {
  static instances: FakeAudio[] = [];
  static playImplementation: () => Promise<void> = () =>
    Promise.resolve(undefined);

  readonly src: string;
  currentTime = 0;
  preload = "";
  readonly play = vi.fn<() => Promise<void>>(() =>
    FakeAudio.playImplementation()
  );
  readonly pause = vi.fn();
  readonly load = vi.fn();

  constructor(src?: string) {
    this.src = src ?? "";
    FakeAudio.instances.push(this);
  }
}

describe("prediction sound player", () => {
  beforeEach(() => {
    vi.resetModules();
    FakeAudio.instances = [];
    FakeAudio.playImplementation = () => Promise.resolve(undefined);
    vi.stubGlobal("Audio", FakeAudio);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("plays the requested bundled cue and resets it before playing", async () => {
    const { playPredictionCue } = await import("./sound");

    playPredictionCue("start");

    expect(FakeAudio.instances).toHaveLength(1);
    expect(FakeAudio.instances[0].src).toContain("start.ogg");
    expect(FakeAudio.instances[0].currentTime).toBe(0);
    expect(FakeAudio.instances[0].play).toHaveBeenCalledTimes(1);
  });

  it("stops the previous cue before starting the next one", async () => {
    const { playPredictionCue } = await import("./sound");

    playPredictionCue("start");
    const first = FakeAudio.instances[0];
    first.currentTime = 0.2;

    playPredictionCue("lock");
    const second = FakeAudio.instances[1];

    expect(first.pause).toHaveBeenCalledTimes(1);
    expect(first.currentTime).toBe(0);
    expect(second.src).toContain("lock.ogg");
    expect(second.play).toHaveBeenCalledTimes(1);
    expect(first.pause.mock.invocationCallOrder[0]).toBeLessThan(
      second.play.mock.invocationCallOrder[0]
    );
  });

  it("reuses the cached element for the same cue", async () => {
    const { playPredictionCue } = await import("./sound");

    playPredictionCue("win");
    playPredictionCue("win");

    expect(FakeAudio.instances).toHaveLength(1);
    expect(FakeAudio.instances[0].play).toHaveBeenCalledTimes(2);
    expect(FakeAudio.instances[0].pause).toHaveBeenCalledTimes(1);
  });

  it("catches rejected play() promises and synchronous play errors silently", async () => {
    const { playPredictionCue } = await import("./sound");

    FakeAudio.playImplementation = () => Promise.reject(new Error("autoplay"));
    expect(() => playPredictionCue("cancel")).not.toThrow();
    await Promise.resolve();

    FakeAudio.playImplementation = () => {
      throw new Error("blocked");
    };
    expect(() => playPredictionCue("start")).not.toThrow();
  });

  it("stops current sound and is safe when nothing is playing", async () => {
    const { playPredictionCue, stopPredictionSound } = await import("./sound");

    stopPredictionSound();
    playPredictionCue("win");
    const audio = FakeAudio.instances[0];
    stopPredictionSound();
    stopPredictionSound();

    expect(audio.pause).toHaveBeenCalledTimes(1);
    expect(audio.currentTime).toBe(0);
  });

  it("preloads all four cues once", async () => {
    const { preloadPredictionCues } = await import("./sound");

    preloadPredictionCues();
    preloadPredictionCues();

    expect(FakeAudio.instances).toHaveLength(4);
    expect(FakeAudio.instances.map(audio => audio.src)).toEqual([
      expect.stringContaining("start.ogg"),
      expect.stringContaining("lock.ogg"),
      expect.stringContaining("win.ogg"),
      expect.stringContaining("cancel.ogg"),
    ]);
    for (const audio of FakeAudio.instances) {
      expect(audio.preload).toBe("auto");
      expect(audio.load).toHaveBeenCalledTimes(1);
    }
  });

  it("does nothing when HTMLAudioElement is unavailable", async () => {
    vi.stubGlobal("Audio", undefined);
    const { playPredictionCue, preloadPredictionCues, stopPredictionSound } =
      await import("./sound");

    expect(() => preloadPredictionCues()).not.toThrow();
    expect(() => playPredictionCue("start")).not.toThrow();
    expect(() => stopPredictionSound()).not.toThrow();
  });
});
