import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const captured = vi.hoisted(() => ({
  handler: null as ((payload: unknown) => void) | null,
  invoke: vi.fn(),
}));

vi.mock("@/shared/api/realtime/useOverlayEvent", () => ({
  useOverlayEvent: (_name: string, handler: (payload: unknown) => void) => {
    captured.handler = handler;
  },
}));

vi.mock("@/shared/api/realtime/useOverlayHubInvoke", () => ({
  useOverlayHubInvoke: () => captured.invoke,
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-done
    </button>
  ),
}));

import MikuMikuBeamComponent from "./MikuMikuBeamComponent";

describe("MikuMikuBeamComponent", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    captured.handler = null;
    captured.invoke.mockResolvedValue(undefined);
    vi.spyOn(console, "log").mockImplementation(() => {});
    vi.spyOn(console, "error").mockImplementation(() => {});

    class FakeImage {
      private listeners = new Map<string, Array<() => void>>();
      addEventListener(event: string, cb: () => void) {
        const list = this.listeners.get(event) ?? [];
        list.push(cb);
        this.listeners.set(event, list);
      }
      set src(_value: string) {
        queueMicrotask(() => {
          for (const cb of this.listeners.get("load") ?? []) cb();
        });
      }
    }
    vi.stubGlobal("Image", FakeImage);
  });

  it("активируется по событию, показывает тикеры в окне времени и завершается по ended", async () => {
    const { container } = render(<MikuMikuBeamComponent />);
    expect(screen.getByTestId("obs-mikumikubeam")).toBeTruthy();

    act(() =>
      captured.handler?.({
        users: [
          { twitchId: "42", chatColor: "#ff0000" },
          { twitchId: "7" },
          { nope: true },
        ],
      })
    );

    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video).toBeTruthy();
    expect(captured.invoke).toHaveBeenCalledWith("MuteAll");
    // до окна тикеров бегущих строк нет
    expect(screen.queryByText("42")).toBeNull();

    Object.defineProperty(video, "currentTime", {
      value: 12,
      configurable: true,
    });
    fireEvent.timeUpdate(video);
    expect(await screen.findAllByText("42")).toBeTruthy();

    fireEvent.ended(video);
    expect(screen.queryByText("42")).toBeNull();
    expect(captured.invoke).toHaveBeenCalledWith("UnmuteSessions");
  });

  it("пустой список участников запускает видео и MuteAll, тикеры не показывает", () => {
    const { container } = render(<MikuMikuBeamComponent />);
    act(() => captured.handler?.({ users: [] }));

    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video).toBeTruthy();
    expect(captured.invoke).toHaveBeenCalledWith("MuteAll");

    Object.defineProperty(video, "currentTime", {
      value: 12,
      configurable: true,
    });
    fireEvent.timeUpdate(video);
    expect(container.querySelectorAll('[class*="ticker"]').length).toBe(0);
    expect(container.querySelectorAll('[class*="userItem"]').length).toBe(0);
  });

  it("вне окна тикеров строки скрыты", () => {
    const { container } = render(<MikuMikuBeamComponent />);
    act(() => captured.handler?.({ users: [{ twitchId: "42" }] }));
    const video = container.querySelector("video") as HTMLVideoElement;
    Object.defineProperty(video, "currentTime", {
      value: 1,
      configurable: true,
    });
    fireEvent.timeUpdate(video);
    expect(screen.queryByText("42")).toBeNull();
    expect(container.querySelectorAll('[class*="ticker"]').length).toBe(0);
  });

  it("предзагрузка аватарок: load-ветка с profileImageUrl", async () => {
    render(<MikuMikuBeamComponent />);
    act(() =>
      captured.handler?.({
        users: [
          {
            twitchId: "42",
            profileImageUrl: "https://example.com/a.png",
          },
        ],
      })
    );
    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });
    expect(console.log).toHaveBeenCalledWith(
      "[MikuMikuBeam] Аватарки предзагружены"
    );
  });

  it("предзагрузка аватарок: error-ветка img.onerror", async () => {
    class ErrorImage {
      onerror: (() => void) | null = null;
      addEventListener() {}
      set src(_value: string) {
        queueMicrotask(() => this.onerror?.());
      }
    }
    vi.stubGlobal("Image", ErrorImage);
    render(<MikuMikuBeamComponent />);
    act(() =>
      captured.handler?.({
        users: [
          {
            twitchId: "42",
            profileImageUrl: "https://example.com/broken.png",
          },
        ],
      })
    );
    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    });
    expect(console.log).toHaveBeenCalledWith(
      "[MikuMikuBeam] Аватарки предзагружены"
    );
  });

  it("Announce закрывается по кнопке", () => {
    render(<MikuMikuBeamComponent />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
