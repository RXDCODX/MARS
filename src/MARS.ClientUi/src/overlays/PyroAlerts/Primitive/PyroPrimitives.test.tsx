/* eslint-disable unicorn/no-top-level-assignment-in-function, unicorn/no-global-object-property-assignment, unicorn/consistent-function-scoping -- счётчик путей фикстур, заглушки fetch/URL и inline фабрики vi.mock */
import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { createElement, type ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type { MediaDto } from "@/shared/api";

const mocks = vi.hoisted(() => ({
  invoke: vi.fn(),
  obsFreeze: vi.fn(),
  obsUnfreeze: vi.fn(),
  reportFailed: vi.fn(),
}));

vi.mock("@/shared/api/realtime/useOverlayHubInvoke", () => ({
  useOverlayHubInvoke: () => mocks.invoke,
}));

vi.mock("../ack/alertAck", () => ({
  reportAlertFailed: mocks.reportFailed,
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class ObsStub {
    obsFreezeCreate = mocks.obsFreeze;
    obsUnfreezeCreate = mocks.obsUnfreeze;
  }
  return { ...actual, Obs: ObsStub };
});

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

vi.mock("@/components/KeyWordText", () => ({
  KeyWordText: ({ keyWordedString }: { keyWordedString?: string }) => (
    <span>{keyWordedString}</span>
  ),
}));

vi.mock("@/shared/utils/BigTexts/BigTextBlockForAudio", () => ({
  BigTextBlockForAudio: () => <div data-testid="big-text-audio" />,
}));

vi.mock("@lit/react", () => ({
  createComponent: () => (properties: Record<string, unknown>) =>
    createElement("tgs-player", {
      "data-testid": "tgs-player",
      ...(properties as object),
    }),
}));

vi.mock("@lottiefiles/lottie-player/dist/tgs-player", () => ({
  TGSPlayer: class TGSPlayer {},
}));

import { Audio } from "./Audio";
import { Image } from "./Image";
import TelegramSticker from "./TelegramSticker";
import { Video } from "./Video";
import { Voice } from "./Voice";

const playMock = vi.fn(async () => {});
const pauseMock = vi.fn();

// Обработчики ошибок примитивов бросают после репорта; глушитель на уровне
// окна не даёт jsdom превратить это в unhandled exception.
const swallowError = (event_: Event) => event_.preventDefault();

let pathCounter = 0;

function makeMedia(
  overrides: {
    filePath?: string;
    duration?: number;
    isFreezeRequired?: boolean;
    isShowLetterbox?: boolean;
    text?: string;
    displayName?: string;
  } = {}
): MediaDto {
  pathCounter += 1;
  return {
    mediaInfo: {
      id: `media-${pathCounter}`,
      fileInfo: {
        type: "Audio",
        filePath: overrides.filePath ?? `/media/file-${pathCounter}.mp3`,
        isLocalFile: false,
        fileName: `file-${pathCounter}.mp3`,
        extension: "mp3",
        isFileNotConvertable: false,
      } as MediaDto["mediaInfo"]["fileInfo"],
      metaInfo: {
        twitchPointsCost: 0,
        vip: false,
        displayName: overrides.displayName ?? "ViewerOne",
        isLooped: false,
        isFreezeRequired: overrides.isFreezeRequired ?? false,
        duration: overrides.duration ?? 5,
        priority: "Normal",
        volume: 80,
        isEnabled: true,
      } as MediaDto["mediaInfo"]["metaInfo"],
      stylesInfo: {
        isBorder: false,
        isShowLetterbox: overrides.isShowLetterbox ?? false,
      },
      textInfo: {
        text: overrides.text ?? "hello alert",
        textColor: "#ffffff",
        keyWordsColor: "#ff0000",
        keyWordSybmolDelimiter: "#",
      },
      positionInfo: {
        isProportion: true,
        isResizeRequires: false,
        height: 200,
        width: 300,
        isRotated: false,
        rotation: 0,
        xCoordinate: 10,
        yCoordinate: 20,
        randomCoordinates: false,
        isVerticallCenter: false,
        isHorizontalCenter: false,
        isUseOriginalWidthAndHeight: false,
      },
    },
    uploadStartTime: new Date(0).toISOString(),
  } as MediaDto;
}

beforeEach(() => {
  vi.useRealTimers();
  vi.clearAllMocks();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});
  mocks.invoke.mockResolvedValue(undefined);
  mocks.obsFreeze.mockResolvedValue(undefined);
  mocks.obsUnfreeze.mockResolvedValue(undefined);
  playMock.mockResolvedValue(undefined);
  HTMLMediaElement.prototype.play = playMock as never;
  HTMLMediaElement.prototype.pause = pauseMock as never;
  HTMLMediaElement.prototype.load = vi.fn() as never;
  globalThis.fetch = vi.fn(async () => ({
    ok: true,
    status: 200,
    blob: async () => new Blob(["x"]),
  })) as never;
  URL.createObjectURL = vi.fn(() => "blob:mock-url");
  URL.revokeObjectURL = vi.fn();
});

describe("PyroAlerts Audio", () => {
  it("fetches blob, plays on canPlay, mutes/finishes on ended", async () => {
    const callback = vi.fn();
    const media = makeMedia({ isShowLetterbox: true, isFreezeRequired: true });
    render(<Audio mediaInfo={media} callback={callback} isHighPrior={true} />);

    expect(screen.getByTestId("pyro-alert-audio")).toBeTruthy();
    expect(screen.getByTestId("big-text-audio")).toBeTruthy();

    const audio = await waitFor(() => {
      const element = screen
        .getByTestId("pyro-alert-audio")
        .querySelector("audio");
      if (!element) throw new Error("audio not rendered yet");
      return element as HTMLAudioElement;
    });
    expect(audio.src).toContain("blob:mock-url");

    fireEvent.canPlay(audio);
    expect(playMock).toHaveBeenCalled();

    fireEvent.canPlayThrough(audio);
    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");
    expect(mocks.obsFreeze).toHaveBeenCalled();

    vi.useFakeTimers();
    fireEvent.ended(audio);
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    vi.advanceTimersByTime(1000);
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("reports failure and callbacks on audio error", async () => {
    const callback = vi.fn();
    const media = makeMedia();
    render(<Audio mediaInfo={media} callback={callback} />);
    const audio = await waitFor(() => {
      const element = screen
        .getByTestId("pyro-alert-audio")
        .querySelector("audio");
      if (!element) throw new Error("audio not rendered yet");
      return element as HTMLAudioElement;
    });

    // The handler throws after reporting; swallow the window error event so
    // jsdom does not surface it as an unhandled exception.
    addEventListener("error", swallowError);
    try {
      fireEvent.error(audio);
    } catch {
      // expected: handler throws "Failed to play audio"
    } finally {
      removeEventListener("error", swallowError);
    }
    expect(mocks.reportFailed).toHaveBeenCalledWith(media, "audio-error");
    expect(callback).toHaveBeenCalled();
  });

  it("второй рендер с тем же filePath берёт blob из кэша без повторного fetch/createObjectURL", async () => {
    const callback = vi.fn();
    const firstMedia = makeMedia({ filePath: "/media/cached-audio.mp3" });
    const secondMedia = makeMedia({ filePath: "/media/cached-audio.mp3" });

    const first = render(<Audio mediaInfo={firstMedia} callback={callback} />);
    await waitFor(() => {
      expect(first.container.querySelector("audio")).toBeTruthy();
    });
    const fetchCallsAfterFirst = vi.mocked(globalThis.fetch).mock.calls.length;

    const second = render(
      <Audio mediaInfo={secondMedia} callback={callback} />
    );
    await waitFor(() => {
      expect(second.container.querySelector("audio")).toBeTruthy();
    });

    expect(vi.mocked(globalThis.fetch).mock.calls.length).toBe(
      fetchCallsAfterFirst
    );
    expect(URL.createObjectURL).toHaveBeenCalledTimes(1);
    expect(
      (second.container.querySelector("audio") as HTMLAudioElement).src
    ).toContain("blob:mock-url");
  });

  it("setupAudioContext: граф создаётся один раз, второй canPlay переиспользует, unmount закрывает контекст", async () => {
    const gainNode = { connect: vi.fn(), gain: { value: 0 } };
    const sourceNode = { connect: vi.fn() };
    const instances: Array<{
      destination: object;
      close: ReturnType<typeof vi.fn>;
      createMediaElementSource: ReturnType<typeof vi.fn>;
      createGain: ReturnType<typeof vi.fn>;
    }> = [];
    class FakeAudioContext {
      destination = {};
      close = vi.fn(() => Promise.resolve());
      createMediaElementSource = vi.fn(() => sourceNode);
      createGain = vi.fn(() => gainNode);
      constructor() {
        instances.push(this as never);
      }
    }
    vi.stubGlobal("AudioContext", FakeAudioContext);
    vi.stubGlobal("webkitAudioContext", FakeAudioContext);
    try {
      const media = makeMedia();
      const { container, unmount } = render(
        <Audio mediaInfo={media} callback={vi.fn()} />
      );
      const audio = await waitFor(() => {
        const element = container.querySelector("audio");
        if (!element) throw new Error("audio not rendered yet");
        return element as HTMLAudioElement;
      });

      fireEvent.canPlay(audio);
      expect(instances).toHaveLength(1);
      expect(sourceNode.connect).toHaveBeenCalledWith(gainNode);
      expect(gainNode.connect).toHaveBeenCalledWith(instances[0].destination);
      expect(gainNode.gain.value).toBe(0.8);

      fireEvent.canPlay(audio);
      expect(instances).toHaveLength(1);
      expect(instances[0].createMediaElementSource).toHaveBeenCalledTimes(1);
      expect(instances[0].createGain).toHaveBeenCalledTimes(1);

      unmount();
      expect(instances[0].close).toHaveBeenCalled();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("предупреждает при отсутствии AudioContext в canPlay", async () => {
    vi.stubGlobal("AudioContext", undefined);
    vi.stubGlobal("webkitAudioContext", undefined);
    try {
      const media = makeMedia();
      const { container } = render(
        <Audio mediaInfo={media} callback={vi.fn()} />
      );
      const audio = await waitFor(() => {
        const element = container.querySelector("audio");
        if (!element) throw new Error("audio not rendered yet");
        return element as HTMLAudioElement;
      });

      fireEvent.canPlay(audio);
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to setup AudioContext:",
        expect.any(Error)
      );
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("unmount во время fetch: abort, object URL не создаётся", async () => {
    let resolveFetch!: (value: {
      ok: boolean;
      status: number;
      blob: () => Promise<Blob>;
    }) => void;
    globalThis.fetch = vi.fn(
      () =>
        new Promise<never>(resolvePromise => {
          resolveFetch = resolvePromise as never;
        })
    ) as never;

    const { unmount } = render(
      <Audio mediaInfo={makeMedia()} callback={vi.fn()} />
    );
    unmount();

    resolveFetch({
      ok: true,
      status: 200,
      blob: async () => new Blob(["x"]),
    });
    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(URL.createObjectURL).not.toHaveBeenCalled();
  });
});

describe("PyroAlerts Voice", () => {
  it("plays bell, then voice, then callbacks", async () => {
    const callback = vi.fn();
    const media = makeMedia({
      filePath: "/media/voice-1.mp3",
      isFreezeRequired: true,
    });
    const { container } = render(
      <Voice mediaInfo={media} callback={callback} isHighPrior={true} />
    );

    expect(screen.getByTestId("pyro-alert-voice")).toBeTruthy();
    expect(screen.getByText(/всем тихо/)).toBeTruthy();
    expect(screen.getByText(/ViewerOne/)).toBeTruthy();

    const bell = container.querySelector("audio") as HTMLAudioElement;
    expect(bell).toBeTruthy();
    fireEvent.canPlayThrough(bell);
    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");
    expect(mocks.obsFreeze).toHaveBeenCalled();

    await act(async () => {
      fireEvent.ended(bell);
    });
    const voice = container.querySelector("audio") as HTMLAudioElement;
    expect(voice.src).toContain("/media/voice-1.mp3");

    await act(async () => {
      fireEvent.ended(voice);
    });
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("reports failure on voice error", () => {
    const callback = vi.fn();
    const media = makeMedia();
    const { container } = render(
      <Voice mediaInfo={media} callback={callback} />
    );
    const bell = container.querySelector("audio") as HTMLAudioElement;
    addEventListener("error", swallowError);
    try {
      fireEvent.error(bell);
    } catch {
      // expected: handler throws "Failed to play audio"
    } finally {
      removeEventListener("error", swallowError);
    }
    expect(mocks.reportFailed).toHaveBeenCalledWith(media, "voice-error");
    expect(callback).toHaveBeenCalled();
  });

  it("sets up audio contexts on canPlay for bell and voice and closes them on unmount", async () => {
    const instances: Array<{
      close: ReturnType<typeof vi.fn>;
      createGain: ReturnType<typeof vi.fn>;
    }> = [];
    class FakeAudioContext {
      currentTime = 0;
      destination = {};
      close = vi.fn(() => Promise.resolve());
      createMediaElementSource = vi.fn(() => ({ connect: vi.fn() }));
      createGain = vi.fn(() => ({
        connect: vi.fn(),
        gain: { value: 0 },
      }));
      constructor() {
        instances.push(this as never);
      }
    }
    vi.stubGlobal("AudioContext", FakeAudioContext);
    vi.stubGlobal("webkitAudioContext", FakeAudioContext);
    try {
      const callback = vi.fn();
      const media = makeMedia();
      const { container, unmount } = render(
        <Voice mediaInfo={media} callback={callback} />
      );
      const bell = container.querySelector("audio") as HTMLAudioElement;
      fireEvent.canPlay(bell);
      expect(instances.length).toBeGreaterThanOrEqual(1);

      await act(async () => {
        fireEvent.ended(bell);
      });
      const voice = container.querySelector("audio") as HTMLAudioElement;
      fireEvent.canPlay(voice);
      expect(instances.length).toBeGreaterThanOrEqual(2);

      unmount();
      for (const instance of instances.slice(0, 2)) {
        expect(instance.close).toHaveBeenCalled();
      }
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("reports failure on voice audio error after the bell", async () => {
    const callback = vi.fn();
    const media = makeMedia();
    const { container } = render(
      <Voice mediaInfo={media} callback={callback} isHighPrior={true} />
    );
    const bell = container.querySelector("audio") as HTMLAudioElement;
    await act(async () => {
      fireEvent.ended(bell);
    });
    const voice = container.querySelector("audio") as HTMLAudioElement;
    expect(voice).toBeTruthy();

    addEventListener("error", swallowError);
    try {
      fireEvent.error(voice);
    } catch {
      // expected: handler throws "Failed to play audio"
    } finally {
      removeEventListener("error", swallowError);
    }
    expect(mocks.reportFailed).toHaveBeenCalledWith(media, "voice-error");
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
    expect(callback).toHaveBeenCalled();
  });

  it("warns when setting up the bell context without AudioContext support", () => {
    vi.stubGlobal("AudioContext", undefined);
    vi.stubGlobal("webkitAudioContext", undefined);
    try {
      const callback = vi.fn();
      const media = makeMedia();
      const { container } = render(
        <Voice mediaInfo={media} callback={callback} />
      );
      const bell = container.querySelector("audio") as HTMLAudioElement;
      fireEvent.canPlay(bell);
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to setup AudioContext for bell:",
        expect.any(Error)
      );
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("warns when the voice AudioContext constructor throws", async () => {
    class ThrowingAudioContext {
      constructor() {
        throw new Error("no audio");
      }
    }
    vi.stubGlobal("AudioContext", ThrowingAudioContext);
    vi.stubGlobal("webkitAudioContext", ThrowingAudioContext);
    try {
      const callback = vi.fn();
      const media = makeMedia();
      const { container } = render(
        <Voice mediaInfo={media} callback={callback} />
      );
      const bell = container.querySelector("audio") as HTMLAudioElement;
      await act(async () => {
        fireEvent.ended(bell);
      });
      const voice = container.querySelector("audio") as HTMLAudioElement;
      fireEvent.canPlay(voice);
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to setup AudioContext for voice:",
        expect.any(Error)
      );
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("warns when setting up the voice context without AudioContext support", async () => {
    vi.stubGlobal("AudioContext", undefined);
    vi.stubGlobal("webkitAudioContext", undefined);
    try {
      const callback = vi.fn();
      const media = makeMedia();
      const { container } = render(
        <Voice mediaInfo={media} callback={callback} />
      );
      const bell = container.querySelector("audio") as HTMLAudioElement;
      await act(async () => {
        fireEvent.ended(bell);
      });
      const voice = container.querySelector("audio") as HTMLAudioElement;
      fireEvent.canPlay(voice);
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to setup AudioContext for voice:",
        expect.any(Error)
      );
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("swallows freeze/unfreeze rejections via their catch handlers", async () => {
    mocks.obsFreeze.mockRejectedValueOnce(new Error("freeze down"));
    mocks.obsUnfreeze.mockRejectedValueOnce(new Error("unfreeze down"));
    const callback = vi.fn();
    const media = makeMedia({ isFreezeRequired: true });
    const { container } = render(
      <Voice mediaInfo={media} callback={callback} isHighPrior={true} />
    );

    const bell = container.querySelector("audio") as HTMLAudioElement;
    fireEvent.canPlayThrough(bell);
    expect(mocks.obsFreeze).toHaveBeenCalled();

    await act(async () => {
      fireEvent.ended(bell);
    });
    const voice = container.querySelector("audio") as HTMLAudioElement;
    await act(async () => {
      fireEvent.ended(voice);
    });
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
    await act(async () => {
      await Promise.resolve();
    });
  });
});

describe("PyroAlerts Video", () => {
  it("renders video with text, starts peel on timeupdate near end and callbacks after exit", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const media = makeMedia({ duration: 10, text: "video text" });
    const { container } = render(
      <Video MediaInfo={media} callback={callback} isHighPrior={true} />
    );

    expect(screen.getByTestId("pyro-alert-video")).toBeTruthy();
    expect(screen.getByText("video text")).toBeTruthy();
    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video.src).toContain("/media/file-");

    fireEvent.canPlay(video);
    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");

    fireEvent.loadedMetadata(video);
    expect(playMock).toHaveBeenCalled();

    Object.defineProperties(video, {
      duration: {
        value: 10,
        configurable: true,
      },
      currentTime: {
        value: 9.96,
        configurable: true,
      },
    });
    fireEvent.timeUpdate(video);
    expect(callback).not.toHaveBeenCalled();
    expect(container.querySelector('[data-exiting="true"]')).toBeTruthy();
    expect(pauseMock).toHaveBeenCalled();
    expect(video.muted).toBe(true);
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");

    // Повторный timeUpdate не запускает второй хвост и не дублирует callback.
    fireEvent.timeUpdate(video);
    act(() => {
      vi.advanceTimersByTime(1499);
    });
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("reports failure and callbacks on video error without exit animation", () => {
    const callback = vi.fn();
    const media = makeMedia();
    const { container } = render(
      <Video MediaInfo={media} callback={callback} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    fireEvent.error(video);
    expect(mocks.reportFailed).toHaveBeenCalledWith(media, "video-error");
    expect(callback).toHaveBeenCalled();
    expect(container.querySelector('[data-exiting="true"]')).toBeNull();
  });

  it("starts exit after the backup duration timer and callbacks after the tail", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const media = makeMedia({ duration: 1 });
    const { container } = render(
      <Video MediaInfo={media} callback={callback} isHighPrior={false} />
    );
    act(() => {
      vi.advanceTimersByTime(1999);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeNull();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeTruthy();
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1500);
    });
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("setupAudioContext: создаёт граф на canPlay, второй canPlay переиспользует, unmount закрывает", () => {
    const gainNode = { connect: vi.fn(), gain: { value: 0 } };
    const sourceNode = { connect: vi.fn() };
    const instances: Array<{
      destination: object;
      close: ReturnType<typeof vi.fn>;
      createMediaElementSource: ReturnType<typeof vi.fn>;
      createGain: ReturnType<typeof vi.fn>;
    }> = [];
    class FakeAudioContext {
      destination = {};
      close = vi.fn(() => Promise.resolve());
      createMediaElementSource = vi.fn(() => sourceNode);
      createGain = vi.fn(() => gainNode);
      constructor() {
        instances.push(this as never);
      }
    }
    vi.stubGlobal("AudioContext", FakeAudioContext);
    vi.stubGlobal("webkitAudioContext", FakeAudioContext);
    try {
      const media = makeMedia({ duration: 10 });
      const { container, unmount } = render(
        <Video MediaInfo={media} callback={vi.fn()} />
      );
      const video = container.querySelector("video") as HTMLVideoElement;

      fireEvent.canPlay(video);
      expect(instances).toHaveLength(1);
      expect(sourceNode.connect).toHaveBeenCalledWith(gainNode);
      expect(gainNode.connect).toHaveBeenCalledWith(instances[0].destination);
      expect(gainNode.gain.value).toBe(0.8);

      fireEvent.canPlay(video);
      expect(instances).toHaveLength(1);
      expect(instances[0].createMediaElementSource).toHaveBeenCalledTimes(1);
      expect(instances[0].createGain).toHaveBeenCalledTimes(1);

      unmount();
      expect(instances[0].close).toHaveBeenCalled();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("предупреждает при отсутствии AudioContext в canPlay", () => {
    vi.stubGlobal("AudioContext", undefined);
    vi.stubGlobal("webkitAudioContext", undefined);
    try {
      const media = makeMedia({ duration: 10 });
      const { container } = render(
        <Video MediaInfo={media} callback={vi.fn()} />
      );
      const video = container.querySelector("video") as HTMLVideoElement;

      fireEvent.canPlay(video);
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to setup AudioContext for video:",
        expect.any(Error)
      );
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("loadedMetadata при isUseOriginalWidthAndHeight ставит исходный размер видео", async () => {
    const media = makeMedia({ duration: 10 });
    (
      media.mediaInfo.positionInfo as { isUseOriginalWidthAndHeight: boolean }
    ).isUseOriginalWidthAndHeight = true;
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      videoWidth: { value: 640, configurable: true },
      videoHeight: { value: 480, configurable: true },
    });

    fireEvent.loadedMetadata(video);

    await waitFor(() =>
      expect(
        (screen.getByTestId("pyro-alert-video") as HTMLElement).style.width
      ).toBe("640px")
    );
    expect(
      (screen.getByTestId("pyro-alert-video") as HTMLElement).style.height
    ).toBe("480px");
    expect(playMock).toHaveBeenCalled();
  });

  it("в пропорциональном режиме вписывает видео в границы без искажения", async () => {
    const media = makeMedia({ duration: 10 });
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      videoWidth: { value: 640, configurable: true },
      videoHeight: { value: 480, configurable: true },
    });

    fireEvent.loadedMetadata(video);

    const wrapper = screen.getByTestId("pyro-alert-video") as HTMLElement;
    await waitFor(() => expect(wrapper.style.width).not.toBe(""));

    const width = Number(wrapper.style.width.replace("px", ""));
    const height = Number(wrapper.style.height.replace("px", ""));
    expect(height).toBeCloseTo(200, 5);
    expect(width).toBeCloseTo((640 / 480) * 200, 5);
    expect(width).toBeLessThanOrEqual(300);
    expect(wrapper.style.maxWidth).toBe("none");
    expect(wrapper.style.maxHeight).toBe("none");
    expect(video.style.objectFit).toBe("contain");
  });

  it("в пропорциональном режиме увеличивает маленькое видео до границ", async () => {
    const media = makeMedia({ duration: 10 });
    media.mediaInfo.positionInfo.width = 960;
    media.mediaInfo.positionInfo.height = 540;
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      videoWidth: { value: 400, configurable: true },
      videoHeight: { value: 400, configurable: true },
    });

    fireEvent.loadedMetadata(video);

    const wrapper = screen.getByTestId("pyro-alert-video") as HTMLElement;
    await waitFor(() => expect(wrapper.style.width).toBe("540px"));
    expect(wrapper.style.height).toBe("540px");
    expect(video.style.objectFit).toBe("contain");
  });

  it("без пропорций растягивает видео по точным width×height", async () => {
    const media = makeMedia({ duration: 10 });
    (media.mediaInfo.positionInfo as { isProportion: boolean }).isProportion =
      false;
    media.mediaInfo.positionInfo.width = 960;
    media.mediaInfo.positionInfo.height = 540;
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      videoWidth: { value: 640, configurable: true },
      videoHeight: { value: 640, configurable: true },
    });

    fireEvent.loadedMetadata(video);

    const wrapper = screen.getByTestId("pyro-alert-video") as HTMLElement;
    await waitFor(() => expect(wrapper.style.width).toBe("960px"));
    expect(wrapper.style.height).toBe("540px");
    expect(wrapper.style.maxWidth).toBe("none");
    expect(wrapper.style.maxHeight).toBe("none");
    expect(video.style.objectFit).toBe("fill");
  });

  it("оригинальный размер игнорирует непропорциональный режим", async () => {
    const media = makeMedia({ duration: 10 });
    (
      media.mediaInfo.positionInfo as { isUseOriginalWidthAndHeight: boolean }
    ).isUseOriginalWidthAndHeight = true;
    (media.mediaInfo.positionInfo as { isProportion: boolean }).isProportion =
      false;
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      videoWidth: { value: 640, configurable: true },
      videoHeight: { value: 480, configurable: true },
    });

    fireEvent.loadedMetadata(video);

    const wrapper = screen.getByTestId("pyro-alert-video") as HTMLElement;
    await waitFor(() => expect(wrapper.style.width).toBe("640px"));
    expect(wrapper.style.height).toBe("480px");
    expect(wrapper.style.maxWidth).toBe("none");
    expect(wrapper.style.maxHeight).toBe("none");
    expect(video.style.objectFit).toBe("contain");
  });

  it("Video: на старте выхода снимает кадр в альфа-маску изнанки", () => {
    vi.useFakeTimers();
    const media = makeMedia({ duration: 1 });
    const { container } = render(
      <Video MediaInfo={media} callback={vi.fn()} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      offsetWidth: { value: 320, configurable: true },
      offsetHeight: { value: 180, configurable: true },
      duration: { value: 10, configurable: true },
      currentTime: { value: 0.6, configurable: true },
      readyState: { value: 2, configurable: true },
    });
    const drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
      drawImage,
    } as never);
    vi.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockReturnValue(
      "data:image/png;base64,FRAME"
    );

    fireEvent.timeUpdate(video);
    act(() => {
      vi.advanceTimersByTime(1200);
    });

    const back = container.querySelector("[data-peel-back]") as HTMLElement;
    expect(drawImage).toHaveBeenCalledWith(video, 0, 0, 320, 180);
    expect(back.style.maskImage).toBe('url("data:image/png;base64,FRAME")');
    expect(back.style.maskSize).toBe("320px 180px");
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it("backup-таймер duration+200ms запускает выход, когда прогресс у конца, а callback приходит после хвоста", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const media = makeMedia({ duration: 1 });
    const { container } = render(
      <Video MediaInfo={media} callback={callback} isHighPrior={true} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperties(video, {
      duration: { value: 10, configurable: true },
      currentTime: { value: 0.6, configurable: true },
    });

    // 0.6 >= duration-0.5, но до конца по handleTimeUpdate ещё далеко.
    fireEvent.timeUpdate(video);
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1200);
    });
    expect(callback).not.toHaveBeenCalled();
    expect(container.querySelector('[data-exiting="true"]')).toBeTruthy();
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
    act(() => {
      vi.advanceTimersByTime(1500);
    });
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });
});

describe("PyroAlerts TelegramSticker", () => {
  it("renders sticker with text, peels after duration and callbacks after exit", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const media = makeMedia({
      duration: 2,
      text: "sticker text",
      isFreezeRequired: true,
    });
    const { container } = render(
      <TelegramSticker mediaInfo={media} callBack={callback} />
    );

    expect(screen.getByTestId("pyro-alert-sticker")).toBeTruthy();
    expect(screen.getByTestId("tgs-player")).toBeTruthy();
    expect(screen.getByText("sticker text")).toBeTruthy();
    expect(mocks.obsFreeze).toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1999);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeNull();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeTruthy();
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1499);
    });
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(callback).toHaveBeenCalledTimes(1);
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    vi.useRealTimers();
  });

  it("строит альфа-маску изнанки из SVG-снимка плеера на старте выхода", () => {
    vi.useFakeTimers();
    const media = makeMedia({ duration: 2 });
    const { container } = render(
      <TelegramSticker mediaInfo={media} callBack={vi.fn()} />
    );
    const player = screen.getByTestId("tgs-player");
    Object.defineProperties(player, {
      offsetWidth: { value: 320, configurable: true },
      offsetHeight: { value: 320, configurable: true },
    });
    const snapshot = vi.fn(
      () => "<svg xmlns='http://www.w3.org/2000/svg'></svg>"
    );
    Object.assign(player, { snapshot });

    act(() => {
      vi.advanceTimersByTime(2000);
    });

    const back = container.querySelector("[data-peel-back]") as HTMLElement;
    expect(snapshot).toHaveBeenCalledWith(false);
    expect(back.style.maskImage).toContain("data:image/svg+xml;charset=utf-8,");
    expect(back.style.maskSize).toBe("320px 320px");
    expect(back.style.maskPosition).toBe("0px 0px");
    vi.useRealTimers();
  });
});

describe("PyroAlerts Image", () => {
  it("показывает картинку по onLoad, морозит экран, отклеивает после показа и завершает после хвоста", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const media = makeMedia({ duration: 2, isFreezeRequired: true });
    const { container } = render(
      <Image mediaInfo={media} callBack={callback} />
    );

    const imageContainer = screen.getByTestId("pyro-alert-image");
    const img = imageContainer.querySelector("img");
    expect(img).toBeTruthy();
    fireEvent.load(img as HTMLElement);
    expect(mocks.obsFreeze).toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1999);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeNull();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(container.querySelector('[data-exiting="true"]')).toBeTruthy();
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1499);
    });
    expect(callback).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(callback).toHaveBeenCalledTimes(1);
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    vi.useRealTimers();
  });

  it("строит альфа-маску изнанки из картинки на старте выхода", () => {
    vi.useFakeTimers();
    const media = makeMedia({ duration: 1 });
    const { container } = render(
      <Image mediaInfo={media} callBack={vi.fn()} />
    );
    const img = container.querySelector("img") as HTMLImageElement;
    fireEvent.load(img);
    Object.defineProperties(img, {
      offsetWidth: { value: 100, configurable: true },
      offsetHeight: { value: 60, configurable: true },
      offsetLeft: { value: 5, configurable: true },
    });
    const drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
      drawImage,
    } as never);
    vi.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockReturnValue(
      "data:image/png;base64,ALPHA"
    );

    act(() => {
      vi.advanceTimersByTime(1000);
    });

    const back = container.querySelector("[data-peel-back]") as HTMLElement;
    expect(drawImage).toHaveBeenCalledWith(img, 0, 0, 100, 60);
    expect(back.style.maskImage).toBe('url("data:image/png;base64,ALPHA")');
    expect(back.style.maskSize).toBe("100px 60px");
    expect(back.style.maskPosition).toBe("5px 0px");
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it("репортит ошибку загрузки картинки", () => {
    const media = makeMedia({ duration: 5 });
    render(<Image mediaInfo={media} callBack={vi.fn()} />);
    const img = screen.getByTestId("pyro-alert-image").querySelector("img");
    fireEvent.error(img as HTMLElement);
    expect(mocks.reportFailed).toHaveBeenCalledWith(media, "image-error");
  });

  it("непропорциональная картинка: onError/onLoad ветки без репорта", () => {
    const media = makeMedia({ duration: 5 });
    (media.mediaInfo.positionInfo as { isProportion: boolean }).isProportion =
      false;
    render(<Image mediaInfo={media} callBack={vi.fn()} />);
    const img = screen.getByTestId("pyro-alert-image").querySelector("img");
    fireEvent.error(img as HTMLElement);
    fireEvent.load(img as HTMLElement);
    expect(img).toBeTruthy();
    expect(mocks.reportFailed).not.toHaveBeenCalledWith(media, "image-error");
  });
});

describe("PyroAlerts freeze/unfreeze rejection catches", () => {
  const flush = async () => {
    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });
  };

  it("Audio: отклонённые freeze/unfreeze проглатываются", async () => {
    mocks.obsFreeze.mockRejectedValue(new Error("freeze down"));
    mocks.obsUnfreeze.mockRejectedValue(new Error("unfreeze down"));
    const callback = vi.fn();
    const media = makeMedia({ isFreezeRequired: true });
    render(<Audio mediaInfo={media} callback={callback} isHighPrior={true} />);
    const audio = await waitFor(() => {
      const element = screen
        .getByTestId("pyro-alert-audio")
        .querySelector("audio");
      if (!element) throw new Error("audio not rendered yet");
      return element;
    });
    fireEvent.canPlayThrough(audio as HTMLElement);
    await flush();
    expect(mocks.obsFreeze).toHaveBeenCalled();

    vi.useFakeTimers();
    fireEvent.ended(audio as HTMLElement);
    await flush();
    vi.advanceTimersByTime(1000);
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("Audio: отказ загрузки blob логируется", async () => {
    globalThis.fetch = vi
      .fn()
      .mockRejectedValue(new Error("net down")) as never;
    render(<Audio mediaInfo={makeMedia()} callback={vi.fn()} />);
    await waitFor(() =>
      expect(console.warn).toHaveBeenCalledWith(
        "Failed to fetch audio blob:",
        expect.objectContaining({ message: "net down" })
      )
    );
  });

  it("Voice: отклонённые freeze/unfreeze проглатываются", async () => {
    mocks.obsFreeze.mockRejectedValue(new Error("freeze down"));
    mocks.obsUnfreeze.mockRejectedValue(new Error("unfreeze down"));
    const callback = vi.fn();
    const media = makeMedia({ isFreezeRequired: true });
    const { container } = render(
      <Voice mediaInfo={media} callback={callback} isHighPrior={true} />
    );
    const bell = container.querySelector("audio") as HTMLAudioElement;
    fireEvent.canPlayThrough(bell);
    await flush();
    expect(mocks.obsFreeze).toHaveBeenCalled();

    await act(async () => {
      fireEvent.ended(bell);
    });
    const voice = container.querySelector("audio") as HTMLAudioElement;
    await act(async () => {
      fireEvent.ended(voice);
    });
    await flush();
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("Video: отклонённые freeze/unfreeze и play на loadedMetadata", async () => {
    vi.useFakeTimers();
    mocks.obsFreeze.mockRejectedValue(new Error("freeze down"));
    mocks.obsUnfreeze.mockRejectedValue(new Error("unfreeze down"));
    playMock.mockRejectedValueOnce(new Error("autoplay blocked"));
    const callback = vi.fn();
    const media = makeMedia({ duration: 10, isFreezeRequired: true });
    const { container } = render(
      <Video MediaInfo={media} callback={callback} isHighPrior={true} />
    );
    const video = container.querySelector("video") as HTMLVideoElement;

    fireEvent.loadedMetadata(video);
    await flush();
    expect(video.muted).toBe(true);

    fireEvent.canPlay(video);
    await flush();
    expect(mocks.obsFreeze).toHaveBeenCalled();

    Object.defineProperties(video, {
      duration: { value: 10, configurable: true },
      currentTime: { value: 9.96, configurable: true },
    });
    fireEvent.timeUpdate(video);
    await flush();
    expect(mocks.obsUnfreeze).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1500);
    });
    await flush();
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });

  it("Image: отклонённые freeze/unfreeze проглатываются", async () => {
    vi.useFakeTimers();
    mocks.obsFreeze.mockRejectedValue(new Error("freeze down"));
    mocks.obsUnfreeze.mockRejectedValue(new Error("unfreeze down"));
    const callback = vi.fn();
    const media = makeMedia({ duration: 2, isFreezeRequired: true });
    render(<Image mediaInfo={media} callBack={callback} />);
    const img = screen.getByTestId("pyro-alert-image").querySelector("img");
    fireEvent.load(img as HTMLElement);
    await flush();
    expect(mocks.obsFreeze).toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(2000);
    });
    act(() => {
      vi.advanceTimersByTime(1500);
    });
    await flush();
    expect(mocks.obsUnfreeze).toHaveBeenCalled();
    expect(callback).toHaveBeenCalledTimes(1);
    vi.useRealTimers();
  });
});
