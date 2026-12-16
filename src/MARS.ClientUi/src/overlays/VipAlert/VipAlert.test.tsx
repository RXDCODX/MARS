import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const captured = vi.hoisted(() => ({
  handler: undefined as ((payload: unknown) => void) | undefined,
}));

vi.mock("@/shared/api/realtime/useOverlayEvent", () => ({
  useOverlayEvent: (_name: string, handler: (payload: unknown) => void) => {
    captured.handler = handler;
  },
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ title, callback }: { title: string; callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-{title}
    </button>
  ),
}));

import VipAlert from "./VipAlert";

const emit = (payload: unknown) =>
  act(() => {
    captured.handler?.(payload);
  });

const setCurrentTime = (video: HTMLVideoElement, seconds: number) => {
  Object.defineProperty(video, "currentTime", {
    value: seconds,
    writable: true,
    configurable: true,
  });
};

const showCaptionAt = (video: HTMLVideoElement, seconds: number) => {
  setCurrentTime(video, seconds);
  fireEvent.timeUpdate(video);
};

describe("VipAlert", () => {
  beforeEach(() => {
    captured.handler = undefined;
    vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue(undefined);
    vi.spyOn(HTMLMediaElement.prototype, "pause").mockImplementation(() => {});
    vi.stubGlobal(
      "requestAnimationFrame",
      vi.fn(() => 1)
    );
    vi.stubGlobal("cancelAnimationFrame", vi.fn());
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("скрыт без события и игнорирует пустой ник", () => {
    render(<VipAlert />);
    const overlay = screen.getByTestId("obs-vip-alert");

    expect(overlay.getAttribute("aria-hidden")).toBe("true");

    emit(undefined);
    emit({});
    emit({ displayName: "" });
    emit({ displayName: " ".repeat(3) });
    emit("broken");

    expect(overlay.getAttribute("aria-hidden")).toBe("true");
    expect(screen.queryByTestId("vip-alert-captions")).toBeNull();
  });

  it("показывает субтитры с подставленным ником и скрывает их вне реплики", () => {
    render(<VipAlert />);
    emit({ displayName: "PyroKxnezxz" });

    const overlay = screen.getByTestId("obs-vip-alert");
    const video = screen.getByTestId("vip-alert-video") as HTMLVideoElement;

    expect(overlay.getAttribute("aria-hidden")).toBe("false");
    expect(HTMLMediaElement.prototype.play).toHaveBeenCalled();

    showCaptionAt(video, 44.5);
    expect(screen.getByText("«Главный еблан твича» PyroKxnezxz!")).toBeTruthy();

    showCaptionAt(video, 48);
    expect(screen.getByText("СТАРШИЙ ЕБЛАН")).toBeTruthy();
    expect(screen.getByText("PyroKxnezxz")).toBeTruthy();

    showCaptionAt(video, 2);
    expect(screen.queryByTestId("vip-alert-captions")).toBeNull();
  });

  it("проигрывает все события подряд без ограничения очереди", () => {
    render(<VipAlert />);
    const names = ["A", "B", "C", "D"];
    for (const displayName of names) {
      emit({ displayName });
    }

    const overlay = screen.getByTestId("obs-vip-alert");
    const video = screen.getByTestId("vip-alert-video") as HTMLVideoElement;

    for (const displayName of names) {
      expect(overlay.getAttribute("aria-hidden")).toBe("false");
      showCaptionAt(video, 44.5);
      expect(
        screen.getByText(`«Главный еблан твича» ${displayName}!`)
      ).toBeTruthy();
      fireEvent.ended(video);
    }

    expect(overlay.getAttribute("aria-hidden")).toBe("true");
    expect(screen.queryByTestId("vip-alert-captions")).toBeNull();
  });

  it("если автозапуск со звуком запрещён, запускает ролик без звука", async () => {
    const play = vi
      .spyOn(HTMLMediaElement.prototype, "play")
      .mockRejectedValueOnce(new Error("blocked"))
      .mockResolvedValueOnce(undefined);

    render(<VipAlert />);
    await act(async () => {
      captured.handler?.({ displayName: "Muted" });
      await Promise.resolve();
      await Promise.resolve();
    });

    const video = screen.getByTestId("vip-alert-video") as HTMLVideoElement;

    expect(play).toHaveBeenCalledTimes(2);
    expect(video.muted).toBe(true);
    expect(
      screen.getByTestId("obs-vip-alert").getAttribute("aria-hidden")
    ).toBe("false");
  });

  it("не застревает в очереди, если ролик не запускается", async () => {
    vi.spyOn(HTMLMediaElement.prototype, "play").mockRejectedValue(
      new Error("failed")
    );

    render(<VipAlert />);
    await act(async () => {
      captured.handler?.({ displayName: "A" });
      captured.handler?.({ displayName: "B" });
      for (let index = 0; index < 8; index++) {
        await Promise.resolve();
      }
    });

    expect(
      screen.getByTestId("obs-vip-alert").getAttribute("aria-hidden")
    ).toBe("true");
  });

  it("снимает Announce по callback", () => {
    render(<VipAlert />);

    fireEvent.click(screen.getByText("announce-VipAlert"));

    expect(screen.queryByText("announce-VipAlert")).toBeNull();
  });
});
